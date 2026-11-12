using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Input")]
    [SerializeField] private InputActionReference _moveAction;

    [Header("Movement")]
    [SerializeField] private float _moveSpeed;
    [SerializeField] private float _rotationSpeed;
    [SerializeField] private float _gravity;
    private float _stairSpeedMultiplier = 1f;

    [Header("References")]
    [SerializeField] private Transform _cameraTransform;
    [SerializeField] private Animator _animator;
    private ProceduralFootIK _footIK;

    private CharacterController _controller;
    private float _verticalVelocity;

    private void Awake()
    {
        _footIK = GetComponent<ProceduralFootIK>();
        _controller = GetComponent<CharacterController>();

    }

    private void OnEnable()
    {
        _moveAction.action.Enable();
    }

    private void OnDisable()
    {
       _moveAction.action.Disable();
    }

    private void Update()
    {
        Vector2 input = _moveAction.action.ReadValue<Vector2>();

        input = Vector2.ClampMagnitude(input, 1f);

        Vector3 moveDirection = new Vector3(input.x, 0f, input.y);

        if (_cameraTransform != null)
        {
            Vector3 forward = _cameraTransform.forward;
            Vector3 right = _cameraTransform.right;

            forward.y = 0f;
            right.y = 0f;

            forward.Normalize();
            right.Normalize();

            moveDirection = forward * input.y + right * input.x;

            
            if (forward.sqrMagnitude > 0.001f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(forward);

                float blend = 1f - Mathf.Exp(-_rotationSpeed * Time.deltaTime);

                transform.rotation = Quaternion.Slerp(transform.rotation,targetRotation,blend);
            }
        }

        moveDirection = Vector3.ClampMagnitude(moveDirection, 1f);

        if (_controller.isGrounded && _verticalVelocity < 0f)
        {

            _verticalVelocity = -2f;
        }

        _verticalVelocity += _gravity * Time.deltaTime;

        float targetMultiplier = _footIK != null ? _footIK.StairMovementMultiplier : 1f;

        _stairSpeedMultiplier = Mathf.MoveTowards( _stairSpeedMultiplier, targetMultiplier, 4f * Time.deltaTime);

        Vector3 velocity = moveDirection * (_moveSpeed * _stairSpeedMultiplier);
        velocity.y = _verticalVelocity;

        _controller.Move(velocity * Time.deltaTime);

        if (_animator != null)
        {
            _animator.SetFloat("Speed", moveDirection.magnitude, 0.1f,Time.deltaTime);
        }
    }
}
