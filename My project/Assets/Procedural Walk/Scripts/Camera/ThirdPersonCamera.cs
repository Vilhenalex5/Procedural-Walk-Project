using UnityEngine;
using UnityEngine.InputSystem;

public class ThirdPersonCamera : MonoBehaviour
{
    [Header("Input")]
    [SerializeField] private InputActionReference _lookAction;

    [Header("Target")]
    [SerializeField] private Transform _target;

    [Header("Camera Settings")]
    [SerializeField] private float _distance = 4f;
    [SerializeField] private float _height = 1.5f;
    [SerializeField] private float _sensitivity = 0.1f;
    [SerializeField] private float _stickSensitivity = 140f;
    [SerializeField] private float _minPitch = -30f;
    [SerializeField] private float _maxPitch = 65f;

    private float _yaw;
    private float _pitch;

    private void OnEnable()
    {
         _lookAction.action.Enable();
    }

    private void OnDisable()
    {
         _lookAction.action.Disable();
    }

    private void Start()
    {
        Vector3 angles = transform.eulerAngles;
        _yaw = angles.y;
        _pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, angles.x), _minPitch, _maxPitch);

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void LateUpdate()
    {
        if (_target == null)
            return;

        Vector2 lookInput = _lookAction.action.ReadValue<Vector2>();

        bool isPointer = _lookAction.action.activeControl?.device is Pointer;
        float sensitivity = isPointer
            ? _sensitivity
            : _stickSensitivity * Time.deltaTime;

        _yaw = Mathf.Repeat(_yaw + lookInput.x * sensitivity, 360f);
        _pitch -= lookInput.y * sensitivity;

        _pitch = Mathf.Clamp(_pitch, _minPitch, _maxPitch);

        Quaternion rotation = Quaternion.Euler(_pitch, _yaw, 0f);

        Vector3 targetPosition = _target.position + Vector3.up * _height;

        transform.position = targetPosition - rotation * Vector3.forward * _distance;

        transform.rotation = rotation;
    }
}
