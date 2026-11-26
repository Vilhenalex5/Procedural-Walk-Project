using UnityEngine;

[DefaultExecutionOrder(-50)]
public class ProceduralFootStepping : MonoBehaviour
{
    [Header("Procedural Step State")]
    [SerializeField] private FootSteppingState _currentSteppingFoot = FootSteppingState.None;
    
    private enum FootSteppingState
    {
        None,
        LeftFootStepping,
        RightFootStepping

    }

    [Header("Ground Detection")]
    [SerializeField] private float _footGroundOffset;
    private FootGroundDetection _footGroundDetection;
    private RaycastHit _leftPredictedGround;
    private RaycastHit _rightPredictedGround;
    private float _leftStairFrontDistance;
    private float _rightStairFrontDistance;
    private bool _leftPredictionValid;
    private bool _rightPredictionValid;
    private Vector3 _leftFootLocalOffset;
    private Vector3 _rightFootLocalOffset;

    [Header("Foot References")]
    [SerializeField] private Transform _leftFoot;
    [SerializeField] private Transform _rightFoot;
    [SerializeField] private float _footSpacing;
    private ProceduralFootIK _footIk;


    [SerializeField] private Vector3 _leftTargetPosition;
    [SerializeField] private Vector3 _rightTargetPosition;

    [Header("Walking Detection")]
    [SerializeField] private float _movementThreshold;
    [SerializeField] private float _predictionTime;
    [SerializeField] private float _footPredictionDistance;


    [Header("Step Detection")]
    [SerializeField] private float _stepDistanceThreshold;

    [SerializeField] private bool _leftFootNeedsStepping;
    [SerializeField] private bool _rightFootNeedsStepping;

    [Header("Stairs foot Settings")]
    [SerializeField] private float _minimumPredictionDistance;
    [SerializeField] private float _predictionMargin;

    private StairFootPriority _stairFootPriority;
    private enum StairFootPriority
    {
        None,
        Left,
        Right
    }

    [Header("Step Movement")]
    [SerializeField] private float _stepHeight;
    [SerializeField] private float _stepDuration;
    [SerializeField] private float _minimumStepHeight = 0.02f;

    [SerializeField] private float _minimumStepDuration = 0.18f;

    [SerializeField] private float _fullStepDistance = 0.35f;

    private float _activeStepHeight;
    private float _activeStepDuration;

    [Header("Step Smoothness")]
    [SerializeField] private float _stepFollowSpeed;

    private Vector3 _smoothedStepTarget;
    private Vector3 _stepStartPosition;
    private Vector3 _stepTargetPosition;
    private Vector3 _currentStepPosition;
    private float _stepProgress;
    private Vector3 _previousPlayerPosition;

    [Header("Idle Rotation Steps")]
    [SerializeField, Range(0f, 90f)] private float _turnStepAngleThreshold;
    [SerializeField] private float _turnStopSpeedThreshold;
    [SerializeField] private float _turnStopConfirmTime;
    [SerializeField] private float _turnSupportStepDistance;

    private Quaternion _previousTurnRotation;
    private float _turnStopTimer;
    private bool _turnDirectionRight;
    private Quaternion _rotationAtLastFootReposition;
    private bool _turnRepositionSequenceActive;

    private CharacterController _characterController;
    public bool IsMoving { get; private set; }

    public bool RightFootHasStairPriority => _stairFootPriority == StairFootPriority.Right;
    public bool IsLeftFootStepping => _currentSteppingFoot == FootSteppingState.LeftFootStepping;
    public bool IsRightFootStepping => _currentSteppingFoot == FootSteppingState.RightFootStepping;
    public Vector3 CurrentStepPosition => _currentStepPosition;
    public float StepHeight => _stepHeight;


    [Header("Debug")]
    [SerializeField] private bool _showDebug = true;
    [SerializeField] private float _debugSquareSize = 0.2f;



