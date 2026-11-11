using System;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.Animations.Rigging;

[DefaultExecutionOrder(0)]
public class ProceduralFootIK : MonoBehaviour
{

    [Header("References")]
    private FootGroundDetection _footGroundDetection;

    [System.Serializable]
    private class FootLockData
    {
        public bool _isLocked;
        public Vector3 _lockedPosition;
        public bool _isProceduralStepping;
        public bool _walkingLiftActive;
        public bool _walkingLiftConsumed;

        public Vector3 _walkingStepStart;
        public Vector3 _walkingStepEnd;

        public float _walkingStepProgress;
        public float _walkingStepApex;

    }

    [Header("Foot IK Configuration")]
    [SerializeField] private TwoBoneIKConstraint _leftFootIK;
    [SerializeField] private TwoBoneIKConstraint _rightFootIK;

    [Header("IK Weight Settings")]
    [SerializeField] private float _fullIKDistance;
    [SerializeField] private float _deactiveIKDistance;
    [SerializeField] private float _ikBlendSpeed;

    [Header("Walking IK Settings")]
    [SerializeField, Range(0f, 1f)] private float _walkingSwingIkWeight;

    private float _leftDefaultIkWeight;
    private float _rightDefaultIkWeight;
    private bool _defaultIkWeightsStored;

    [Header("Walking Stair Settings")]
    [SerializeField] private bool _enableWalkingStairsLift;
    [SerializeField] private float _stairClearance;
    [SerializeField] private float _stairStepDuration;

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


    [Header("Procedural Foot Stepping")]
    [SerializeField] private ProceduralFootStepping _footStepping;


    [Header("Foot Position Smoothing")]
    [SerializeField] private float _footPositionSpeed = 15f;
    [SerializeField] private float _maxFootCorrection = 0.3f;

    [Header("Foot Locking")]
    [SerializeField] private bool _enableFootLocking = true;

    private FootLockData _leftFootLock = new FootLockData();
    private FootLockData _rightFootLock = new FootLockData();

    public bool IsLeftFootLocked => _leftFootLock._isLocked;
    public bool IsRightFootLocked => _rightFootLock._isLocked;

    public Vector3 LeftLockedPosition => _leftFootLock._lockedPosition;
    public Vector3 RightLockedPosition => _rightFootLock._lockedPosition;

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


        _leftDefaultIkWeight = _leftFootIK.weight;
        _rightDefaultIkWeight = _rightFootIK.weight;

