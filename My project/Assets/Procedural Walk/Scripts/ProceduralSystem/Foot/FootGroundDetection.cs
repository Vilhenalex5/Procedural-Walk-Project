using System;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Animations.Rigging;
using UnityEngine.Experimental.Animations;
using UnityEngine.Playables;

[DefaultExecutionOrder(-100)]
public class FootGroundDetection : MonoBehaviour
{
    public enum FootState { Standing, Stepping }

    [Serializable]
    public class FootData
    {
        [NonSerialized] public RaycastHit _groundHit;
        public Transform _footTransform;
        public bool _isOnGround;
        public FootState _state;
        public float _groundDistance;
        public float _verticalVelocity;
        public Vector3 _previousLocalPosition;
        [NonSerialized] public bool _initialized;
        [NonSerialized] public Vector3 AnimatedPosition;
        [NonSerialized] public Quaternion AnimatedRotation;
        [NonSerialized] public bool HasAnimationPose;
        [NonSerialized] public float NaturalLift;
        [NonSerialized] public Vector3 AnimatedPlanarVelocity;
        [NonSerialized] public Vector3 PreviousAnimatedWorld;
        [NonSerialized] public float AppliedVerticalCorrection;
    }

    public struct StairPrediction
    {
        public RaycastHit landing;
        public Vector3 frontPoint;
        public Vector3 direction;
        public float frontDistance;
    }

    [Header("Bones Configuration")]
    [SerializeField] private FootData _leftFoot;
    [SerializeField] private FootData _rightFoot;


    [Header("Ground Detection Configuration")]
    [SerializeField] private LayerMask _groundLayer;
    [SerializeField] private float _raycastDistance;
    [SerializeField] private float _raycastHeight;


    [Header("Foot State Configuration")]
    [SerializeField] private float _verticalVelocityThreshold;


    [Header("Foot Placement Raycast Configuration")]
    [SerializeField] private float _footPlacementRaycastDistance;
    [SerializeField] private float _footPlacementRaycastHeight;


    [Header("Raised Floor Detection")]
    [SerializeField] private float _miniumFloorRaise;
    [SerializeField] private float _maximumFloorRaise;
    [SerializeField] private float _landingHalfLength;
    [SerializeField] private float _landingHalfWidth;
    [SerializeField] private float _landingHeightTolerance;

    [Header("Support and path validation")]
    [SerializeField] private float _contactTolerance;
    [SerializeField] private float _pathSkin;

    [Header("Debug Configuration")]
    [SerializeField] private bool _debugMode;

    public FootData LeftFoot { get => _leftFoot; set => _leftFoot = value; }
    public FootData RightFoot { get => _rightFoot; set => _rightFoot = value; }
    public float MinimumStairLiftDistance => Mathf.Max(0.01f, _landingHalfLength) + Mathf.Max(0.005f, _pathSkin);
    public float MaximumFloorRaise => Mathf.Max(_miniumFloorRaise, _maximumFloorRaise);
    public float ContactTolerance => Mathf.Max(0.005f, _contactTolerance);
    public float LandingHalfWidth => Mathf.Max(0.01f, _landingHalfWidth);
    public bool AnimationPoseReady => _leftFoot != null && _rightFoot != null && _leftFoot.HasAnimationPose && _rightFoot.HasAnimationPose;
    public float MovementSpeed { get; private set; }
    public Vector3 MovementDirection { get; private set; }
    private Vector3 _previousRootPosition;

    private Animator _animator;
    private RigBuilder _rigBuilder;
    private ProceduralFootIK _footIK;
    private PlayableGraph _captureGraph;
    private AnimationScriptPlayable _capturePlayable;
    private AnimationPlayableOutput _captureOutput;
    private AnimationPlayableOutput _syncOutput;
    private ushort _originalSyncOrder;
    private NativeArray<PoseSample> _poseSamples;
    private NativeArray<WalkingAdaptation> _walkingAdaptations;
    private bool _captureAttached;
    private bool _captureWarning;