    private void Start()
    {
        _characterController = GetComponent<CharacterController>();
        _footGroundDetection = GetComponent<FootGroundDetection>();

        _leftFootLocalOffset = transform.InverseTransformPoint(_leftFoot.position);
        _rightFootLocalOffset = transform.InverseTransformPoint(_rightFoot.position);

        _footIk = GetComponent<ProceduralFootIK>();


        _leftFootLocalOffset.x -= _footSpacing;
        _rightFootLocalOffset.x += _footSpacing;

        _previousPlayerPosition = transform.position;

        _rotationAtLastFootReposition = transform.rotation;
        _previousTurnRotation = transform.rotation;

    }
    private void LateUpdate()
    {
        _leftPredictionValid = false;
        _rightPredictionValid = false;

        float deltaTime = Mathf.Max(Time.deltaTime, 0.0001f);

        Vector3 previousForward = _previousTurnRotation * Vector3.forward;
        Vector3 currentForward = transform.forward;

        previousForward.y = 0f;
        currentForward.y = 0f;

        float frameTurnAngle =
        Vector3.SignedAngle(previousForward, currentForward, Vector3.up);

        float turnSpeed = Mathf.Abs(frameTurnAngle) / deltaTime;
        _previousTurnRotation = transform.rotation;

        if (_currentSteppingFoot == FootSteppingState.None && turnSpeed > _turnStopSpeedThreshold)
        {
            _turnDirectionRight = frameTurnAngle > 0f;
        }

        if (turnSpeed <= _turnStopSpeedThreshold)
        {
            _turnStopTimer += deltaTime;
        }
        else
        {
            _turnStopTimer = 0f;
        }

        Vector3 movement = transform.position - _previousPlayerPosition;
        movement.y = 0f;

        _previousPlayerPosition = transform.position;

        float movementSpeed = movement.magnitude / Mathf.Max(Time.deltaTime, 0.0001f);

        IsMoving = movementSpeed > _movementThreshold;

        if (IsMoving)
        {

            _currentSteppingFoot = FootSteppingState.None;
            _stepProgress = 0f;
            _turnRepositionSequenceActive = false;
            _turnStopTimer = 0f;
            _previousTurnRotation = transform.rotation;
            _rotationAtLastFootReposition = transform.rotation;

            _leftFootNeedsStepping = false;
            _rightFootNeedsStepping = false;
            
            _footIk.ReleaseFootForWalking();

            Vector3 direction = movement.normalized;

            float bodyRadius = 0f;

            float horizontalScale = Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.z));

            bodyRadius = _characterController.radius * horizontalScale;

            float maximumDistance = Mathf.Max(_minimumPredictionDistance, _footPredictionDistance);

            float predictionDistance = Mathf.Clamp(bodyRadius + _predictionMargin + movementSpeed * _predictionTime, _minimumPredictionDistance, maximumDistance);

            UpdateWalKingPrediction(_leftFootLocalOffset, direction, predictionDistance, true, Color.green);
            UpdateWalKingPrediction(_rightFootLocalOffset, direction, predictionDistance, false, Color.cyan);

