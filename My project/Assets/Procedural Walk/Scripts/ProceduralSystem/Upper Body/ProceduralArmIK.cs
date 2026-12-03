using System;
using System.Runtime.CompilerServices;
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
    [SerializeField] private InputAction _interactAction;
    [SerializeField] private float _interactionDistance;
    [SerializeField] private Vector3 _interactionBoxSize;
    [SerializeField] private GameObject _interactionUi;

    private void Start()
    {
        InitializeArm(_leftHand, -1f);
        InitializeArm(_rightHand, 1f);
    }
    private void Update()
    {
        UpdateArm(_leftHand);
        UpdateArm(_rightHand);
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

            float prepare = Mathf.InverseLerp(Mathf.Max(detectionDistance, reachDistance + 0.05f),reachDistance,distance);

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
        if(Physics.BoxCast(transform.position, _interactionBoxSize, transform.forward, out RaycastHit hit, transform.rotation, _interactionDistance))
        {
            if (hit.collider.TryGetComponent(out IInteractable interactable))
            {
                _interactionUi.SetActive(true);
                if(_interactAction.triggered)
                {
                    interactable.Interact();
                }

               
            }
            else
            {
                _interactionUi.SetActive(false);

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

        Vector3 fingerAxis = Vector3.ProjectOnPlane(arm._fingerAxis, palmAxis);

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
    }

    private static void ReleaseArm(ArmData arm)
    {
        arm._constraint.weight = 0f;
        arm._hasTarget = false;
    }
}
