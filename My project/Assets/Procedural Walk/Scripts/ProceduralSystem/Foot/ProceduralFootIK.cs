using UnityEngine;
using UnityEngine.Animations.Rigging;

[DefaultExecutionOrder(100)]
public class ProceduralFootIK : MonoBehaviour
{
    private class FootLockData
    {
        public bool locked;
        public Vector3 lockedPosition;
        public bool proceduralIdleStep;
        public Vector3 lastTarget;
        public bool wasMoving;
        public float transitionTime;
        public Vector3 transitionStart;
        public bool hasObstacle;
        public bool usedObstacleThisSwing;
        public float lowerGroundY;
        public FootGroundDetection.StairPrediction obstacle;
        public Quaternion rotationDelta = Quaternion.identity;
        public Quaternion lockedRotation = Quaternion.identity;
        public bool captureLockedRotation;
    }

    [Header("Foot IK Configuration")]
    [SerializeField] private TwoBoneIKConstraint _leftFootIK;
    [SerializeField] private TwoBoneIKConstraint _rightFootIK;

    [Header("Foot Targets")]
    [SerializeField] private Transform _leftFootTarget;
    [SerializeField] private Transform _rightFootTarget;

    [Header("Foot Placement Settings")]
    [SerializeField] private float _footHeightOffset = 0.1f;
    [SerializeField] private float _maxFootCorrection = 0.4f;

    [Header("Walking: animation drives the stride")]
    [SerializeField] private bool _enableWalkingStairsLift = true;
    [SerializeField] private float _anticipationTime = 0.12f;
    [SerializeField] private float _maximumPredictionDistance = 0.7f;
    [SerializeField] private float _swingDetectionHeight = 0.015f;
    [SerializeField] private float _stairClearance = 0.04f;
    [SerializeField] private float _verticalCorrectionSpeed = 3f;
    [SerializeField] private float _walkTransitionDuration = 0.12f;

    [Header("IK Weight Settings")]
    [SerializeField] private float _ikBlendSpeed = 12f;
    [SerializeField, Range(0f, 1f)] private float _walkingSwingIkWeight = 0.7f;

    [Header("Foot Rotation Settings")]
    [SerializeField] private float _footRotationSpeed = 12f;

    [Header("Leg Reach Settings")]
    [SerializeField, Range(0.8f, 1f)] private float _maxLegExtension = 0.9f;

    [Header("Hips Settings")]
    [SerializeField] private Transform _hipsTarget;
    [SerializeField] private float _hipsBlendSpeed = 10f;
    [SerializeField] private float _maxHipsCorrection = 0.5f;
    [SerializeField] private float _idleHipShift;
    [SerializeField] private float _idleHipSmoothSpeed = 5f;
    private float _smoothedIdleHipSway;

    [Header("Procedural Foot Stepping")]
    [SerializeField] private ProceduralFootStepping _footStepping;

    [Header("Foot Locking")]
    [SerializeField] private bool _enableFootLocking = true;

    [Header("Debug Settings")]
    [SerializeField] private bool _enableFootPositioning = true;
    [SerializeField] private bool _showWalkingTargets;

    private FootGroundDetection _ground;
    private readonly FootLockData _left = new FootLockData();
    private readonly FootLockData _right = new FootLockData();
    private float _leftDefaultWeight, _rightDefaultWeight;
    private Quaternion _leftInitialRotation, _rightInitialRotation;
    private Vector3 _initialHipsPosition;
    private float _hipsCorrection;
    private bool _initialized;
    private float FrameTime => Mathf.Clamp(Time.deltaTime, 0f, 0.05f);

    public float FootHeightOffset => Mathf.Max(0f, _footHeightOffset);
    public Transform LeftFootTarget => _leftFootTarget;
    public Transform RightFootTarget => _rightFootTarget;
    public bool IsLeftFootLocked => _left.locked;
    public bool IsRightFootLocked => _right.locked;
    public Vector3 LeftLockedPosition => _left.lockedPosition;
    public Vector3 RightLockedPosition => _right.lockedPosition;
    public bool IsWalkingStairStepActive => false;
    public bool IsLeftWalkingStairStepActive => false;
    public bool IsRightWalkingStairStepActive => false;
    public float StairMovementMultiplier => 1f;

