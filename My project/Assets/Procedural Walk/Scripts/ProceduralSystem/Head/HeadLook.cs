using UnityEngine;

[DefaultExecutionOrder(150)]
public class HeadLook : MonoBehaviour
{
    [SerializeField] private Transform _head;
    [SerializeField] private Transform _lookCamera;
    [SerializeField] private ProceduralFootIK _footIK;

    [SerializeField] private float _maxYaw = 45f;
    [SerializeField] private float _maxPitch = 15f;
    [SerializeField] private float _followSpeed = 180f;
    [SerializeField] private float _lookSmoothTime = 0.18f;

    [SerializeField, Range(0f, 1f)] private float _lookWeight = 1f;

    private Quaternion _neutralRotationRelativeToBody;
    private Quaternion _animatedLocalRotation;

    private float _yaw;
    private float _pitch;
    private bool _hasOverride;
    private bool _initialized;
    private float _yawVelocity;
    private float _pitchVelocity;

    private void Awake()
    {
        if (_head == null)
            return;

        _neutralRotationRelativeToBody = Quaternion.Inverse(transform.rotation) * _head.rotation;

        _initialized = true;
    }

    private void Update()
    {
        RestoreAnimatedRotation();
    }

    private void LateUpdate()
    {
        if (!_initialized || _head == null || _lookCamera == null)
            return;

        Vector3 cameraDirection = transform.InverseTransformDirection(_lookCamera.forward);

        float targetYaw =Mathf.Atan2(cameraDirection.x, cameraDirection.z)* Mathf.Rad2Deg;

        targetYaw = Mathf.Clamp(targetYaw, -_maxYaw, _maxYaw);

        float targetPitch = 0f;

        if (_footIK != null &&  _footIK.TryGetStairLookTarget(out Vector3 point))
        {
            Vector3 directionToStep = transform.InverseTransformDirection(point - _head.position);

            float horizontalDistance = new Vector2(directionToStep.x, directionToStep.z).magnitude;

            float pitchToStep = Mathf.Atan2(-directionToStep.y, horizontalDistance)* Mathf.Rad2Deg;

            targetPitch = Mathf.Clamp(pitchToStep, 0f, _maxPitch);
        }

        float smoothTime = Mathf.Max(0.01f, _lookSmoothTime);
        float maxSpeed = Mathf.Max(0.01f, _followSpeed);

        _yaw = Mathf.SmoothDampAngle(_yaw,targetYaw,ref _yawVelocity,smoothTime,maxSpeed,Time.deltaTime);

        _pitch = Mathf.SmoothDampAngle(_pitch,targetPitch,ref _pitchVelocity,smoothTime,maxSpeed,Time.deltaTime);


        _animatedLocalRotation = _head.localRotation;

        Quaternion desiredWorldRotation =transform.rotation * Quaternion.Euler(_pitch, _yaw, 0f)* _neutralRotationRelativeToBody;

        
        _head.rotation = Quaternion.Slerp(_head.rotation,desiredWorldRotation,_lookWeight);

        _hasOverride = true;
    }

    private void OnDisable()
    {
        RestoreAnimatedRotation();
        _yaw = 0f;
        _pitch = 0f;
        _yawVelocity = 0f;
        _pitchVelocity = 0f;
    }

    private void RestoreAnimatedRotation()
    {
        if (_hasOverride && _head != null) _head.localRotation = _animatedLocalRotation;

        _hasOverride = false;
    }
}