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


    private void Awake()
    {
        _footGroundDetection = GetComponent<FootGroundDetection>();
    }
    private void LateUpdate()
    {
        UpdateFootPosition(_footGroundDetection.LeftFoot, _leftFootIK, _leftFootTarget);
        UpdateFootPosition(_footGroundDetection.RightFoot, _rightFootIK, _rightFootTarget);
    }
    private void UpdateFootPosition(FootGroundDetection.FootData footData, TwoBoneIKConstraint footIK, Transform footTarget)
    {

        Vector3 originalPosition = footData._footTransform.position;

        Vector3 targetedPosition = originalPosition;

        targetedPosition.y = footData._groundHit.point.y + _footHeightOffset;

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


}