    private void Awake()
    {
        _ground = GetComponent<FootGroundDetection>();
        _footStepping = GetComponent<ProceduralFootStepping>();
    }

    private void Start()
    {
       
        _leftDefaultWeight = _leftFootIK.weight;
        _rightDefaultWeight = _rightFootIK.weight;

        _leftInitialRotation = Quaternion.Inverse(transform.rotation) * _leftFootTarget.rotation;
        _rightInitialRotation = Quaternion.Inverse(transform.rotation) * _rightFootTarget.rotation;

        _initialHipsPosition = _hipsTarget.localPosition;
        _initialized = true;

        ResetState();
    }

    private void OnEnable()
    { 
        if (_initialized)
        {
           ResetState();
        }
    }
    private void OnDisable()
    {
        ClearWalkingAdaptations();
        if (!_initialized) return;
        _leftFootIK.weight = _leftDefaultWeight;
        _rightFootIK.weight = _rightDefaultWeight;
        _hipsTarget.localPosition = _initialHipsPosition;
        _hipsCorrection = 0f;
        ResetState();
    }

    private void Update()
    {
        if (!_initialized) return;

        if (!_enableFootPositioning)
        {
            ClearWalkingAdaptations();
            return;
        }

        if (_left.locked)
        {
            _leftFootTarget.position = _left.lastTarget;

            if (!_left.captureLockedRotation && _footStepping.IsIdleSupportFoot(true))
            {
                _leftFootTarget.rotation = _left.lockedRotation;
            }
        }

        if (_right.locked)
        {
            _rightFootTarget.position = _right.lastTarget;

            if (!_right.captureLockedRotation && _footStepping.IsIdleSupportFoot(false))
            {
                _rightFootTarget.rotation = _right.lockedRotation;
            }
        }
    }
    private void LateUpdate()
    {
        if (!_initialized) return;

        if (!_enableFootPositioning)
        {
            _leftFootIK.weight = 0f; _rightFootIK.weight = 0f;
            ClearWalkingAdaptations();
            ResetState();
            UpdateHips(true);

            return;
        }
        UpdateFoot(true);
        UpdateFoot(false);
        UpdateHips(false);
    }

    private void ResetState()
    {
        ResetFoot(_left, _leftFootTarget.position);
        ResetFoot(_right, _rightFootTarget.position);
    }

    private static void ResetFoot(FootLockData foot, Vector3 target)
    {
        foot.locked = false;
        foot.proceduralIdleStep = false;
        foot.lastTarget = target; 
        foot.wasMoving = false;
        foot.hasObstacle = false; 
        foot.usedObstacleThisSwing = false;
        foot.transitionTime = 0f;
        foot.transitionStart = target;
        foot.rotationDelta = Quaternion.identity;
        foot.lockedRotation = Quaternion.identity;
        foot.captureLockedRotation = false;
    }


    private void ClearWalkingAdaptations()
    {
        if (_ground == null) return;

        _ground.SetWalkingAdaptation(true, default);
        _ground.SetWalkingAdaptation(false, default);
    }

    public void BeginProceduralStep(bool isLeft)
    {
        FootLockData foot = isLeft ? _left : _right;
        foot.locked = false; foot.proceduralIdleStep = true;
    }
    public void EndProceduralStep(bool isLeft, Vector3 lockedPosition)
    {
        FootLockData foot = isLeft ? _left : _right;

        foot.lockedPosition = lockedPosition;
        foot.locked = true;
        foot.proceduralIdleStep = false;
        foot.captureLockedRotation = true;
    }
    public void ReleaseFootForWalking()
    {
        _left.locked = false;
        _right.locked = false;
        _left.proceduralIdleStep = false; 
        _right.proceduralIdleStep = false;
    }

