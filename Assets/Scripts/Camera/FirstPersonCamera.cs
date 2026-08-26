using UnityEngine;

public class FirstPersonCamera : MonoBehaviour
{
    [Header("Target")]
    [SerializeField] private Transform target;

    [Header("Eye Position Offset")]
    [SerializeField] private float eyeHeight = 1.55f;
    [SerializeField] private float forwardOffset = 0.18f;

    [Header("Mouse Sensitivity & Angle Limits")]
    [SerializeField] private float sensitivity = 120f;
    [SerializeField] private float minVerticalAngle = -80f;
    [SerializeField] private float maxVerticalAngle = 85f;
    [SerializeField] private float positionSmoothSpeed = 25f;

    private PlayerInputActions inputActions;
    private Vector2 lookInput;
    private float yaw;
    private float pitch = 0f;

    private void Awake()
    {
        inputActions = new PlayerInputActions();
    }

    private void OnEnable()
    {
        inputActions.Player.Enable();
    }

    private void OnDisable()
    {
        inputActions.Player.Disable();
    }

    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
        if (target != null)
        {
            yaw = target.eulerAngles.y;
        }
    }

    public void SetLookRotation(float newYaw, float newPitch)
    {
        yaw = newYaw;
        pitch = newPitch;
    }

    public float GetYaw() => yaw;
    public float GetPitch() => pitch;

    public void UpdateLook(Vector2 input)
    {
        yaw += input.x * sensitivity * Time.deltaTime;
        pitch -= input.y * sensitivity * Time.deltaTime;
        pitch = Mathf.Clamp(pitch, minVerticalAngle, maxVerticalAngle);
    }

    public (Vector3 position, Quaternion rotation) CalculateCameraTransform()
    {
        if (target == null)
            return (transform.position, transform.rotation);

        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 eyePosition = target.position + Vector3.up * eyeHeight + (rotation * Vector3.forward) * forwardOffset;

        Vector3 smoothedPosition = Vector3.Lerp(
            transform.position,
            eyePosition,
            positionSmoothSpeed * Time.deltaTime
        );

        return (smoothedPosition, rotation);
    }

    private void Update()
    {
        if (target == null)
            return;

        lookInput = inputActions.Player.Look.ReadValue<Vector2>();
        UpdateLook(lookInput);
    }

    private void LateUpdate()
    {
        if (target == null)
            return;

        var (smoothedPosition, rotation) = CalculateCameraTransform();
        transform.position = smoothedPosition;
        transform.rotation = rotation;
    }
}
