using UnityEngine;

public class ThirdPersonCamera : MonoBehaviour
{
    [Header("Target & Pivot")]
    [SerializeField] private Transform target;
    [SerializeField] private float height = 1.65f;
    [SerializeField] private float shoulderOffset = 0.45f;

    [Header("Distance Settings")]
    [SerializeField] private float defaultDistance = 4.0f;
    [SerializeField] private float minDistance = 0.5f;

    [Header("Mouse Sensitivity & Angle Limits")]
    [SerializeField] private float sensitivity = 120f;
    [SerializeField] private float minVerticalAngle = -35f;
    [SerializeField] private float maxVerticalAngle = 65f;

    [Header("Smoothing Speeds")]
    [SerializeField] private float zoomOutSmoothSpeed = 10f;
    [SerializeField] private float zoomInSmoothSpeed = 25f;
    [SerializeField] private float rotationSmoothSpeed = 20f;

    [Header("Collision & Occlusion")]
    [SerializeField] private float cameraRadius = 0.2f;
    [SerializeField] private float collisionOffset = 0.15f;

    private PlayerInputActions inputActions;
    private Vector2 lookInput;
    private float yaw;
    private float pitch = 10f;
    private float currentDistance;
    private float distanceSmoothVelocity;
    private Quaternion currentRotation;

    private void Awake()
    {
        inputActions = new PlayerInputActions();
        currentDistance = defaultDistance;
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
            currentRotation = Quaternion.Euler(pitch, yaw, 0f);
        }
    }

    public void SetLookRotation(float newYaw, float newPitch)
    {
        yaw = newYaw;
        pitch = newPitch;
        currentRotation = Quaternion.Euler(pitch, yaw, 0f);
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

        Quaternion targetRotation = Quaternion.Euler(pitch, yaw, 0f);
        currentRotation = Quaternion.Slerp(currentRotation, targetRotation, 1f - Mathf.Exp(-rotationSmoothSpeed * Time.deltaTime));

        Vector3 pivotPosition = target.position + Vector3.up * height + (currentRotation * Vector3.right) * shoulderOffset;
        Vector3 lookDirection = -(currentRotation * Vector3.forward);

        float targetDistance = defaultDistance;

        RaycastHit[] hits = Physics.SphereCastAll(
            pivotPosition,
            cameraRadius,
            lookDirection,
            defaultDistance,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore);

        if (hits.Length > 0)
        {
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            for (int i = 0; i < hits.Length; i++)
            {
                RaycastHit hit = hits[i];

                // Skip the player's own colliders
                if (target != null && hit.collider.transform.root == target.root)
                    continue;

                // Only block camera on surfaces with CameraCollisionSurface
                if (hit.collider.GetComponentInParent<CameraCollisionSurface>() == null)
                    continue;

                targetDistance = Mathf.Clamp(hit.distance - collisionOffset, minDistance, defaultDistance);
                break;
            }
        }

        float smoothSpeed = (targetDistance < currentDistance) ? zoomInSmoothSpeed : zoomOutSmoothSpeed;
        currentDistance = Mathf.Lerp(currentDistance, targetDistance, 1f - Mathf.Exp(-smoothSpeed * Time.deltaTime));

        Vector3 calculatedPosition = pivotPosition + lookDirection * currentDistance;
        return (calculatedPosition, currentRotation);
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

        var (calculatedPosition, calculatedRotation) = CalculateCameraTransform();
        transform.position = calculatedPosition;
        transform.rotation = calculatedRotation;
    }
}