    private void UpdateFoot(bool isLeft)
    {
        FootLockData foot = isLeft ? _left : _right;

        Transform target = isLeft ? _leftFootTarget : _rightFootTarget;

        TwoBoneIKConstraint leg = isLeft ? _leftFootIK : _rightFootIK;

        FootGroundDetection.FootData data = isLeft ? _ground.LeftFoot : _ground.RightFoot;

        Quaternion initialRotation = isLeft ? _leftInitialRotation : _rightInitialRotation;

        float defaultWeight = isLeft ? _leftDefaultWeight : _rightDefaultWeight;

        bool moving = _footStepping.IsMoving;
        Vector3 animated = data.AnimatedPosition;
        Quaternion rotation = data.AnimatedRotation;
        bool hasSurface = _ground.TryGetWalkingSurface(animated, out RaycastHit surface);
        Vector3 desired = animated;

        if (moving != foot.wasMoving)
        {
            foot.transitionTime = 0f;
            foot.transitionStart = foot.lastTarget;
            foot.hasObstacle = false;
            foot.usedObstacleThisSwing = false;
        }
        foot.transitionTime += FrameTime;

        float transition = Mathf.SmoothStep(0f, 1f, foot.transitionTime / Mathf.Max(0.02f, _walkTransitionDuration));

        if (moving)
        {
            foot.locked = false; 
            foot.proceduralIdleStep = false;
            if (_ground.AnimationPoseReady)
            {
                float groundY = hasSurface ? surface.point.y : animated.y - FootHeightOffset - data.NaturalLift;

                float walkingY = groundY + FootHeightOffset + data.NaturalLift;

                bool swing = data.NaturalLift > Mathf.Max(0.005f, _swingDetectionHeight);
                if (!swing)
                {
                    foot.hasObstacle = false;
                    foot.usedObstacleThisSwing = false;
                }
                if (_enableWalkingStairsLift && swing)
                {
                    Vector3 direction = _ground.MovementDirection;
                    float footSpeed = Mathf.Max(0f, Vector3.Dot(data.AnimatedPlanarVelocity, direction));
                    float lead = Mathf.Clamp(_ground.MinimumStairLiftDistance + Mathf.Max(_ground.MovementSpeed, footSpeed) * Mathf.Max(0.01f, _anticipationTime), _ground.MinimumStairLiftDistance + 0.02f, Mathf.Max(0.15f, _maximumPredictionDistance));

                    if (!foot.hasObstacle && !foot.usedObstacleThisSwing && direction.sqrMagnitude > 0.0001f && _ground.TryFindStairPrediction(animated, direction, Mathf.Max(lead, 0.3f), out FootGroundDetection.StairPrediction prediction))
                    {
                        foot.hasObstacle = true;
                        foot.usedObstacleThisSwing = true;
                        foot.obstacle = prediction;
                        foot.lowerGroundY = groundY;
                    }
                    if (foot.hasObstacle)
                    {
                        Vector3 currentDirection = _ground.MovementDirection;
                        Vector3 lateral = Vector3.Cross(Vector3.up, foot.obstacle.direction);
                        float lateralDistance = Mathf.Abs(Vector3.Dot(animated - foot.obstacle.landing.point, lateral));

                        if (currentDirection.sqrMagnitude < 0.0001f || Vector3.Dot(currentDirection, foot.obstacle.direction) < 0.5f || lateralDistance > _ground.LandingHalfWidth + 0.1f)
                        {
                            foot.hasObstacle = false;
                        }
                    }
                    if (foot.hasObstacle)
                    {
                        float along = Vector3.Dot(animated - foot.obstacle.frontPoint, foot.obstacle.direction);

                        float margin = _ground.MinimumStairLiftDistance;

                        float anticipation = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-lead, -margin, along));

                        float terrainY = Mathf.Lerp(foot.lowerGroundY, foot.obstacle.landing.point.y, anticipation);

                        float clearanceFade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, margin, along));

                        walkingY = Mathf.Max(walkingY, terrainY + FootHeightOffset + data.NaturalLift + Mathf.Max(0f, _stairClearance) * anticipation * clearanceFade);

                        if (along >= margin)
                        {
                            foot.hasObstacle = false;
                        }

                    }
                }

                float bound = Mathf.Max(0.01f, _maxFootCorrection);

                walkingY = Mathf.Clamp(walkingY, animated.y - bound, animated.y + bound);

                float correction = SmoothTerrainCorrection(data.AppliedVerticalCorrection, walkingY - animated.y, _verticalCorrectionSpeed, FrameTime);

                desired = WalkingTarget(animated, correction);

                desired.x = Mathf.Lerp(foot.transitionStart.x, animated.x, transition);
                desired.z = Mathf.Lerp(foot.transitionStart.z, animated.z, transition);
            }
            else
            {
                foot.hasObstacle = false;
            }
        }
        else
        {
            foot.hasObstacle = false;

            foot.usedObstacleThisSwing = false;

            if (foot.proceduralIdleStep)
            {
                desired = _footStepping.CurrentStepPosition;
            }
            else if (foot.locked)
            {
                desired = foot.lockedPosition;
            }

            else
            {
                if (data._isOnGround && data._groundHit.normal.y >= 0.65f)
                {
                    desired = data._groundHit.point + Vector3.up * FootHeightOffset;
                }

                desired = Vector3.Lerp(foot.transitionStart, desired, transition);
                desired.y = Mathf.MoveTowards(foot.lastTarget.y, desired.y, Mathf.Max(0.1f, _verticalCorrectionSpeed) * FrameTime);

                if (transition >= 1f && _enableFootLocking && _ground.IsFootSupported(data, FootHeightOffset))
                {
                    foot.locked = true;
                    foot.lockedPosition = desired;
                    foot.captureLockedRotation = true;
                }
            }
        }

        target.position = desired;
        foot.lastTarget = desired;
        foot.wasMoving = moving;

        if (!moving)
        {
            hasSurface = _ground.TryGetWalkingSurface(desired, out surface);
        }

        bool keepSupportRotation =!moving && foot.locked && !foot.captureLockedRotation && _footStepping.IsIdleSupportFoot(isLeft);

        if (keepSupportRotation)
        {
            target.rotation = foot.lockedRotation;

            foot.rotationDelta =foot.lockedRotation * Quaternion.Inverse(data.AnimatedRotation);
        }
        else
        {
            if ((!moving || data.NaturalLift <= _swingDetectionHeight) && hasSurface)
            {
                rotation =Quaternion.FromToRotation(Vector3.up, surface.normal) * transform.rotation * initialRotation;
            }

            Quaternion desiredDelta = rotation * Quaternion.Inverse(data.AnimatedRotation);

            float blend = 1f - Mathf.Exp(-Mathf.Max(0.1f, _footRotationSpeed) * FrameTime);

            foot.rotationDelta = Quaternion.Slerp(foot.rotationDelta,desiredDelta,blend);

            target.rotation = foot.rotationDelta * data.AnimatedRotation;

            if (!moving && foot.locked)
            {
                foot.lockedRotation = target.rotation;
                foot.captureLockedRotation = false;
            }
        }

        _ground.SetWalkingAdaptation(isLeft, new FootGroundDetection.WalkingAdaptation

        {
            enabled = moving && _ground.AnimationPoseReady,
            correction = desired.y - animated.y,
            referenceRootY = transform.position.y,
            rotationDelta = foot.rotationDelta,
            transitionStart = foot.transitionStart,
            horizontalBlend = transition,
            maxCorrection = Mathf.Max(0.01f, _maxFootCorrection)
        });

        float weight = defaultWeight;

        if (moving)
        {
            if (!_ground.AnimationPoseReady) weight = 0f;

            else
            {
                float normal = data.NaturalLift > _swingDetectionHeight ? Mathf.Min(defaultWeight, _walkingSwingIkWeight) : defaultWeight;

                float terrainInfluence = Mathf.Clamp01(Mathf.Abs(desired.y - animated.y) / 0.05f);

                weight = Mathf.Lerp(normal, 1f, terrainInfluence);

                if (!hasSurface && !foot.hasObstacle)
                {
                    weight = 0f;
                }
            }
        }

        leg.weight = Mathf.Lerp(leg.weight, weight, 1f - Mathf.Exp(-Mathf.Max(0.1f, _ikBlendSpeed) * FrameTime));

        if (_showWalkingTargets && moving)
        {
            Debug.DrawLine(animated, desired, Color.cyan);
            Debug.DrawLine(data._footTransform.position, desired, Color.magenta);
            Debug.DrawRay(desired, Vector3.up * 0.08f, Color.yellow);
        }
    }

    public static Vector3 WalkingTarget(Vector3 animation, float terrainCorrection)
    {
        return new Vector3(animation.x, animation.y + terrainCorrection, animation.z);
    }

    public static float SmoothTerrainCorrection(float current, float desired, float speed, float deltaTime)
    {
        return Mathf.MoveTowards(current, desired, Mathf.Max(0f, speed) * Mathf.Max(0f, deltaTime));
    }


    public bool TryGetStairLookTarget(out Vector3 point)
    {
        point = default;

        if(!_enableFootPositioning || !_enableWalkingStairsLift || !_footStepping.IsMoving)
        {
            return false;
        }
        if(!_left.hasObstacle && !_right.hasObstacle)
        {
            return false;
        }

        bool useleft = _left.hasObstacle && (!_right.hasObstacle ||
             (_left.obstacle.landing.point - transform.position).sqrMagnitude <= 
                (_right.obstacle.landing.point - transform.position).sqrMagnitude);

        point = useleft ? _left.obstacle.landing.point : _right.obstacle.landing.point;

        return true;
    }
    #region Hips
    private void UpdateHips(bool reset)
    {
        float goal = reset ? 0f : Mathf.Min(HipsOffset(_leftFootIK, _leftFootTarget), HipsOffset(_rightFootIK, _rightFootTarget));

        goal = Mathf.Clamp(goal, -Mathf.Max(0f, _maxHipsCorrection), 0f);

        _hipsCorrection = Mathf.Lerp(_hipsCorrection, goal, 1f - Mathf.Exp(-Mathf.Max(0.1f, _hipsBlendSpeed) * FrameTime));

       Vector3 lateralOffset = Vector3.zero;

        if (_footStepping != null && _hipsTarget.parent != null)
        {
            Vector3 characterRightInParent = _hipsTarget.parent.InverseTransformDirection(transform.right);

            float targetSway = _footStepping != null ? _footStepping.IdleStepSideWeight : 0f;

            float swayBlend = 1f - Mathf.Exp(-_idleHipSmoothSpeed * FrameTime);

            _smoothedIdleHipSway = Mathf.Lerp(_smoothedIdleHipSway, targetSway, swayBlend);

            lateralOffset = characterRightInParent * (_smoothedIdleHipSway * _idleHipShift);
        }

        _hipsTarget.localPosition = _initialHipsPosition + Vector3.up * (_hipsCorrection / Mathf.Max( 0.001f, Mathf.Abs(transform.lossyScale.y)))+ lateralOffset;
    }

    private float HipsOffset(TwoBoneIKConstraint leg, Transform target)
    {
        float reach = (Vector3.Distance(leg.data.root.position, leg.data.mid.position) + Vector3.Distance(leg.data.mid.position, leg.data.tip.position)) * Mathf.Clamp(_maxLegExtension, 0.8f, 1f);

        Vector3 hip = leg.data.root.position;

        Vector3 planar = target.position - hip; planar.y = 0f;

        if (planar.sqrMagnitude >= reach * reach)
        {
            return 0f;
        }
        float allowed = Mathf.Sqrt(Mathf.Max(0f, reach * reach - planar.sqrMagnitude));

        return Mathf.Min(target.position.y + allowed - hip.y + _hipsCorrection, 0f);
    }
    #endregion
}

