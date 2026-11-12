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
        public bool _walkingSupportLocked;
        public Vector3 _walkingSupportPosition;
        public float _walkingContactTime;
        public float _walkingLandingWait;
        public bool _walkingLandingConfirmed;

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
    [SerializeField, Min(0.05f)] private float _maximumWalkingStepReach = 0.35f;
    private float _nextWalkingStepTime;
    private int _walkingStepFinishedFrame = -1;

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
    public bool IsWalkingStairStepActive => _enableFootPositioning && _enableWalkingStairsLift &&(_leftFootLock._walkingLiftActive || _rightFootLock._walkingLiftActive);
    public bool IsLeftWalkingStairStepActive => _leftFootLock._walkingLiftActive;
    public bool IsRightWalkingStairStepActive => _rightFootLock._walkingLiftActive;



    [Header("Debug Settings")]
    [SerializeField] private bool _enableFootPositioning = true;

    public float StairMovementMultiplier
    {
        get
        {
            if (!IsWalkingStairStepActive) return 1f;

            FootLockData activeFoot = _leftFootLock._walkingLiftActive ? _leftFootLock: _rightFootLock;

            return activeFoot._walkingStepProgress >= 1f ? 0.55f : 0.7f;
        }
    }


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
            bool rightFirst = isMoving && _footStepping.RightFootHasStairPriority;

            if (rightFirst)
            {
                UpdateFootPosition(_footGroundDetection.RightFoot, _rightFootIK, _rightFootTarget, _rightFootLock, false);

                UpdateFootPosition(_footGroundDetection.LeftFoot, _leftFootIK, _leftFootTarget, _leftFootLock, true);
            }
            else
            {
                UpdateFootPosition(_footGroundDetection.LeftFoot, _leftFootIK,_leftFootTarget, _leftFootLock, true);

                UpdateFootPosition( _footGroundDetection.RightFoot, _rightFootIK,_rightFootTarget, _rightFootLock, false);
            }

            UpdateFootRotation(_footGroundDetection.LeftFoot, _leftFootTarget, _leftInitialRotation);
            UpdateFootRotation(_footGroundDetection.RightFoot, _rightFootTarget, _rightInitialRotation);
        }

        UpdateWalkingIkWeight(_footGroundDetection.LeftFoot, _leftFootIK, _leftDefaultIkWeight, isMoving, _enableFootPositioning && (_leftFootLock._walkingLiftActive || _leftFootLock._walkingSupportLocked));

        UpdateWalkingIkWeight(_footGroundDetection.RightFoot, _rightFootIK, _rightDefaultIkWeight, isMoving, _enableFootPositioning && (_rightFootLock._walkingLiftActive || _rightFootLock._walkingSupportLocked));

        UpdateHipsPosition();
    }


    #region IK Weight
    private void UpdateWalkingIkWeight(FootGroundDetection.FootData footData, TwoBoneIKConstraint footIK, float defaultWeight, bool isMoving, bool walkingStepActive)
    {

        if (walkingStepActive)
        {
            footIK.weight = 1f;
            return;
        }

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
        footLock._walkingSupportLocked = false;
        footLock._walkingStepProgress = 0f;
        footLock._walkingContactTime = 0f;
        footLock._walkingLandingWait = 0f;
        footLock._walkingLandingConfirmed = false;

    }

    private Vector3 ApplyWalkingStairLift(FootGroundDetection.FootData footData,FootLockData footLock,bool isLeftFoot,Vector3 basePosition)
    {
        if (!_enableWalkingStairsLift || _footStepping == null)
        {
            ResetWalkingLift(footLock);
            return basePosition;
        }

        FootLockData otherFootLock = isLeftFoot ? _rightFootLock : _leftFootLock;

        FootGroundDetection.FootData otherFootData =isLeftFoot? _footGroundDetection.RightFoot: _footGroundDetection.LeftFoot;

        Transform otherFootTarget =isLeftFoot ? _rightFootTarget : _leftFootTarget;

        bool ownFootSupported = IsFootSupported(footData);
        bool otherFootSupported = IsFootSupported(otherFootData);

        if (ownFootSupported && !footLock._walkingLiftActive && Time.time >= _nextWalkingStepTime)
        {
            footLock._walkingLiftConsumed = false;
        }

        bool footIsLowerOrEqual = footData._isOnGround &&otherFootData._isOnGround &&footData._groundHit.point.y <=otherFootData._groundHit.point.y + 0.02f;

        float liftAboveGround = footData._groundDistance - _footHeightOffset;

        bool isStartingSwing =footData._isOnGround &&liftAboveGround >= 0f &&liftAboveGround <= 0.12f && footData._verticalVelocity > 0.02f;

        bool ownFootCanBegin = ownFootSupported || isStartingSwing;

        bool canBeginStep = _footStepping.IsMoving && Time.time >= _nextWalkingStepTime && _walkingStepFinishedFrame != Time.frameCount &&!footLock._walkingLiftActive && !footLock._walkingLiftConsumed &&
            !otherFootLock._walkingLiftActive && ownFootCanBegin && otherFootSupported && footIsLowerOrEqual;

        if (canBeginStep &&_footStepping.TryGetPredictedGround(isLeftFoot, out RaycastHit predictedHit))
        {
            Vector3 destination = predictedHit.point + Vector3.up * _footHeightOffset;

            
            bool isCatchUpStep =
                otherFootLock._walkingLandingConfirmed &&otherFootSupported &&
                footData._groundHit.point.y <otherFootData._groundHit.point.y - 0.02f &&
                Mathf.Abs(predictedHit.point.y - otherFootData._groundHit.point.y) <= 0.035f &&
                Mathf.Abs( destination.y -otherFootLock._walkingStepEnd.y ) <= 0.035f &&
                Vector3.Distance( otherFootData._footTransform.position,otherFootLock._walkingStepEnd) <= 0.06f;

            Vector3 planarStep = destination - footData._footTransform.position;

            planarStep.y = 0f;

            
            if (!CanLegReachWalkingDestination(isLeftFoot, destination))
            {
                return basePosition;
            }

            
            if (!isCatchUpStep &&planarStep.sqrMagnitude > _maximumWalkingStepReach * _maximumWalkingStepReach)
            {
                return basePosition;
            }

            float rise = predictedHit.point.y - footData._groundHit.point.y;

            float clearance = Mathf.Max(_stairClearance, _footStepping.StepHeight);

            float maxHeight = basePosition.y + _maxFootCorrection;

            if (rise > 0.02f && maxHeight > destination.y + _stairClearance)
            {
                footLock._walkingLiftActive = true;
                footLock._walkingLiftConsumed = true;
                footLock._walkingLandingConfirmed = false;
                otherFootLock._walkingLandingConfirmed = false;
                footLock._walkingStepStart = basePosition;
                footLock._walkingStepEnd = destination;
                footLock._walkingStepProgress = 0f;
                footLock._walkingContactTime = 0f;
                footLock._walkingLandingWait = 0f;

                footLock._walkingStepApex = Mathf.Min(Mathf.Max(basePosition.y, destination.y) + clearance,maxHeight);

                
                otherFootLock._walkingSupportLocked = true;
                otherFootLock._walkingSupportPosition = otherFootData._footTransform.position;

                otherFootLock._walkingSupportPosition.y = otherFootData._groundHit.point.y + _footHeightOffset;

                
                otherFootTarget.position = otherFootLock._walkingSupportPosition;
            }
        }

        if (!footLock._walkingLiftActive) return basePosition;

        footLock._walkingStepProgress += Time.deltaTime / Mathf.Max(_stairStepDuration, 0.1f);

        float stepProgress = Mathf.Clamp01(footLock._walkingStepProgress);

        float horizontalProgress = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 1f, stepProgress));

        Vector3 position = Vector3.Lerp(footLock._walkingStepStart, footLock._walkingStepEnd, horizontalProgress);

        if (stepProgress < 0.3f)
        {
            float liftProgress = Mathf.SmoothStep(0f, 1f, stepProgress / 0.3f);

            position.y = Mathf.Lerp(footLock._walkingStepStart.y, footLock._walkingStepApex,liftProgress);
        }
        else
        {
            float landingProgress = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.65f, 1f, stepProgress));

            position.y = Mathf.Lerp(footLock._walkingStepApex,footLock._walkingStepEnd.y,landingProgress);
        }

        if (stepProgress >= 1f)
        {
            //Ajuda a nao deixar a perna para tras mas ainda nao esta a resolver 
            if (!CanLegReachWalkingDestination(isLeftFoot, footLock._walkingStepEnd))
            {
                FinishWalkingStairStep(footLock, otherFootLock, false);
                return basePosition;
            }

            position = footLock._walkingStepEnd;

            footLock._walkingLandingWait += Time.deltaTime;

            bool reachedDestination = Vector3.Distance(footData._footTransform.position,footLock._walkingStepEnd) <= 0.05f;

            bool correctGroundHeight =footData._isOnGround &&Mathf.Abs(footData._groundHit.point.y -(footLock._walkingStepEnd.y - _footHeightOffset)) <= 0.035f;

            bool landed = reachedDestination &&correctGroundHeight && IsFootSupported(footData);

            footLock._walkingContactTime = landed? footLock._walkingContactTime + Time.deltaTime : 0f;

            if (footLock._walkingContactTime >= 0.06f)
            {
                FinishWalkingStairStep( footLock, otherFootLock, true);
            }
            else if (footLock._walkingLandingWait >= 0.8f)
            {
              
                FinishWalkingStairStep(footLock, otherFootLock, false);
            }
        }

        return position;
    }
    #endregion
    #region Foot
    private void UpdateFootPosition(FootGroundDetection.FootData footData,TwoBoneIKConstraint footIK,Transform footTarget,FootLockData footLock,bool isLeftFoot)
    {

        FootLockData otherFootLock = isLeftFoot ? _rightFootLock : _leftFootLock;

        if (_enableWalkingStairsLift &&footLock._walkingSupportLocked &&otherFootLock._walkingLiftActive)
        {
            footTarget.position = footLock._walkingSupportPosition;
            return;
        }

        footLock._walkingSupportLocked = false;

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

            if (!footLock._walkingLiftActive &&_walkingStepFinishedFrame != Time.frameCount &&_footGroundDetection.TryGetGroundAtPosition( walkingPosition, out RaycastHit groundHit) && groundHit.normal.y >= 0.65f)
            {
                walkingPosition.y = Mathf.Max(walkingPosition.y, groundHit.point.y + _footHeightOffset);
            }

            bool controlledStairPosition = footLock._walkingLiftActive ||_walkingStepFinishedFrame == Time.frameCount;

            footTarget.position = controlledStairPosition? walkingPosition: Vector3.MoveTowards(footTarget.position,walkingPosition,Mathf.Max(0.1f, _footPositionSpeed) * Time.deltaTime);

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

    private bool IsFootSupported(FootGroundDetection.FootData footData)
    {
        if (!footData._isOnGround || footData._groundHit.normal.y < 0.65f)
        {
            return false;
        }

        
        return Mathf.Abs(footData._groundDistance - _footHeightOffset) <= 0.035f;
    }
    private bool CanLegReachWalkingDestination(bool isLeftFoot,Vector3 destination)
    {
        TwoBoneIKConstraint constraint = isLeftFoot ? _leftFootIK : _rightFootIK;

        Transform upperLeg = constraint.data.root;
        Transform lowerLeg = constraint.data.mid;
        Transform foot = constraint.data.tip;

        float legLength =Vector3.Distance(upperLeg.position, lowerLeg.position) + Vector3.Distance(lowerLeg.position, foot.position);

        float maximumReach = legLength * _maxLegExtension;

        return (destination - upperLeg.position).sqrMagnitude <= maximumReach * maximumReach;
    }

    private void FinishWalkingStairStep( FootLockData footLock,FootLockData otherFootLock, bool landed)
    {

        footLock._walkingLiftActive = false;
        footLock._walkingLandingConfirmed = landed;

        otherFootLock._walkingSupportLocked = false;

        _walkingStepFinishedFrame = Time.frameCount;

        
        _nextWalkingStepTime = landed ? Time.time : Time.time + 0.5f;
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