    private struct PoseSample
    {
        public Vector3 position;
        public Quaternion rotation;
        public int frame;
        public float appliedCorrection;
    }

    public struct WalkingAdaptation
    {
        public bool enabled;
        public float correction;
        public float referenceRootY;
        public Quaternion rotationDelta;
        public Vector3 transitionStart;
        public float horizontalBlend;
        public float maxCorrection;
    }

    public void SetWalkingAdaptation(bool isLeft, WalkingAdaptation adaptation)
    {
        if (_walkingAdaptations.IsCreated) _walkingAdaptations[isLeft ? 0 : 1] = adaptation;
    }

    private struct CapturePoseJob : IAnimationJob
    {
        public TransformStreamHandle left;
        public TransformStreamHandle right;
        public TransformStreamHandle leftTarget;
        public TransformStreamHandle rightTarget;
        public NativeArray<PoseSample> samples;
        public NativeArray<WalkingAdaptation> adaptations;
        public int frame;
        public float rootY;
        public void ProcessRootMotion(AnimationStream stream) { }
        public void ProcessAnimation(AnimationStream stream)
        {
            if (!left.IsValid(stream) || !right.IsValid(stream))
            {
                return;
            }   
            
            SampleAndAdapt(stream, left, leftTarget, 0);
            SampleAndAdapt(stream, right, rightTarget, 1);
        }

        private void SampleAndAdapt(AnimationStream stream, TransformStreamHandle bone, TransformStreamHandle target, int index)
        {
            Vector3 original = bone.GetPosition(stream);

            Quaternion rotation = bone.GetRotation(stream);

            WalkingAdaptation adaptation = adaptations[index];

            float correction = 0f;

            if (adaptation.enabled && target.IsValid(stream))
            {
                correction = adaptation.correction - (rootY - adaptation.referenceRootY);

                float bound = Mathf.Max(0.01f, adaptation.maxCorrection);

                correction = Mathf.Clamp(correction, -bound, bound);

                Vector3 desired = new Vector3(Mathf.Lerp(adaptation.transitionStart.x, original.x, adaptation.horizontalBlend),original.y + correction, Mathf.Lerp(adaptation.transitionStart.z, original.z, adaptation.horizontalBlend));

                target.SetPosition(stream, desired);

                target.SetRotation(stream, adaptation.rotationDelta * rotation);
            }

            samples[index] = new PoseSample { position = original, rotation = rotation, frame = frame, appliedCorrection = correction };
        }
    }

    private void Awake()
    {
        _animator = GetComponent<Animator>();
        _rigBuilder = GetComponent<RigBuilder>();
        _footIK = GetComponent<ProceduralFootIK>();
    }

    private void LateUpdate()
    {
        Vector3 movement = transform.position - _previousRootPosition;
        movement.y = 0f;

        _previousRootPosition = transform.position;

        MovementSpeed = movement.magnitude / Mathf.Max(0.0001f, Time.deltaTime);
        MovementDirection = movement.sqrMagnitude > 0.000001f ? movement.normalized : Vector3.zero;

        GetFoot(_leftFoot, 0);
        GetFoot(_rightFoot, 1);

        if (_leftFoot != null && _rightFoot != null)
        {
            float leftY = transform.InverseTransformPoint(_leftFoot.AnimatedPosition).y;
            float rightY = transform.InverseTransformPoint(_rightFoot.AnimatedPosition).y;

            float lowest = Mathf.Min(leftY, rightY);
            float scale = Mathf.Abs(transform.lossyScale.y);

            _leftFoot.NaturalLift = Mathf.Max(0f, leftY - lowest) * scale;
            _rightFoot.NaturalLift = Mathf.Max(0f, rightY - lowest) * scale;
        }

        if (!AnimationPoseReady && !_captureWarning && Time.frameCount > 5 && _animator != null && _animator.isActiveAndEnabled)
        {
            _captureWarning = true;
        }

        if (AnimationPoseReady)
        {
            _captureWarning = false;
        }
    }
    private void OnEnable()
    {
        _previousRootPosition = transform.position;

        RigBuilder.onAddRigBuilder += RigAdded;
        RigBuilder.onRemoveRigBuilder += RigRemoved;
    }

