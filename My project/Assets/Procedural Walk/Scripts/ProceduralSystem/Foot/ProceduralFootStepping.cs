using UnityEngine;

public class ProceduralFootStepping : MonoBehaviour
{
    [Header("Foot References")]
    [SerializeField] private Transform _leftFoot;
    [SerializeField] private Transform _rightFoot;
    [SerializeField] private float _footSpacing;
    private ProceduralFootIK _footIk;


    [Header("Ground Detection")]
    [SerializeField] private LayerMask _groundLayer;
    [SerializeField] private float _raycastHeight;
    [SerializeField] private float _raycastDistance;
    [SerializeField] private float _footGroundOffset;


    private Vector3 _leftFootLocalOffset;
    private Vector3 _rightFootLocalOffset;

    [SerializeField] private Vector3 _leftTargetPosition;
    [SerializeField] private Vector3 _rightTargetPosition;

    [Header("Step Detection")]
    [SerializeField] private float _stepDistanceThreshold;

    [SerializeField] private bool _leftFootNeedsStepping;
    [SerializeField] private bool _rightFootNeedsStepping;

    [Header("Procedural Step State")]

    [SerializeField] private FootSteppingState _currentSteppingFoot = FootSteppingState.None;
    private enum FootSteppingState
    {
        None,
        LeftFootStepping,
        RightFootStepping

    }

    [Header("Debug")]
    [SerializeField] private bool _showDebug = true;
    [SerializeField] private float _debugSquareSize = 0.2f;
    private void Start()
    {
        _leftFootLocalOffset = transform.InverseTransformPoint(_leftFoot.position);
        _rightFootLocalOffset = transform.InverseTransformPoint(_rightFoot.position);
        _footIk = GetComponent<ProceduralFootIK>();


        _leftFootLocalOffset.x -= _footSpacing;
        _rightFootLocalOffset.x += _footSpacing;
    }
    private void LateUpdate()
    {
        _leftFootNeedsStepping = CheckFoot(_leftFootLocalOffset, _footIk.LeftLockedPosition, _footIk.IsLeftFootLocked,Color.green);

        _rightFootNeedsStepping = CheckFoot(_rightFootLocalOffset,_footIk.RightLockedPosition,_footIk.IsRightFootLocked,Color.cyan);

        TryStartStep();
    }


    public bool CheckFoot(Vector3 localOffset, Vector3 lockedPosition, bool isLocked, Color debugColor)
    {
        
        Vector3 desiredPosition = transform.TransformPoint(localOffset);

        
        if (!GetGroundPosition(desiredPosition, out RaycastHit hit))
        {
            if (_showDebug)
            {
                DrawDebugSquare( desiredPosition,Vector3.up,Color.magenta,_debugSquareSize);
            }

            return false;
        }

        
        Vector3 groundPosition = hit.point + Vector3.up * _footGroundOffset;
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
            DrawDebugSquare(groundPosition,hit.normal,squareColor, _debugSquareSize);
        }
        return needsStep;
    }

    private void TryStartStep()
    {
        // Prevent starting another step while one is active.
        if (_currentSteppingFoot != FootSteppingState.None)
            return;

        if (_leftFootNeedsStepping && _rightFootNeedsStepping)
        {
            // Prioritize the left foot for now.
            StartStep(FootSteppingState.LeftFootStepping);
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

        Debug.Log($"Procedural step started: {steppingState}");
    }

    #region Debugging
    private void DrawDebugSquare(Vector3 position,Vector3 groundNormal,Color color,float size)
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
    private bool GetGroundPosition(Vector3 desiredPosition,out RaycastHit hit)
    {
        Vector3 rayOrigin = desiredPosition + Vector3.up * _raycastHeight;

        return Physics.Raycast(rayOrigin, Vector3.down,out hit,_raycastDistance, _groundLayer, QueryTriggerInteraction.Ignore);
    }
    #endregion
}
