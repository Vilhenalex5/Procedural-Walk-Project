using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
[DefaultExecutionOrder(-200)]
public class PlayerMovement : MonoBehaviour
{
    [Header("Input")]
    [SerializeField] private InputActionReference _moveAction;

    [Header("Movement")]
    [SerializeField] private float _moveSpeed;
    [SerializeField] private float _rotationSpeed;
    [SerializeField] private float _gravity;
    private float _stairSpeedMultiplier = 1f;

    [Header("Walking Animation")]
    [SerializeField] private float _animationReferenceSpeed;
    [SerializeField] private float _animationRateBlend;

    [Header("References")]
    [SerializeField] private Transform _cameraTransform;
    [SerializeField] private Animator _animator;
    private ProceduralFootIK _footIK;

    private CharacterController _controller;
    private float _verticalVelocity;

    private void Awake()
    {
        _animator.applyRootMotion = true;

        _footIK = GetComponent<ProceduralFootIK>();

        _controller = GetComponent<CharacterController>();

        _controller.minMoveDistance = 0f;

        _animator.updateMode = AnimatorUpdateMode.Normal;

        _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        Rigidbody body = GetComponent<Rigidbody>();

        if (body != null)
        {
            body.isKinematic = true;
            body.useGravity = false;
        }

    }

    private void OnEnable()
    {
        _moveAction.action.Enable();
    }

    private void OnDisable()
    {
        _moveAction.action.Disable();
        if (_animator != null) _animator.speed = 1f;
    }
    private void OnAnimatorMove()
    {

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

                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, blend);
            }
        }

        moveDirection = Vector3.ClampMagnitude(moveDirection, 1f);

        if (_controller.isGrounded && _verticalVelocity < 0f)
        {

            _verticalVelocity = -2f;
        }

        _verticalVelocity += _gravity * Time.deltaTime;

        float targetMultiplier = _footIK != null ? _footIK.StairMovementMultiplier : 1f;

        _stairSpeedMultiplier = Mathf.MoveTowards(_stairSpeedMultiplier, targetMultiplier, 4f * Time.deltaTime);

        Vector3 velocity = moveDirection * (_moveSpeed * _stairSpeedMultiplier);
        velocity.y = _verticalVelocity;

        Vector3 beforeMove = transform.position;
        Vector3 requestedMove = velocity * Time.deltaTime;

        CollisionFlags flags = _controller.Move(requestedMove);

        Vector3 actualMove = transform.position - beforeMove;


        if (_animator != null)
        {
            _animator.SetFloat("Speed", moveDirection.magnitude, 0.1f, Time.deltaTime);

            float rate = moveDirection.sqrMagnitude > 0.0001f ? Mathf.Clamp(Mathf.Max(0f, _moveSpeed) / Mathf.Max(0.1f, _animationReferenceSpeed), 0.25f, 3f): 1f;

            _animator.speed = Mathf.Lerp(_animator.speed, rate, 1f - Mathf.Exp(-Mathf.Max(0.1f, _animationRateBlend) * Time.deltaTime));
        }
    }
}