    private void Start() 
    {
        EnsurePoseCapture(); 
    }
    private void RigAdded(RigBuilder builder)
    {
        if (builder == _rigBuilder)
        {
            EnsurePoseCapture();
        }
    }
    private void RigRemoved(RigBuilder builder) 
    {
        if (builder == _rigBuilder)
        {
            ReleasePoseCapture();
        }
    }

    private void Update()
    {
        EnsurePoseCapture();

        if (!_captureAttached) return;

        CapturePoseJob job = _capturePlayable.GetJobData<CapturePoseJob>();

        job.frame = Time.frameCount;
        job.rootY = transform.position.y;

        _capturePlayable.SetJobData(job);
    }
    #region Body Capture
    private void EnsurePoseCapture()
    {
        if (_animator == null || _rigBuilder == null || !_rigBuilder.isActiveAndEnabled || 
            !_animator.isActiveAndEnabled || _leftFoot?._footTransform == null || _rightFoot?._footTransform == null || _footIK == null || _footIK.LeftFootTarget == null || _footIK.RightFootTarget == null)
        {
            ReleasePoseCapture();
            return;
        }

        PlayableGraph graph = _rigBuilder.graph;

        if (!graph.IsValid())
        { 
            ReleasePoseCapture();
            return;
        }

        if (_captureAttached && _captureGraph.Equals(graph) && _capturePlayable.IsValid()) return;

        ReleasePoseCapture();

        if (graph.GetOutputCount() == 0) return;

        PlayableOutput firstOutput = graph.GetOutput(0);

        if (firstOutput.GetPlayableOutputType() != typeof(AnimationPlayableOutput)) return;

        AnimationPlayableOutput syncOutput = (AnimationPlayableOutput)firstOutput;

        if (syncOutput.GetTarget() != _animator || syncOutput.GetSortingOrder() != 1000) return;

        _captureGraph = graph;

        _syncOutput = syncOutput;

        _originalSyncOrder = syncOutput.GetSortingOrder();

        _syncOutput.SetSortingOrder(998);

        _poseSamples = new NativeArray<PoseSample>(2, Allocator.Persistent);

        _walkingAdaptations = new NativeArray<WalkingAdaptation>(2, Allocator.Persistent);

        _poseSamples[0] = new PoseSample { frame = -1 };
        _poseSamples[1] = new PoseSample { frame = -1 };

        CapturePoseJob job = new CapturePoseJob
        {
            left = _animator.BindStreamTransform(_leftFoot._footTransform),
            right = _animator.BindStreamTransform(_rightFoot._footTransform),
            leftTarget = _animator.BindStreamTransform(_footIK.LeftFootTarget),
            rightTarget = _animator.BindStreamTransform(_footIK.RightFootTarget),
            samples = _poseSamples,
            adaptations = _walkingAdaptations,
            frame = Time.frameCount,
            rootY = transform.position.y
        };

        _capturePlayable = AnimationScriptPlayable.Create(graph, job);
        _capturePlayable.SetProcessInputs(false);
        _captureOutput = AnimationPlayableOutput.Create(graph, "Foot pose before IK", _animator);
        _captureOutput.SetAnimationStreamSource(AnimationStreamSource.PreviousInputs);
        _captureOutput.SetSortingOrder(999);
        _captureOutput.SetSourcePlayable(_capturePlayable);
        _captureAttached = true;
    }

