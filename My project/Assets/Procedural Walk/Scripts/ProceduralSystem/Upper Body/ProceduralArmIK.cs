using JetBrains.Annotations;
using System;
using System.Runtime.CompilerServices;
using Unity.Burst.Intrinsics;
using Unity.VisualScripting.Dependencies.Sqlite;
using UnityEngine;
using UnityEngine.Animations.Rigging;
using UnityEngine.InputSystem;


[DefaultExecutionOrder(-150)]
public class ProceduralArmIK : MonoBehaviour
{
    [Serializable]
    public class ArmData
    {
        public TwoBoneIKConstraint _constraint;
        public Vector3 _scanDirection;
        public Vector3 _zoneScanOffset;
        public Vector3 _targetPosition;
        public bool _hasTarget;
        public Vector3 _preparationOffset;
        public Transform _palmPosition;


        public Vector3 _palmAxis = Vector3.forward;
        public Vector3 _fingerAxis = Vector3.up;

        [NonSerialized] public Quaternion _targetRotation = Quaternion.identity;
        [NonSerialized] public Quaternion _preparationRotation = Quaternion.identity;
        [NonSerialized] public Vector3 _targetLocalPosition;

    }

    [Header("Detection References")]
    [SerializeField] private LayerMask _wallLayer;
    [SerializeField] private LayerMask _handRailLayer;
    [SerializeField] private ArmData _leftHand = new ArmData { _scanDirection = Vector3.left,  _preparationOffset = new Vector3(-0.5f, -0.5f, 0.5f) };
    [SerializeField] private ArmData _rightHand = new ArmData { _scanDirection = Vector3.right, _preparationOffset = new Vector3(0.5f, -0.5f, 0.5f) };

    [Header("Detection Settings")]
    [SerializeField] private float _detectionDistance;
    [SerializeField] private float _handOffset;
    [SerializeField] private float _smoothSpeed;
    [SerializeField] private float _contactReachRatio;

    [Header("Interaction Settings")]
    [SerializeField] private InputActionReference _interactAction;
    [SerializeField] private float _interactionDistance;
    [SerializeField] private Vector3 _interactionBoxSize;
    [SerializeField] private GameObject _interactionUi;
    private bool _isInteracting;
    private bool _isReturning;
    private IInteractable _activeInteractable;
    private Collider _interactionCollider;
    private Vector3 _interactionPoint;

    private void OnEnable()
    {
        _interactAction?.action?.Enable();
    }
    private void Start()
    {
        InitializeArm(_leftHand, -1f);
        InitializeArm(_rightHand, 1f);
    }
    private void Update()
    {
        UpdateArm(_leftHand);
        TryGetInteractable();

        if(!_isInteracting)
        {
            UpdateArm(_rightHand);
        }
    }

