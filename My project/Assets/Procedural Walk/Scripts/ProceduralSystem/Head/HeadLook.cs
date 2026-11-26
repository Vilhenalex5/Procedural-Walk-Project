using UnityEngine;

public class HeadLook : MonoBehaviour
{
    [SerializeField] private Transform _head;
    [SerializeField] private Transform _lookCamera;
    [SerializeField] private ProceduralFootIK _footIK;

    [SerializeField] private float _maxYaw;
    [SerializeField] private float _maxPitch;
    [SerializeField] private float _followSpeed;

    private Vector2 _lookAngles;
    private Quaternion _baseLocalRotation;

    private float _yaw;
    private float _pitch;
    private Quaternion _baseRotation;
    private bool _hasOffset;

    private void Update()
    {
        RestoreHeadRotation();
    }

    private void LateUpdate()
    {
        if (_head == null || _lookCamera == null)
            return;

        Vector3 cameraDirection = transform.InverseTransformDirection(_lookCamera.forward);
        float targetYaw = Mathf.Atan2(cameraDirection.x, cameraDirection.z) * Mathf.Rad2Deg;
        targetYaw = Mathf.Clamp(targetYaw, -_maxYaw, _maxYaw);

        float targetPitch = 0f;

        if (_footIK != null && _footIK.TryGetStairLookTarget(out Vector3 point))
        {
            Vector3 directionToStep = transform.InverseTransformDirection(point - _head.position);
            float horizontalDistance = new Vector2(directionToStep.x, directionToStep.z).magnitude;
            float pitchToStep = Mathf.Atan2(-directionToStep.y, horizontalDistance) * Mathf.Rad2Deg;

            targetPitch = Mathf.Clamp(pitchToStep, 0f, _maxPitch);
        }

        float maxTurn = _followSpeed * Time.deltaTime;
        _yaw = Mathf.MoveTowards(_yaw, targetYaw, maxTurn);
        _pitch = Mathf.MoveTowards(_pitch, targetPitch, maxTurn);

        // Guarda a pose animada antes de aplicar o desvio deste frame.
        _baseRotation = _head.localRotation;
        _head.Rotate(transform.right, _pitch, Space.World);
        _head.Rotate(transform.up, _yaw, Space.World);
        _hasOffset = true;
    }

    private void OnDisable()
    {
        RestoreHeadRotation();
        _yaw = 0f;
        _pitch = 0f;
    }

    private void RestoreHeadRotation()
    {
        if (_hasOffset && _head != null)
            _head.localRotation = _baseRotation;

        _hasOffset = false;
    }

    
}
