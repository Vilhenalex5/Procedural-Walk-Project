using UnityEngine;

[DefaultExecutionOrder(-50)]
public class ProceduralFootStepping : MonoBehaviour
{
    [Header("Ground Detection")]
    private FootGroundDetection _footGroundDetection;
    private RaycastHit _leftPredictedGround;
    private RaycastHit _rightPredictedGround;

    private bool _leftPredictionValid;
    private bool _rightPredictionValid;
    [SerializeField] private float _footGroundOffset;
    private Vector3 _leftFootLocalOffset;
    private Vector3 _rightFootLocalOffset;


    [Header("Procedural Step State")]
    [SerializeField] private FootSteppingState _currentSteppingFoot = FootSteppingState.None;
    private enum FootSteppingState
    {
        None,
        LeftFootStepping,
        RightFootStepping

    }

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

    private Vector3 _previousPlayerPosition;
    public bool IsMoving { get; private set; }


    [Header("Step Movement")]
    [SerializeField] private float _stepHeight;
    [SerializeField] private float _stepDuration;

    [Header("Step Smoothness")]
    [SerializeField] private float _stepFollowSpeed;

    private Vector3 _smoothedStepTarget;

    private Vector3 _stepStartPosition;
    private Vector3 _stepTargetPosition;
    private Vector3 _currentStepPosition;
    private float _stepProgress;

    public bool IsLeftFootStepping => _currentSteppingFoot == FootSteppingState.LeftFootStepping;
    public bool IsRightFootStepping => _currentSteppingFoot == FootSteppingState.RightFootStepping;
    public Vector3 CurrentStepPosition => _currentStepPosition;


    [Header("Debug")]
    [SerializeField] private bool _showDebug = true;
    [SerializeField] private float _debugSquareSize = 0.2f;



    private void Start()
    {
        _footGroundDetection = GetComponent<FootGroundDetection>();
        _leftFootLocalOffset = transform.InverseTransformPoint(_leftFoot.position);
        _rightFootLocalOffset = transform.InverseTransformPoint(_rightFoot.position);
        _footIk = GetComponent<ProceduralFootIK>();


        _leftFootLocalOffset.x -= _footSpacing;
        _rightFootLocalOffset.x += _footSpacing;

        _previousPlayerPosition = transform.position;


    }
    private void LateUpdate()
    {
        _leftPredictionValid = false;
        _rightPredictionValid = false;

        Vector3 movement = transform.position - _previousPlayerPosition;
        movement.y = 0f;

        _previousPlayerPosition = transform.position;

        float movementSpeed = movement.magnitude / Mathf.Max(Time.deltaTime, 0.0001f);

        IsMoving = movementSpeed > _movementThreshold;

        if (IsMoving)
        {
            _currentSteppingFoot = FootSteppingState.None;
            _stepProgress = 0f;

            _leftFootNeedsStepping = false;
            _rightFootNeedsStepping = false;

            _footIk.ReleaseFootForWalking();
            

            Vector3 velocity = movement / Mathf.Max(Time.deltaTime, 0.0001f);

            Vector3 predictedPosition = Vector3.ClampMagnitude(velocity * _predictionTime, _footPredictionDistance);

            Vector3 localPrediction = transform.InverseTransformVector(predictedPosition);

            CheckFoot(_leftFootLocalOffset + localPrediction, _footIk.LeftLockedPosition, _footIk.IsLeftFootLocked, Color.green, true);
            CheckFoot(_rightFootLocalOffset + localPrediction, _footIk.RightLockedPosition, _footIk.IsRightFootLocked, Color.cyan, false);
            
            return;
        }

        _leftFootNeedsStepping = CheckFoot(_leftFootLocalOffset, _footIk.LeftLockedPosition, _footIk.IsLeftFootLocked, Color.green, true);

        _rightFootNeedsStepping = CheckFoot(_rightFootLocalOffset, _footIk.RightLockedPosition, _footIk.IsRightFootLocked, Color.cyan, false);

        if (_currentSteppingFoot == FootSteppingState.None)
        {
            TryStartStep();
        }
        else
        {
            UpdateStep();
        }


        if (_showDebug && _currentSteppingFoot != FootSteppingState.None)
        {
            Debug.DrawRay(_currentStepPosition, Vector3.up * 0.2f, Color.yellow);
        }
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
    #endregion
    #region Step Handling
    private void TryStartStep()
    {

        if (_currentSteppingFoot != FootSteppingState.None)
            return;

        if (_leftFootNeedsStepping && _rightFootNeedsStepping)
        {

            float leftDistance = Vector3.Distance(_footIk.LeftLockedPosition, _leftTargetPosition);
            float rightDistance = Vector3.Distance(_footIk.RightLockedPosition, _rightTargetPosition);

            if (leftDistance > rightDistance)
                StartStep(FootSteppingState.LeftFootStepping);
            else
            {
                StartStep(FootSteppingState.RightFootStepping);
            }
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


        _stepProgress += Time.deltaTime / Mathf.Max(_stepDuration, 0.01f);

        float clampedProgress = Mathf.Clamp01(_stepProgress);

        float smoothProgress = Mathf.SmoothStep(0f, 1f, clampedProgress);

        Vector3 stepPosition = Vector3.Lerp(_stepStartPosition, _smoothedStepTarget, smoothProgress);

        float heightOffset = Mathf.Sin(clampedProgress * Mathf.PI) * _stepHeight;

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

    public bool TryGetPredictedGround(bool isLeftFoot, out RaycastHit hit)
    {
        hit = isLeftFoot ? _leftPredictedGround: _rightPredictedGround;

        bool valid = isLeftFoot? _leftPredictionValid : _rightPredictionValid;

        return IsMoving && valid;
    }
}