    private void InitializeArm(ArmData arm, float side)
    {
        if (arm._preparationOffset.sqrMagnitude < 0.0001f)
        {
            arm._preparationOffset = new Vector3(side * 0.35f, -0.45f, 0.2f);
        }
        ReleaseArm(arm);
    }
    private void UpdateArm(ArmData arm)
    {
        //Receber informacao do arm calcular tamanho do braco para saber se sera possivel 
        //Fazer Raycast para bool

        var data = arm._constraint.data;

        float armLength = Vector3.Distance(data.root.position, data.mid.position) + Vector3.Distance(data.mid.position, data.tip.position);

        float reachDistance = armLength * 0.9f;

        float detectionDistance = Mathf.Max(0.01f, _detectionDistance);

        Vector3 direction = transform.TransformDirection(arm._scanDirection).normalized;

        Vector3 origin = data.root.position + transform.TransformDirection(arm._zoneScanOffset);

        bool isHandrail = TryGetHandrailContact(origin, direction,detectionDistance, armLength, out RaycastHit hit);

        bool foundContact = isHandrail;

        //bool foundWall = Physics.Raycast(origin,direction,out RaycastHit hit,detectionDistance,_wallLayer,QueryTriggerInteraction.Ignore);

        //foundWall = foundWall && Mathf.Abs(hit.normal.y) < 0.5f;

        if (!foundContact)
        {
            foundContact = Physics.Raycast(origin, direction, out hit, detectionDistance, _wallLayer, QueryTriggerInteraction.Ignore);
            foundContact = foundContact && Mathf.Abs(hit.normal.y) < 0.5f;
        }
        float desiredWeight = 0f;
        float contact = 0f;
        Vector3 desiredPosition = arm._targetPosition;

        

        if (foundContact)
        {

            Vector3 contactPosition = hit.point + hit.normal * Mathf.Max(0f, _handOffset);

            float distance = Vector3.Distance(data.root.position, contactPosition);

            if (isHandrail)
            {
                Vector3 wristToPalm = arm._palmPosition.position - data.tip.position;

                contactPosition -= wristToPalm;
            }

            float preparationDistance = isHandrail ? reachDistance + 0.1f : Mathf.Max(detectionDistance, reachDistance + 0.05f);

            float prepare = Mathf.InverseLerp(preparationDistance,reachDistance,distance);

            desiredWeight = Mathf.SmoothStep(0f, 1f, prepare);

            Vector3 preparationOffset = Vector3.ClampMagnitude(arm._preparationOffset, 0.75f) * armLength;
            Vector3 preparationPosition = data.root.position + transform.TransformDirection(preparationOffset);

            float contactDistance;

            if (isHandrail)
            {
                contactDistance = reachDistance * 0.95f;
            }
            else
            {
                contactDistance = Mathf.Min(armLength * Mathf.Clamp(_contactReachRatio, 0.5f, 0.9f), reachDistance * 0.98f);
            }

            contact = Mathf.SmoothStep(0f, 1f,Mathf.InverseLerp(reachDistance, contactDistance, distance));
            desiredPosition = Vector3.Lerp(preparationPosition, contactPosition, contact);

        }

        float blendSpeed = 1f - Mathf.Exp(-_smoothSpeed * Time.deltaTime);

        if (foundContact && desiredWeight > 0f)
        {
            if(!arm._hasTarget)
            {
                arm._targetPosition = data.tip.position;
                arm._targetRotation = data.tip.rotation;
                arm._preparationRotation = Quaternion.Inverse(transform.rotation) * data.tip.rotation;
                arm._targetLocalPosition = transform.InverseTransformPoint(data.tip.position);
                arm._hasTarget = true;
            }


            Vector3 desiredLocalPosition =transform.InverseTransformPoint(desiredPosition);
            arm._targetLocalPosition = Vector3.Lerp(arm._targetLocalPosition,desiredLocalPosition,blendSpeed);

            Quaternion preparationToRotate = transform.rotation * arm._preparationRotation;
            Quaternion contactRotation = GetContactRotation(arm, hit.normal, isHandrail);

            Quaternion desiredRotation = Quaternion.Slerp(preparationToRotate, contactRotation, contact);
            arm._targetRotation = Quaternion.Slerp(arm._targetRotation, desiredRotation, blendSpeed);
        }

        arm._constraint.weight = Mathf.Lerp(arm._constraint.weight, desiredWeight, blendSpeed);

        if (arm._hasTarget)
        {
            arm._targetPosition = transform.TransformPoint(arm._targetLocalPosition);

            data.target.SetPositionAndRotation(arm._targetPosition,arm._targetRotation);
        }
        if (desiredWeight <= 0f && arm._constraint.weight < 0.001f)
        {
            ReleaseArm(arm);
        }

    }
    private bool TryGetHandrailContact(Vector3 origin, Vector3 sideDirection,float detectionDistance, float armLength, out RaycastHit hit)
    {
        hit = default;
        sideDirection = Vector3.ProjectOnPlane(sideDirection, Vector3.up);

        if (_handRailLayer.value == 0 || sideDirection.sqrMagnitude < 0.0001f ||armLength <= 0.001f) return false;

        sideDirection.Normalize();

        float span = Mathf.Min(detectionDistance, armLength + 0.35f);

        Vector3 center = origin + sideDirection * (span * 0.5f) + Vector3.up * (armLength * 0.4f);
        Quaternion orientation = Quaternion.LookRotation(Vector3.Cross(sideDirection, Vector3.up), Vector3.up);

        bool found = Physics.BoxCast(center, new Vector3(span * 0.5f, 0.015f, 0.05f), Vector3.down,out hit, orientation, armLength * 1.6f,_handRailLayer, QueryTriggerInteraction.Ignore);

        return found && hit.normal.y > 0.35f;
    }


    public void TryGetInteractable()
    {
        if (_isInteracting)
        {
            UpdateInteraction();
            return;
        }
        Vector3 origin = transform.position + transform.up;
        Vector3 center = origin + transform.forward * (_interactionBoxSize.z * 0.5f);

        float armLength = Vector3.Distance(_rightHand._constraint.data.root.position, _rightHand._constraint.data.mid.position) + Vector3.Distance(_rightHand._constraint.data.mid.position, _rightHand._constraint.data.tip.position);

        float reachDistance = armLength * 0.9f;

        float blendSpeed = 1f - Mathf.Exp(-15 * Time.deltaTime);

        Collider[] colliders = Physics.OverlapBox(center,_interactionBoxSize * 0.5f,transform.rotation,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);

        IInteractable interactable = null;
        Collider interactionCollider = null;

        foreach (Collider candidate in colliders)
        {
            interactable = candidate.GetComponentInParent<IInteractable>();

            if (interactable != null)
            {
                interactionCollider = candidate;
                break;
            }
        }

        bool canInteract = interactable != null;

        bool canReach = false;
        Vector3 contactPoint = Vector3.zero;

        if (canInteract)
        {
            Vector3 shoulderPosition = _rightHand._constraint.data.root.position;

            Door detectedDoor = interactable as Door;
            if(detectedDoor != null)
            {
                contactPoint = detectedDoor.DoorHandle.position;
            }
            else
            {
                contactPoint = interactionCollider.ClosestPoint(shoulderPosition);
            }

            canReach = Vector3.Distance(origin, contactPoint) <= _interactionDistance && Vector3.Distance(shoulderPosition, contactPoint) <= reachDistance;
        }
        _interactionUi.SetActive(canReach);

        if (!canInteract ||_interactAction == null ||_interactAction.action == null) return;

        if (_interactAction.action.triggered && canReach)
        {
            _isInteracting = true;
            _isReturning = false;

            _activeInteractable = interactable;
            _interactionCollider = interactionCollider;

            _interactionPoint =interactionCollider.transform.InverseTransformPoint(contactPoint);

            _rightHand._targetLocalPosition =transform.InverseTransformPoint(_rightHand._constraint.data.tip.position);

            _rightHand._constraint.data.target.SetPositionAndRotation(_rightHand._constraint.data.tip.position,_rightHand._constraint.data.tip.rotation);

            _interactionUi.SetActive(false);
        }
    }

