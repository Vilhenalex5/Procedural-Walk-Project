using System;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.Animations.Rigging;

public class ProceduralFootIK : MonoBehaviour
{

    [Header("References")]
    private FootGroundDetection _footGroundDetection;

    [Header("Foot IK Configuration")]
    [SerializeField] private TwoBoneIKConstraint _leftFootIK;
    [SerializeField] private TwoBoneIKConstraint _rightFootIK;


    [Header("Foot Targets")]
    [SerializeField] private Transform _leftFootTarget;
    [SerializeField] private Transform _rightFootTarget;

    [Header("Foot Placement Settings")]
    [SerializeField] private float _footHeightOffset;
    [SerializeField] private float _maxCorrection;
    [SerializeField] private float _positionBlendSpeed;

    [Header("Foot Rotation Settings")]
    [SerializeField] private float _footRotationSpeed;
    private Quaternion _leftInitialRotation;
    private Quaternion _rightInitialRotation;


    [Header("Leg Reach Settings")]
    [SerializeField, Range(0.8f, 1f)] private float _maxLegExtension;

    [Header("Hips Settings")]
    [SerializeField] private Transform _hipsTarget;
    [SerializeField] private float _hipsHeightOffset;
    [SerializeField] private float _hipsBlendSpeed;
    [SerializeField] private float _maxHipsCorrection;
    private Vector3 _initialHipsPosition;
    private float _currentHipsHeightOffsetf;


    [Header("IK Weight Settings")]
    [SerializeField] private float _fullIKDistance;
    [SerializeField] private float _deactiveIKDistance;
    [SerializeField] private float _ikBlendSpeed;


    [Header("Debug Settings")]
    [SerializeField] private bool _enableFootPositioning = true;


    private void Awake()
    {
        _footGroundDetection = GetComponent<FootGroundDetection>();
    }


    private void Start()
    {
        _initialHipsPosition = _hipsTarget.localPosition;


        _leftInitialRotation = Quaternion.Inverse(transform.rotation) * _leftFootTarget.rotation;
        _rightInitialRotation = Quaternion.Inverse(transform.rotation) * _rightFootTarget.rotation;
    }

    private void LateUpdate()
    {
        if (_enableFootPositioning)
        {
            UpdateFootPosition(_footGroundDetection.LeftFoot,_leftFootIK,_leftFootTarget);

            UpdateFootPosition( _footGroundDetection.RightFoot,_rightFootIK,_rightFootTarget);

            UpdateFootRotation(_footGroundDetection.LeftFoot, _leftFootTarget, _leftInitialRotation);
            UpdateFootRotation(_footGroundDetection.RightFoot, _rightFootTarget, _rightInitialRotation);
        }

        UpdateHipsPosition();
    }


    #region Foot
    private void UpdateFootPosition(FootGroundDetection.FootData footData, TwoBoneIKConstraint footIK, Transform footTarget)
    {

        Vector3 originalPosition = footData._footTransform.position;

        Vector3 targetedPosition = originalPosition;


        if (footData._isOnGround)
        {
            targetedPosition.y =
                footData._groundHit.point.y + _footHeightOffset;
        }

        footTarget.position = targetedPosition;

    }

    private void UpdateFootRotation(FootGroundDetection.FootData footData,Transform footTarget,Quaternion initialRotation)
    {
        if (!footData._isOnGround || footData._state != FootGroundDetection.FootState.Standing) return;

        Vector3 groundNormal = footData._groundHit.normal;

        Quaternion playerRotation =transform.rotation * initialRotation;

        Quaternion terrainCorrection =Quaternion.FromToRotation(Vector3.up, groundNormal);

        Quaternion targetRotation =terrainCorrection * playerRotation;

        float blend = 1f - Mathf.Exp(-_footRotationSpeed * Time.deltaTime);

        footTarget.rotation = Quaternion.Slerp( footTarget.rotation,targetRotation, blend);
    }


    private void UpdateFootIKWeight(FootGroundDetection.FootData footData, TwoBoneIKConstraint footIK)
    {
        float targetWeight = 0f;

        if (footData._isOnGround)
        {
            targetWeight = 1f - Mathf.InverseLerp(_fullIKDistance, _deactiveIKDistance, footData._groundDistance);
        }
        float blend = 1f - Mathf.Exp(-_ikBlendSpeed * Time.deltaTime);

        footIK.weight = Mathf.Lerp(footIK.weight, targetWeight, blend);
    }


    #endregion

    #region Hips
    private void UpdateHipsPosition()
    {

        float leftOffset = CalculateHipsOffsetRequired(_leftFootIK, _leftFootTarget);
        float rightOffset = CalculateHipsOffsetRequired(_rightFootIK, _rightFootTarget);

        float targetHipsCorrection = Mathf.Min(leftOffset, rightOffset);

        targetHipsCorrection = Mathf.Clamp(targetHipsCorrection, -_maxHipsCorrection, 0f);

        float blend = 1f - Mathf.Exp(-_hipsBlendSpeed * Time.deltaTime);


        _currentHipsHeightOffsetf = Mathf.Lerp(_currentHipsHeightOffsetf, targetHipsCorrection, blend);

        _hipsTarget.localPosition = _initialHipsPosition + Vector3.up * _currentHipsHeightOffsetf;

    }





    private float CalculateHipsOffsetRequired(TwoBoneIKConstraint footIK, Transform footTarget)
    {
        Transform upperLeg = footIK.data.root;
        Transform lowerLeg = footIK.data.mid;
        Transform foot = footIK.data.tip;

        float upperLegLength = Vector3.Distance(upperLeg.position, lowerLeg.position);

        float loweLegLength = Vector3.Distance(lowerLeg.position, foot.position);


        float maxReach = (upperLegLength + loweLegLength) * _maxLegExtension;

        Vector3 hipsPosition = upperLeg.position;
        Vector3 targetPosition = footTarget.position;

        Vector2 horizontalOffset = new Vector2(targetPosition.x - hipsPosition.x, targetPosition.z - hipsPosition.z);

        float horizontalDistance = horizontalOffset.magnitude;

        if(horizontalDistance >= maxReach)
        {
            return 0;
        }

        float allowedVerticalDistance = Mathf.Sqrt(maxReach * maxReach - horizontalDistance * horizontalDistance);

        float maximumHipHeight = targetPosition.y + allowedVerticalDistance;

        float requiredOffset = maximumHipHeight - hipsPosition.y + _currentHipsHeightOffsetf;

        return Mathf.Min(requiredOffset, 0f);
    }
    #endregion
   
}
