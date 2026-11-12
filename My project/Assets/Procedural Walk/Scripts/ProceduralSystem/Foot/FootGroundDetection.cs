using UnityEngine;

[DefaultExecutionOrder(-100)]
public class FootGroundDetection : MonoBehaviour
{
    public enum FootState
    {
        Standing,
        Stepping,
    }

    [System.Serializable]
    public class FootData
    {
        [System.NonSerialized] public RaycastHit _groundHit;

        public Transform _footTransform;
        public bool _isOnGround;
        public FootState _state;
        public float _groundDistance;
        public float _verticalVelocity;
        public Vector3 _previousLocalPosition;

        [System.NonSerialized] public bool _initialized;
    }

    [Header("Bones Configuration")]
    [SerializeField] private FootData _leftFoot;
    [SerializeField] private FootData _rightFoot;

    [Header("Ground Detection Configuration")]
    [SerializeField] private LayerMask _groundLayer;
    [SerializeField] private float _raycastDistance;
    [SerializeField] private float _raycastHeight;

    [Header("Foot State Configuration")]
    [SerializeField] private float _standingDistance;
    [SerializeField] private float _steppingDistance;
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



    [Header("Debug Configuration")]
    [SerializeField] private bool _debugMode;

    public FootData LeftFoot { get => _leftFoot; set => _leftFoot = value; }
    public FootData RightFoot { get => _rightFoot; set => _rightFoot = value; }

    private void LateUpdate()
    {
        DetectGround(LeftFoot);
        DetectGround(RightFoot);

        UpdateFootState(LeftFoot);
        UpdateFootState(RightFoot);

    }

    #region DetectGround
    private bool DetectGround(FootData footData)
    {

        Vector3 rayOrigin = footData._footTransform.position + Vector3.up * _raycastHeight;

        footData._isOnGround = Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, _raycastDistance, _groundLayer);

        footData._groundHit = hit;

        if(footData._isOnGround)
        {
            footData._groundDistance = footData._footTransform.position.y - hit.point.y;
        }
        else
        {
            footData._groundDistance = float.PositiveInfinity;
        }


        if (_debugMode)
        {
            Debug.DrawLine(rayOrigin, footData._isOnGround ? hit.point : rayOrigin + Vector3.down * _raycastDistance, footData._isOnGround ? Color.blue : Color.red);

            if (footData._isOnGround)
            {
                Debug.DrawRay(hit.point, hit.normal * 0.25f, Color.green);
            }
        }
        return footData._isOnGround;
    }

    public bool TryGetGroundAtPosition(Vector3 position,out RaycastHit hit)
    {
        Vector3 rayOrigin = position + Vector3.up * _footPlacementRaycastHeight;

        return Physics.Raycast(rayOrigin,Vector3.down, out hit, _footPlacementRaycastDistance,_groundLayer, QueryTriggerInteraction.Ignore);
    }
    #endregion

    #region Detect Stairs
    public bool TryFindStairLanding(Vector3 referencePosition, Vector3 direction, float detectionDistance, out RaycastHit landingHit, out float frontDistance)
    {
        landingHit = default;
        frontDistance = 0f;

        if (direction.sqrMagnitude < 0.0001f || detectionDistance <= 0f)
        {
            return false;
        }

        direction.Normalize();
        if (!TryGetGroundAtPosition(referencePosition, out RaycastHit supportHit))
        {
            return false;
        }

        Vector3 frontOrigin = supportHit.point + Vector3.up * Mathf.Max(0.01f, _miniumFloorRaise);

        if (!Physics.Raycast(frontOrigin, direction, out RaycastHit frontHit, detectionDistance, _groundLayer, QueryTriggerInteraction.Ignore))
        {
            return false;
        }

        if (Mathf.Abs(frontHit.normal.y) > 0.2f)
        {
            return false;
        }

        for (int i = 0; i < 4; i++)
        {
            float groundSpace = _landingHalfLength + 0.02f + i * 0.04f;

            Vector3 candidatePosition = frontHit.point + direction * groundSpace;

            candidatePosition.y = supportHit.point.y;

            if (!TryGetGroundAtPosition(candidatePosition,out RaycastHit candidateHit))
            {
                continue;
            }

            float rise = candidateHit.point.y - supportHit.point.y;

            if (candidateHit.normal.y < 0.98f ||rise < _miniumFloorRaise || rise > _maximumFloorRaise)
            {
                continue;
            }

            if (!HasLandingSupport(candidateHit, direction)) continue;

            landingHit = candidateHit;
            frontDistance = frontHit.distance;
            return true;
        }

        return false;
    
    }
    private bool HasLandingSupport(RaycastHit centerHit, Vector3 direction)
    {
        Vector3 right = Vector3.Cross(Vector3.up, direction).normalized;

        for (int side = -1; side <= 1; side += 2)
        {
            for (int length = -1; length <= 1; length += 2)
            {
                Vector3 corner =centerHit.point +right * (_landingHalfWidth * side) + direction * (_landingHalfLength * length);

                if (!TryGetGroundAtPosition(corner, out RaycastHit hit))
                    return false;

                if (hit.normal.y < 0.98f ||Mathf.Abs(hit.point.y - centerHit.point.y) >_landingHeightTolerance)
                {
                    return false;
                }
            }
        }

        return true;
    }
    #endregion

    #region FootState
    private void UpdateFootState(FootData footData)
    {
        Vector3 currentLocalPosition = transform.InverseTransformPoint(footData._footTransform.position);
        
        

        if (footData._initialized && Time.deltaTime > 0f)
        {
            
            footData._verticalVelocity = (currentLocalPosition.y - footData._previousLocalPosition.y) / Time.deltaTime;
        }
        else
        {
            footData._verticalVelocity = 0f;
            footData._initialized = true;
        }

        footData._previousLocalPosition = currentLocalPosition;

        float distanceThreshold = footData._state == FootState.Standing ? _steppingDistance : _standingDistance;


        bool isNearToGround = footData._isOnGround && footData._groundDistance <= distanceThreshold;

        bool checkMinMoveLimit = Mathf.Abs(footData._verticalVelocity) <= _verticalVelocityThreshold;


        if(isNearToGround && checkMinMoveLimit)
        {
            footData._state = FootState.Standing;
        }
        else
        {
            footData._state = FootState.Stepping;
        }
    }
    #endregion
}