    private void UpdateInteraction()
    {
    
        float blendSpeed = 1f - Mathf.Exp(-10 * Time.deltaTime);

        var data = _rightHand._constraint.data;

        if (_interactionCollider == null) _isReturning = true;

        if (!_isReturning)
        {
            Vector3 contactPoint = _interactionCollider.transform.TransformPoint(_interactionPoint);
            float armLength = Vector3.Distance(data.root.position, data.mid.position) + Vector3.Distance(data.mid.position, data.tip.position);

            bool outsideArmReach = Vector3.Distance(data.root.position, contactPoint) > armLength;

            if (outsideArmReach)
            {
                _isReturning = true;
                return;
            }

            Vector3 localContactPoint = transform.InverseTransformPoint(contactPoint);

            _rightHand._targetLocalPosition = Vector3.Lerp(_rightHand._targetLocalPosition,localContactPoint,blendSpeed);

            data.target.position = transform.TransformPoint(_rightHand._targetLocalPosition);

            _rightHand._constraint.weight = Mathf.Lerp(_rightHand._constraint.weight,1f,blendSpeed);

            if (Vector3.Distance(data.tip.position, contactPoint) < 0.03f)
            {
                _isReturning = true;
                _activeInteractable.Interact();
            }
        }
        else
        {
            _rightHand._constraint.weight = Mathf.Lerp(_rightHand._constraint.weight,0f,blendSpeed);

            if (_rightHand._constraint.weight < 0.01f)
            {
                ReleaseArm(_rightHand);
                _isInteracting = false;
                _isReturning = false;
                _activeInteractable = null;
                _interactionCollider = null;
            }
        }
    }


    private Quaternion GetContactRotation(ArmData arm, Vector3 normal, bool isHandrail)
    {
        Vector3 palmAxis;

        if (arm._palmAxis.sqrMagnitude > 0.0001f)
        {

            palmAxis = arm._palmAxis.normalized;
        }
        else
        {
            palmAxis = Vector3.forward;
        }

        //Vector3 referenceDirection = isHandrail ? transform.forward : transform.up;
        Vector3 fingerAxis = Vector3.ProjectOnPlane(arm._fingerAxis, palmAxis);

        if (isHandrail)
        {
            Quaternion naturalRotation = transform.rotation * arm._preparationRotation;

            Vector3 naturalPalmDirection = naturalRotation * palmAxis;

            Vector3 contactPalmDirection = -normal.normalized;

            Quaternion palmCorrection = Quaternion.FromToRotation(naturalPalmDirection,contactPalmDirection);

            return palmCorrection * naturalRotation;
        }

        if (fingerAxis.sqrMagnitude < 0.0001f)
        {
            Vector3 fallback;

            if (Mathf.Abs(palmAxis.y) < 0.9f)
            {
                fallback = Vector3.up;
            }
            else
            {
                fallback = Vector3.forward;
            }

            fingerAxis = Vector3.ProjectOnPlane(fallback, palmAxis);
        }

        Vector3 towardsWall = -normal.normalized;

        Vector3 referenceDirection = isHandrail ? transform.forward : transform.up;

        Vector3 fingersUp = Vector3.ProjectOnPlane(referenceDirection, towardsWall);

        if (fingersUp.sqrMagnitude < 0.0001f)
        {
            referenceDirection = Mathf.Abs(Vector3.Dot(towardsWall, Vector3.up)) < 0.9f? Vector3.up: Vector3.right;

            fingersUp = Vector3.ProjectOnPlane(referenceDirection, towardsWall);
        }

        Quaternion boneFrame = Quaternion.LookRotation(palmAxis, fingerAxis.normalized);
        Quaternion wallFrame = Quaternion.LookRotation(towardsWall, fingersUp.normalized);
        return wallFrame * Quaternion.Inverse(boneFrame);
    }
    private void OnDisable()
    {
        ReleaseArm(_leftHand);
        ReleaseArm(_rightHand);
        _interactAction?.action?.Disable();
    }

    private static void ReleaseArm(ArmData arm)
    {
        arm._constraint.weight = 0f;
        arm._hasTarget = false;
    }
}
