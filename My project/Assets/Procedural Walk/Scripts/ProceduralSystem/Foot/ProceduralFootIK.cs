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


    [Header("Hips Settings")]
    [SerializeField] private Transform _hipsTarget;
    [SerializeField] private float _hipsHeightOffset = 0.1f;
    [SerializeField] private float _hipsBlendSpeed = 10f;
    [SerializeField] private float _maxHipsCorrection = 0.5f;
    private Vector3 _initialHipsPosition;
    private float _currentHipsHeightOffsetf;


    private void Awake()
    {
        _footGroundDetection = GetComponent<FootGroundDetection>();
    }
    private void Start()
    {
        _initialHipsPosition = _hipsTarget.position;
    }
    private void LateUpdate()
    {
        UpdateFootPosition(_footGroundDetection.LeftFoot, _leftFootIK, _leftFootTarget);
        UpdateFootPosition(_footGroundDetection.RightFoot, _rightFootIK, _rightFootTarget);

        UpdateHipsPosition();
    }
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



        //if (footData._isOnGround)
        //{
        //    float targetHeight = footData._groundHit.point.y + _footHeightOffset;
        //    float correctedHeight = Mathf.Clamp(targetHeight - originalPosition.y, -_maxCorrection, _maxCorrection);

        //    targetedPosition.y = correctedHeight;
        //}
        //float positionBlend = 1f - Mathf.Exp(-_positionBlendSpeed * Time.deltaTime);

        //footTarget.position = Vector3.Lerp(footTarget.position, targetedPosition, positionBlend);
    }

    private void UpdateHipsPosition()
    {
        FootGroundDetection.FootData leftFoot = _footGroundDetection.LeftFoot;
        FootGroundDetection.FootData rightFoot = _footGroundDetection.RightFoot;

        float rightFootCorrection = 0f;
        float leftFootCorrection = 0f;

        // Calculate the average height corection of each foot

        if (rightFoot._isOnGround)
        {
            rightFootCorrection = rightFoot._groundHit.point.y + _footHeightOffset - rightFoot._footTransform.position.y;

        }
        if (leftFoot._isOnGround)
        {
            leftFootCorrection = leftFoot._groundHit.point.y + _footHeightOffset - leftFoot._footTransform.position.y;
        }

        // get the the biggest height correction of foot 

        float targetHipsCorrection = Mathf.Min(leftFootCorrection, rightFootCorrection);

        targetHipsCorrection = Mathf.Clamp(targetHipsCorrection, -_maxHipsCorrection, 0f);

        float blend = 1f - Mathf.Exp(-_hipsBlendSpeed * Time.deltaTime);

        Debug.Log($"Left Foot Correction: {leftFootCorrection}, Right Foot Correction: {rightFootCorrection}, Target Hips Value: {targetHipsCorrection}");

        _currentHipsHeightOffsetf = Mathf.Lerp(_currentHipsHeightOffsetf, targetHipsCorrection, blend);

        _hipsTarget.localPosition = _initialHipsPosition + Vector3.up * _currentHipsHeightOffsetf;
    }



    //private void UpdateHipsPosition()
    //{
    //    FootGroundDetection.FootData leftFoot = _footGroundDetection.LeftFoot;

    //    FootGroundDetection.FootData rightFoot = _footGroundDetection.RightFoot;

    //    float rightFootCorrection = 0f;
    //    float leftFootCorrection = 0f;

    //    // Calculate the vertical correction for each foot.
    //    if (rightFoot._isOnGround)
    //    {
    //        rightFootCorrection = rightFoot._groundHit.point.y + _footHeightOffset - rightFoot._footTransform.position.y;
    //    }

    //    if (leftFoot._isOnGround)
    //    {
    //        leftFootCorrection = leftFoot._groundHit.point.y + _footHeightOffset - leftFoot._footTransform.position.y;
    //    }

    //    // Select the lowest correction.
    //    float targetHipsCorrection = Mathf.Min(leftFootCorrection, rightFootCorrection);

    //    // Limit the downward correction.
    //    targetHipsCorrection = Mathf.Clamp(targetHipsCorrection, -_maxHipsCorrection, 0f);

    //    // Smooth the hips movement.
    //    float blend = 1f - Mathf.Exp(-_hipsBlendSpeed * Time.deltaTime);

    //    _currentHipsHeightOffsetf = Mathf.Lerp(_currentHipsHeightOffsetf, targetHipsCorrection, blend);

    //    // Apply the offset relative to the initial local position.
    //    _hipsTarget.localPosition = _initialHipsPosition + Vector3.up * _currentHipsHeightOffsetf;
    //}


}