        _defaultIkWeightsStored = true;
    }

    private void LateUpdate()
    {
        bool isMoving = _enableFootPositioning && _footStepping != null && _footStepping.IsMoving;


        if (_enableFootPositioning)
        {
            UpdateFootPosition(_footGroundDetection.LeftFoot,_leftFootIK,_leftFootTarget, _leftFootLock, true);

            UpdateFootPosition( _footGroundDetection.RightFoot,_rightFootIK,_rightFootTarget, _rightFootLock, false);

            UpdateFootRotation(_footGroundDetection.LeftFoot, _leftFootTarget, _leftInitialRotation);
            UpdateFootRotation(_footGroundDetection.RightFoot, _rightFootTarget, _rightInitialRotation);
        }

        UpdateWalkingIkWeight(_footGroundDetection.LeftFoot, _leftFootIK, _leftDefaultIkWeight, isMoving, _enableFootPositioning && _leftFootLock._walkingLiftActive);

        UpdateWalkingIkWeight(_footGroundDetection.RightFoot, _rightFootIK, _rightDefaultIkWeight, isMoving, _enableFootPositioning && _rightFootLock._walkingLiftActive);

        UpdateHipsPosition();
    }


    #region IK Weight
    private void UpdateWalkingIkWeight(FootGroundDetection.FootData footData, TwoBoneIKConstraint footIK, float defaultWeight, bool isMoving, bool walkingStepActive)
    {
        float targetWeight = defaultWeight;

        if (isMoving && !walkingStepActive)
        {
            if(!footData._isOnGround)
            {
                targetWeight = 0f;
            }
            else if(footData._state == FootGroundDetection.FootState.Stepping)
            {
                targetWeight = Mathf.Min(defaultWeight, _walkingSwingIkWeight);
            }
        }
        float blend = 1f - Mathf.Exp(-_ikBlendSpeed * Time.deltaTime);

        footIK.weight = Mathf.Lerp(footIK.weight, targetWeight, blend);
    }


    private void OnDisable()
    {
        ResetWalkingLift(_leftFootLock);
        ResetWalkingLift(_rightFootLock);

        if (!_defaultIkWeightsStored) return;

        if (_leftFootIK != null)_leftFootIK.weight = _leftDefaultIkWeight;

        if (_rightFootIK != null) _rightFootIK.weight = _rightDefaultIkWeight;
    }
    #endregion
    #region Procerural foot stepping
    public void BeginProceduralStep(bool isLeftFoot)
    {
        FootLockData footLock = isLeftFoot ? _leftFootLock : _rightFootLock;

        footLock._isLocked = false;
        footLock._isProceduralStepping = true;
    }

    public void EndProceduralStep(bool isLeftFoot, Vector3 lockedPosition)
    {
        FootLockData footLock = isLeftFoot ? _leftFootLock : _rightFootLock; 

        footLock._lockedPosition = lockedPosition;
        footLock._isLocked = true;
        footLock._isProceduralStepping = false;
    }

    private static void ResetWalkingLift(FootLockData footLock)
    {
        footLock._walkingLiftActive = false;
        footLock._walkingLiftConsumed = false;
        footLock._walkingStepProgress = 0f ;
        
    }

    private Vector3 ApplyWalkingStairLift(FootGroundDetection.FootData footData, FootLockData footLock, bool isLeftFoot, Vector3 basePosition)
    {

       if(!_enableWalkingStairsLift || _footStepping == null)
        {
            ResetWalkingLift(footLock);
            return basePosition;
        }

        bool isSupporting = footData._state == FootGroundDetection.FootState.Standing;

        //float supportedHeight = footData._groundHit.point.y + _footHeightOffset;

        if(isSupporting && !footLock._walkingLiftActive)
        {
            footLock._walkingLiftConsumed = false;
        }

        FootLockData otherFootLock = isLeftFoot ? _rightFootLock: _leftFootLock;

        FootGroundDetection.FootData otherFootData = isLeftFoot ? _footGroundDetection.RightFoot : _footGroundDetection.LeftFoot;

        bool otherFootSupporting =otherFootData._isOnGround &&otherFootData._state == FootGroundDetection.FootState.Standing;

        bool footIsLowerOrEqual = footData._isOnGround && otherFootData._isOnGround &&footData._groundHit.point.y <= otherFootData._groundHit.point.y + 0.02f;

        bool canBeginStep = _footStepping.IsMoving && footData._isOnGround && !footLock._walkingLiftActive &&!footLock._walkingLiftConsumed &&!otherFootLock._walkingLiftActive && otherFootSupporting && footIsLowerOrEqual;

        if (canBeginStep && _footStepping.TryGetPredictedGround(isLeftFoot, out RaycastHit predictedHit))
        {
            Vector3 destination = predictedHit.point + Vector3.up * _footHeightOffset;

            float clearance = Mathf.Max(_stairClearance, _footStepping.StepHeight);

            float maxHeight = basePosition.y + _maxFootCorrection;

            if (maxHeight > destination.y + _stairClearance)
            {
                footLock._walkingLiftActive = true;
                footLock._walkingLiftConsumed = true;

                footLock._walkingStepStart = basePosition;
                footLock._walkingStepEnd = destination;
                footLock._walkingStepProgress = 0f;

                footLock._walkingStepApex = Mathf.Min(Mathf.Max(basePosition.y, destination.y) + clearance, maxHeight);
            }
        }

        if (!footLock._walkingLiftActive)
        {
            return basePosition;
        }

        footLock._walkingStepProgress += Time.deltaTime / Mathf.Max(_stairStepDuration, 0.1f);

        float t = Mathf.Clamp01(footLock._walkingStepProgress);

        float horizontalProgress = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 1, t));

        Vector3 position = Vector3.Lerp(footLock._walkingStepStart, footLock._walkingStepEnd, horizontalProgress);

        if (t < 0.3f)
        {
            float liftProgress = Mathf.SmoothStep(0f, 1f, t / 0.3f);
            position.y = Mathf.Lerp(footLock._walkingStepStart.y, footLock._walkingStepApex, liftProgress);
        }
        else
        {
            float landingProgress = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.65f, 1f, t));
            position.y = Mathf.Lerp(footLock._walkingStepApex, footLock._walkingStepEnd.y, landingProgress);
        }
        if (t >= 1f)
        {
            footLock._walkingLiftActive = false;
        }

        return position;
        

    }
    #endregion
    #region Foot
    private void UpdateFootPosition(FootGroundDetection.FootData footData,TwoBoneIKConstraint footIK,Transform footTarget,FootLockData footLock,bool isLeftFoot)
    {


        bool isStepping = _footStepping != null && _footStepping.IsMoving;

        Vector3 animatedPosition = footData._footTransform.position;

        if(isStepping || footLock._walkingLiftActive)
        {
            footLock._isLocked = false;
            footLock._isProceduralStepping = false;

            Vector3 walkingPosition = animatedPosition;

            if (footData._isOnGround)
            {
                //float minimumFootHeight =footData._groundHit.point.y + _footHeightOffset;

                walkingPosition.y = Mathf.Max( walkingPosition.y, footData._groundHit.point.y + _footHeightOffset);
            }

            walkingPosition = ApplyWalkingStairLift(footData, footLock, isLeftFoot, walkingPosition);

            if (_footGroundDetection.TryGetGroundAtPosition(walkingPosition, out RaycastHit groundHit) && groundHit.normal.y >= 0.65f)
            {
                walkingPosition.y = Mathf.Max(walkingPosition.y, groundHit.point.y + _footHeightOffset);
            }

            footTarget.position = walkingPosition;
            footTarget.rotation = footData._footTransform.rotation;

            return;
        }

        ResetWalkingLift(footLock);

        if (footLock._isProceduralStepping)
        {
            footTarget.position = _footStepping.CurrentStepPosition;
            return;
        }

        Vector3 targetedPosition = animatedPosition;

        if (footData._isOnGround)
        {
            targetedPosition.y = footData._groundHit.point.y + _footHeightOffset;
        }

        bool shouldLock =_enableFootLocking && footData._state == FootGroundDetection.FootState.Standing && footData._isOnGround;

        if (footLock._isLocked)
        {
            targetedPosition = footLock._lockedPosition;
        }
        else if (shouldLock)
        {
            footLock._lockedPosition = targetedPosition;
            footLock._isLocked = true;
        }

        footTarget.position = targetedPosition;

        if (footLock._isLocked)
        {
            Debug.DrawRay(footLock._lockedPosition,Vector3.up * 0.4f,Color.green);
        }
    }

    private void UpdateFootRotation(FootGroundDetection.FootData footData,Transform footTarget,Quaternion initialRotation)
    {
        if (!footData._isOnGround || footData._state != FootGroundDetection.FootState.Standing) return;

        Vector3 groundNormal = footData._groundHit.normal;

        Quaternion playerRotation =transform.rotation * initialRotation;

        Quaternion terrainCorrection = Quaternion.FromToRotation(Vector3.up, groundNormal);

        Quaternion targetRotation = terrainCorrection * playerRotation;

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

    public void ReleaseFootForWalking()
    {
        _leftFootLock._isLocked = false;
        _leftFootLock._isProceduralStepping = false;

        _rightFootLock._isLocked = false;
        _rightFootLock._isProceduralStepping = false;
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