            UpdateWalkingStairPriority();
            return;
        }

        _stairFootPriority = StairFootPriority.None;

        if (_footIk.IsWalkingStairStepActive) return;

        _leftFootNeedsStepping = CheckFoot(_leftFootLocalOffset, _footIk.LeftLockedPosition, _footIk.IsLeftFootLocked, Color.green, true);

        _rightFootNeedsStepping = CheckFoot(_rightFootLocalOffset, _footIk.RightLockedPosition, _footIk.IsRightFootLocked, Color.cyan, false);

        bool needsStep = _leftFootNeedsStepping || _rightFootNeedsStepping;

        if (_currentSteppingFoot != FootSteppingState.None)
        {
            UpdateStep();
        }
        else
        {
            float turnAngle = Quaternion.Angle(_rotationAtLastFootReposition, transform.rotation);

            bool hasTurned = turnAngle > 0.5f;

            if (!hasTurned)
            {
                if (needsStep)
                {
                    TryStartStep();
                }
                else
                {
                    _rotationAtLastFootReposition = transform.rotation;
                }
            }
            else
            {
                if (!_turnRepositionSequenceActive && turnAngle >= _turnStepAngleThreshold && needsStep)
                {
                    _turnRepositionSequenceActive = true;
                }

                if (_turnRepositionSequenceActive)
                {
                    if (needsStep)
                    {
                        TryStartStep();
                    }
                    else
                    {
                        _rotationAtLastFootReposition = transform.rotation;
                        _turnRepositionSequenceActive = false;
                    }
                }
            }
        }


        if (_showDebug && _currentSteppingFoot != FootSteppingState.None)
        {
            Debug.DrawRay(_currentStepPosition, Vector3.up * 0.2f, Color.yellow);
        }
    }
    
    public float IdleStepSideWeight
    {
        get 
        {
            if(_currentSteppingFoot == FootSteppingState.None)
            {
                return 0f;
            }

            float progress = Mathf.Clamp01(_stepProgress);

            float shiftIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress / 0.2f));

            float shiftOut = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((progress - 0.8f) / 0.2f));

            float side = _currentSteppingFoot == FootSteppingState.LeftFootStepping ? 1f : -1f;

            return side * shiftIn * shiftOut;
        }
    }

    public bool IsIdleSupportFoot(bool isLeft)
    {
        if (IsMoving) return false;

        
        if (_currentSteppingFoot != FootSteppingState.None)
        {
            return isLeft ? _currentSteppingFoot == FootSteppingState.RightFootStepping: _currentSteppingFoot == FootSteppingState.LeftFootStepping;
        }

        if (!_turnRepositionSequenceActive ||_turnStopTimer >= _turnStopConfirmTime)
        {
            return false;
        }

        
        return isLeft ? !_turnDirectionRight : _turnDirectionRight;
    }

    #region Foot Checking position
    public bool CheckFoot(Vector3 localOffset, Vector3 lockedPosition, bool isLocked, Color debugColor, bool isLeftFoot)
    {

        if (isLeftFoot) _leftPredictionValid = false;
        else _rightPredictionValid = false;

        Vector3 desiredPosition = transform.TransformPoint(localOffset);


        if (!_footGroundDetection.TryGetGroundAtPosition(desiredPosition, out RaycastHit hit))
        {
            if (_showDebug)
            {
                DrawDebugSquare(desiredPosition, Vector3.up, Color.magenta, _debugSquareSize);
            }

            return false;
        }

        bool walkableSurface = Vector3.Dot(hit.normal, Vector3.up) >= 0.5f;

        Vector3 groundPosition = hit.point + Vector3.up * _footGroundOffset;

        if (isLeftFoot)
        {
            _leftPredictedGround = hit;
            _leftPredictionValid = walkableSurface;
            _leftTargetPosition = groundPosition;
        }
        else
        {
            _rightPredictedGround = hit;
            _rightPredictionValid = walkableSurface;
            _rightTargetPosition = groundPosition;
        }

        bool needsStep = false;

        Color squareColor = debugColor;

        if (isLocked)
        {

            Vector3 difference = groundPosition - lockedPosition;
            difference.y = 0f;

            float distance = difference.magnitude;

            needsStep = distance > _stepDistanceThreshold;

            if (needsStep)
            {
                squareColor = Color.red;
            }
        }

        if (_showDebug)
        {
            DrawDebugSquare(groundPosition, hit.normal, squareColor, _debugSquareSize);
        }
        return needsStep;
    }


    private void UpdateWalKingPrediction(Vector3 localOffset, Vector3 direction, float distance, bool isLeftFoot, Color debugColor)
    {
        Vector3 referencePosition = isLeftFoot ? _leftFoot.position : _rightFoot.position;

        bool found = _footGroundDetection.TryFindStairLanding(referencePosition, direction, distance, out RaycastHit hit, out float frontDistance);

        if (isLeftFoot)
        {
            _leftPredictionValid = found;
            _leftPredictedGround = hit;
            _leftStairFrontDistance = frontDistance;
        }
        else
        {
            _rightPredictionValid = found;
            _rightPredictedGround = hit;
            _rightStairFrontDistance = frontDistance;
        }
        if (_showDebug && found)
        {
            DrawDebugSquare(hit.point + Vector3.up * _footGroundOffset, hit.normal, debugColor, _debugSquareSize);
        }

    }
    #endregion
    #region Step Handling
    private void TryStartStep()
    {
        if (_currentSteppingFoot != FootSteppingState.None)
            return;

        Vector3 leftOffset = _leftTargetPosition - _footIk.LeftLockedPosition;

        Vector3 rightOffset = _rightTargetPosition - _footIk.RightLockedPosition;

        leftOffset.y = 0f;
        rightOffset.y = 0f;

        float leftDistance = leftOffset.magnitude;
        float rightDistance = rightOffset.magnitude;

        bool turning = _turnRepositionSequenceActive && _turnStopTimer < _turnStopConfirmTime;

        if (turning)
        {
            bool supportIsLeft = !_turnDirectionRight;

            bool supportNeedsStep = supportIsLeft ? _leftFootNeedsStepping : _rightFootNeedsStepping;

            bool freeNeedsStep = supportIsLeft ? _rightFootNeedsStepping : _leftFootNeedsStepping;

            bool supportLocked = supportIsLeft ? _footIk.IsLeftFootLocked : _footIk.IsRightFootLocked;

            bool freeLocked = supportIsLeft ? _footIk.IsRightFootLocked : _footIk.IsLeftFootLocked;

            float supportDistance = supportIsLeft ? leftDistance : rightDistance;

            float supportLimit = Mathf.Max(_stepDistanceThreshold + 0.01f,_turnSupportStepDistance);

            if (supportNeedsStep && supportDistance >= supportLimit && freeLocked)
            {
                StartStep(supportIsLeft ? FootSteppingState.LeftFootStepping : FootSteppingState.RightFootStepping);
            }
            
            else if (freeNeedsStep && supportLocked)
            {
                StartStep(supportIsLeft ? FootSteppingState.RightFootStepping : FootSteppingState.LeftFootStepping);
            }

            return;
        }

        
        if (_leftFootNeedsStepping && _rightFootNeedsStepping)
        {
            StartStep(leftDistance > rightDistance ? FootSteppingState.LeftFootStepping : FootSteppingState.RightFootStepping);
        }
        else if (_leftFootNeedsStepping)
        {
            StartStep(FootSteppingState.LeftFootStepping);
        }
        else if (_rightFootNeedsStepping)
        {
            StartStep(FootSteppingState.RightFootStepping);
        }
    }

    private void StartStep(FootSteppingState steppingState)
    {
        _currentSteppingFoot = steppingState;
        _stepProgress = 0f;

        bool isLeftFoot = steppingState == FootSteppingState.LeftFootStepping;

        if (isLeftFoot)
        {
            _stepStartPosition = _footIk.LeftLockedPosition;
            _stepTargetPosition = _leftTargetPosition;
        }
        else
        {
            _stepStartPosition = _footIk.RightLockedPosition;
            _stepTargetPosition = _rightTargetPosition;
        }

        Vector3 displacement = _stepTargetPosition - _stepStartPosition;
        displacement.y = 0f;

        float shortDistance = Mathf.Max(0f, _stepDistanceThreshold);
        float fullDistance = Mathf.Max(shortDistance + 0.01f,_fullStepDistance);

        
        float size = Mathf.InverseLerp(shortDistance,fullDistance,displacement.magnitude);

        float minimumHeight = Mathf.Max(0f, _minimumStepHeight);
        float maximumHeight = Mathf.Max(minimumHeight, _stepHeight);

        float minimumDuration = Mathf.Max(0.01f, _minimumStepDuration);
        float maximumDuration = Mathf.Max(minimumDuration, _stepDuration);

        _activeStepHeight = Mathf.Lerp(minimumHeight,maximumHeight,size);

        _activeStepDuration = Mathf.Lerp(minimumDuration,maximumDuration,size);

        _smoothedStepTarget = _stepTargetPosition;

        _currentStepPosition = _stepStartPosition;

        _footIk.BeginProceduralStep(isLeftFoot);

        if (_showDebug)
        {
            Debug.Log($"Procedural step started: {steppingState}");
        }
    }
    private void UpdateStep()
    {
        if (_currentSteppingFoot == FootSteppingState.None) return;

        Vector3 desiredTarget = _currentSteppingFoot == FootSteppingState.LeftFootStepping ? _leftTargetPosition : _rightTargetPosition;

        float targetBlend = 1f - Mathf.Exp(-_stepFollowSpeed * Time.deltaTime);

        _smoothedStepTarget = Vector3.Lerp(_smoothedStepTarget, desiredTarget, targetBlend);


        _stepProgress += Time.deltaTime / Mathf.Max(_activeStepDuration, 0.01f);

        float clampedProgress = Mathf.Clamp01(_stepProgress);

        float smoothProgress = Mathf.SmoothStep(0f, 1f, clampedProgress);

        Vector3 stepPosition = Vector3.Lerp(_stepStartPosition, _smoothedStepTarget, smoothProgress);

        float heightOffset = Mathf.Sin(clampedProgress * Mathf.PI) * _activeStepHeight;

        _currentStepPosition = stepPosition + Vector3.up * heightOffset;

        if (_showDebug)
        {
            Debug.DrawLine(stepPosition, _currentStepPosition, Color.yellow);
        }

        if (clampedProgress >= 1f)
        {
            bool isLeftFoot = _currentSteppingFoot == FootSteppingState.LeftFootStepping;
            _footIk.EndProceduralStep(isLeftFoot, _currentStepPosition);
            _currentSteppingFoot = FootSteppingState.None;
        }


    }
    public bool TryGetPredictedGround(bool isLeftFoot, out RaycastHit hit)
    {
        hit = isLeftFoot ? _leftPredictedGround : _rightPredictedGround;

        bool valid = isLeftFoot ? _leftPredictionValid : _rightPredictionValid;

        return IsMoving && valid;
    }



    public bool TryGetStairPrediction(bool isLeftFoot, out RaycastHit hit, out float frontDistance)
    {
        frontDistance = isLeftFoot ? _leftStairFrontDistance : _rightStairFrontDistance;

        return TryGetPredictedGround(isLeftFoot, out hit);

    }
    public bool isStairAproachReady(RaycastHit landing, float maximumDistance)
    {
        if (!IsMoving)
        {
            return false;
        }
        return (_leftPredictionValid && IsSameStairInAproach(_leftPredictedGround, _leftFoot.position, landing, maximumDistance)) || (_rightPredictionValid && IsSameStairInAproach(_rightPredictedGround, _rightFoot.position, landing, maximumDistance));
    }

    private static bool IsSameStairInAproach(RaycastHit detected, Vector3 footPosition, RaycastHit landing, float maximumDistance)
    {
        if (detected.collider != landing.collider || Mathf.Abs(detected.point.y - landing.point.y) > 0.035f)
        {
            return false;
        }
        Vector3 difference = detected.point - footPosition;
        difference.y = 0f;

        return difference.sqrMagnitude <= maximumDistance * maximumDistance;
    }
    public static bool TryChooseWalkingStairFoot(bool leftReady, bool rightReady, bool preferRight, out bool isLeftFoot)
    {
        isLeftFoot = false;

        if (!leftReady && !rightReady) return false;

        isLeftFoot = leftReady && (!rightReady || !preferRight); return true;
    }


    private void UpdateWalkingStairPriority()
    {
        bool leftAvailable = _leftPredictionValid && !_footIk.IsLeftWalkingStairStepActive;

        bool rightAvailable = _rightPredictionValid && !_footIk.IsRightWalkingStairStepActive;


        if (_stairFootPriority == StairFootPriority.Left && leftAvailable) return;

        if (_stairFootPriority == StairFootPriority.Right && rightAvailable) return;

        if (leftAvailable && rightAvailable)
        {
            _stairFootPriority = _leftStairFrontDistance <= _rightStairFrontDistance ? StairFootPriority.Left : StairFootPriority.Right;
        }
        else if (leftAvailable)
        {
            _stairFootPriority = StairFootPriority.Left;
        }
        else if (rightAvailable)
        {
            _stairFootPriority = StairFootPriority.Right;
        }
        else
        {
            _stairFootPriority = StairFootPriority.None;
        }
    }
    #endregion
    #region Debugging
    private void DrawDebugSquare(Vector3 position, Vector3 groundNormal, Color color, float size)
    {
        float halfSize = size * 0.5f;

        Quaternion rotation = Quaternion.FromToRotation(
            Vector3.up,
            groundNormal
        );

        Vector3 p1 = position + rotation * new Vector3(-halfSize, 0f, -halfSize);
        Vector3 p2 = position + rotation * new Vector3(-halfSize, 0f, halfSize);
        Vector3 p3 = position + rotation * new Vector3(halfSize, 0f, halfSize);
        Vector3 p4 = position + rotation * new Vector3(halfSize, 0f, -halfSize);

        Debug.DrawLine(p1, p2, color);
        Debug.DrawLine(p2, p3, color);
        Debug.DrawLine(p3, p4, color);
        Debug.DrawLine(p4, p1, color);
    }

    #endregion

}
