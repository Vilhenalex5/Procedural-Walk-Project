using UnityEngine;

public class ProceduralFootStepping : MonoBehaviour
{
    [Header("Foot References")]
    [SerializeField] private Transform _leftFoot;
    [SerializeField] private Transform _rightFoot;

    private Vector3 _leftFootLocalOffset;
    private Vector3 _rightFootLocalOffset;

    private Vector3 _leftTargetPosition;
    private Vector3 _rightTargetPosition;


    private void Start()
    {
        
    }
    private void LateUpdate()
    {
        _leftTargetPosition = transform.TransformPoint(_leftFootLocalOffset);
        _rightTargetPosition = transform.TransformPoint(_rightFootLocalOffset);

        Debug.DrawRay(_leftTargetPosition, Vector3.up * 0.3f, Color.green);
        Debug.DrawRay(_leftTargetPosition, Vector3.up * 0.3f, Color.cyan);

        Debug.DrawLine(_leftFoot.position, _leftTargetPosition, Color.yellow);
        Debug.DrawLine(_rightFoot.position, _leftTargetPosition, Color.yellow);
    }
}