    private void ReleasePoseCapture()
    {
        if (_captureAttached && _captureGraph.IsValid())
        {
            if (_captureOutput.IsOutputValid()) _captureGraph.DestroyOutput(_captureOutput);

            if (_capturePlayable.IsValid()) _captureGraph.DestroyPlayable(_capturePlayable);

            if (_syncOutput.IsOutputValid()) _syncOutput.SetSortingOrder(_originalSyncOrder);
        }

        if (_poseSamples.IsCreated)
        {
            _poseSamples.Dispose();
        }

        if (_walkingAdaptations.IsCreated)
        {
            _walkingAdaptations.Dispose();
        }

        _captureAttached = false;

        if (_leftFoot != null) 
        {
            _leftFoot.HasAnimationPose = false; 
            _leftFoot._initialized = false;
        }
        if (_rightFoot != null)
        {
            _rightFoot.HasAnimationPose = false;
            _rightFoot._initialized = false;
        }
    }

    private void OnDisable()
    {
        RigBuilder.onAddRigBuilder -= RigAdded;
        RigBuilder.onRemoveRigBuilder -= RigRemoved;

        ReleasePoseCapture();
    }
    #endregion

    private void GetFoot(FootData foot, int index)
    {
        if (foot?._footTransform == null) return;

        foot.HasAnimationPose = _captureAttached && _poseSamples.IsCreated && _poseSamples[index].frame == Time.frameCount;

        foot.AppliedVerticalCorrection = foot.HasAnimationPose ? _poseSamples[index].appliedCorrection : 0f;

        Vector3 animatedPosition = foot._footTransform.position;

        Quaternion animatedRotation = foot._footTransform.rotation;
        if (foot.HasAnimationPose)
        {
            PoseSample sample = _poseSamples[index];
            animatedPosition = sample.position;
            animatedRotation = sample.rotation;
        }

        foot.AnimatedPosition = animatedPosition;
        foot.AnimatedRotation = animatedRotation;

        foot.AnimatedPlanarVelocity = foot._initialized && foot.HasAnimationPose && Time.deltaTime > 0f? (animatedPosition - foot.PreviousAnimatedWorld) / Time.deltaTime : Vector3.zero;
        foot.AnimatedPlanarVelocity.y = 0f;

        foot.PreviousAnimatedWorld = animatedPosition;
        Vector3 local = transform.InverseTransformPoint(animatedPosition);
        foot._verticalVelocity = foot._initialized && foot.HasAnimationPose && Time.deltaTime > 0f? (local.y - foot._previousLocalPosition.y) / Time.deltaTime : 0f;
        foot._previousLocalPosition = local;
        foot._initialized = foot.HasAnimationPose;

        Vector3 actualPosition = foot._footTransform.position;
        foot._isOnGround = ProbeBelow(actualPosition, _raycastHeight, _raycastDistance, out foot._groundHit);
        foot._groundDistance = foot._isOnGround ? actualPosition.y - foot._groundHit.point.y : float.PositiveInfinity;
        float offset = _footIK != null ? _footIK.FootHeightOffset : 0.1f;
        bool supported = IsFootSupported(foot, offset);
        
        foot._state = supported && Mathf.Abs(foot._verticalVelocity) <= Mathf.Max(0.02f, _verticalVelocityThreshold) ? FootState.Standing : FootState.Stepping;
    }

    private bool ProbeBelow(Vector3 position, float height, float distance, out RaycastHit hit)
    {
        Vector3 origin = position + Vector3.up * Mathf.Max(0.01f, height);

        bool found = Physics.Raycast(origin, Vector3.down, out hit, Mathf.Max(0.02f, distance), _groundLayer, QueryTriggerInteraction.Ignore);

        if (_debugMode)
        {
            Debug.DrawLine(origin, found ? hit.point : origin + Vector3.down * distance, found ? Color.blue : Color.red);
        }
        return found;
    }

