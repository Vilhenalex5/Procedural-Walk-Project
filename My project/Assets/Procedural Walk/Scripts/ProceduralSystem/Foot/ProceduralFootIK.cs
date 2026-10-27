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
    [SerializeField] private float _footHeightOffset = 0.1f;
    [SerializeField] private float _maxCorrection = 0.0f;
    [SerializeField] private float _positionBlendSpeed = 10f;

    [Header("Leg Reach Settings")]
    [SerializeField, Range(0.8f, 1f)] private float _maxLegExtension;

    [Header("Hips Settings")]
    [SerializeField] private Transform _hipsTarget;
    [SerializeField] private float _hipsHeightOffset = 0.1f;
    [SerializeField] private float _hipsBlendSpeed = 10f;
    [SerializeField] private float _maxHipsCorrection = 0.5f;
    [SerializeField] private float _additionalHipsOffset = 0.15f;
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
    }
    private void LateUpdate()
    {
        if (_enableFootPositioning)
        {
            UpdateFootPosition(_footGroundDetection.LeftFoot,_leftFootIK,_leftFootTarget);

            UpdateFootPosition( _footGroundDetection.RightFoot,_rightFootIK,_rightFootTarget);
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

        // Green: desired foot target position.
        Debug.DrawRay(targetedPosition, Vector3.up * 0.2f, Color.green);

        // Yellow: distance between the actual foot and its target.
        Debug.DrawLine(
            footData._footTransform.position,
            footTarget.position,
            Color.yellow
        );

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

        //FootGroundDetection.FootData leftFoot = _footGroundDetection.LeftFoot;
        //FootGroundDetection.FootData rightFoot = _footGroundDetection.RightFoot;


        //if (rightFoot._isOnGround)
        //{
        //    rightFootCorrection = rightFoot._groundHit.point.y + _footHeightOffset - rightFoot._footTransform.position.y;

        //}
        //if (leftFoot._isOnGround)
        //{
        //    leftFootCorrection = leftFoot._groundHit.point.y + _footHeightOffset - leftFoot._footTransform.position.y;
        //}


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