    public bool TryGetGroundAtPosition(Vector3 position, out RaycastHit hit)
    {
        return ProbeBelow(position, _footPlacementRaycastHeight, _footPlacementRaycastDistance, out hit);
    }

    public bool IsFootSupported(FootData foot, float heightOffset)
    {
        return foot != null && foot._isOnGround && foot._groundHit.normal.y >= 0.65f && Mathf.Abs(foot._groundDistance - heightOffset) <= ContactTolerance;
    }

    public Vector3 CorrectWalkingGround(Vector3 animatedPosition, float heightOffset)
    {
        if (!TryGetGroundAtPosition(animatedPosition, out RaycastHit hit) || hit.normal.y < 0.65f)
        {
            return animatedPosition;
        }

        float correction = hit.point.y + heightOffset - animatedPosition.y;

        if (correction > 0f && correction <= ContactTolerance)
        {
            animatedPosition.y += correction;
        }

        return animatedPosition;
    }

    public bool TryGetWalkingSurface(Vector3 animatedPosition, out RaycastHit hit)
    {
        return TryGetGroundAtPosition(animatedPosition, out hit) && hit.normal.y >= 0.65f;
    }

    public bool TryFindStairLanding(Vector3 referencePosition, Vector3 direction, float detectionDistance, out RaycastHit landingHit, out float frontDistance)
    {

        bool found = TryFindStairPrediction(referencePosition, direction, detectionDistance, out StairPrediction prediction);

        landingHit = prediction.landing;

        frontDistance = prediction.frontDistance;

        return found;
    }

    public bool TryFindStairPrediction(Vector3 referencePosition, Vector3 direction, float detectionDistance, out StairPrediction prediction)
    {
        prediction = default;

        direction.y = 0f;

        if (direction.sqrMagnitude < 0.0001f || detectionDistance <= 0f)
        {
            return false;
        }

        direction.Normalize();

        if (!TryGetGroundAtPosition(referencePosition, out RaycastHit support))
        {
            return false;
        }

        float offset = _footIK != null ? _footIK.FootHeightOffset : 0.1f;

        if (support.normal.y < 0.65f || support.point.y > referencePosition.y - offset + ContactTolerance)
        {
            return false;
        }

        Vector3 origin = support.point + Vector3.up * Mathf.Max(0.01f, _miniumFloorRaise);

        if (!Physics.Raycast(origin, direction, out RaycastHit front, detectionDistance, _groundLayer, QueryTriggerInteraction.Ignore) || Mathf.Abs(front.normal.y) > 0.2f)
        {
            return false;
        }

        for (int i = 0; i < 4; i++)
        {
            float inset = MinimumStairLiftDistance + 0.012f + i * 0.04f;

            Vector3 candidate = front.point + direction * inset;
            candidate.y = support.point.y;

            if (!TryGetGroundAtPosition(candidate, out RaycastHit hit))
            {
                continue;
            }

            float rise = hit.point.y - support.point.y;

            if (hit.normal.y < 0.98f || rise < _miniumFloorRaise || rise > MaximumFloorRaise || !HasLandingSupport(hit, direction))
            {
                continue;
            }
            prediction = new StairPrediction { landing = hit, frontPoint = front.point, direction = direction, frontDistance = front.distance };

            return true;
        }
        return false;
    }

    private bool HasLandingSupport(RaycastHit center, Vector3 direction)
    {
        Vector3 right = Vector3.Cross(Vector3.up, direction).normalized;

        for (int side = -1; side <= 1; side += 2)
        {

            for (int length = -1; length <= 1; length += 2)
            {
                Vector3 corner = center.point + right * (_landingHalfWidth * side) + direction * (_landingHalfLength * length);

                if (!TryGetGroundAtPosition(corner, out RaycastHit hit) || hit.normal.y < 0.98f || Mathf.Abs(hit.point.y - center.point.y) > Mathf.Max(0.005f, _landingHeightTolerance))
                {
                    return false;
                }
            }
        }

        return true;
    }

}
