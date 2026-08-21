using UnityEngine;
using UnityEngine.InputSystem;

public class CameraPerspectiveSwitcher : MonoBehaviour
{
    public enum CameraMode
    {
        ThirdPerson,
        FirstPerson
    }

    [Header("Current Mode")]
    [SerializeField] private CameraMode startingMode = CameraMode.ThirdPerson;

    [Header("Camera Components")]
    [SerializeField] private ThirdPersonCamera thirdPersonCamera;
    [SerializeField] private FirstPersonCamera firstPersonCamera;

    [Header("Field of View")]
    [SerializeField] private float tppFov = 60f;
    [SerializeField] private float fppFov = 75f;
    [SerializeField] private float fovTransitionSpeed = 12f;

    private Camera cam;
    private PlayerInputActions inputActions;
    private CameraMode currentMode;
    private Transform cachedTarget;

    public event System.Action<CameraMode> OnPerspectiveChanged;

    private void Awake()
    {
        cam = GetComponent<Camera>();
        inputActions = new PlayerInputActions();

        FindCameraComponents();
        currentMode = startingMode;
    }

    private void FindCameraComponents()
    {
        if (thirdPersonCamera == null)
            thirdPersonCamera = GetComponent<ThirdPersonCamera>();

        if (firstPersonCamera == null)
            firstPersonCamera = GetComponent<FirstPersonCamera>();
    }

    private void OnEnable()
    {
        inputActions.Player.Enable();
        inputActions.Player.ToggleCamera.performed += OnToggleCameraInput;
    }

    private void OnDisable()
    {
        inputActions.Player.ToggleCamera.performed -= OnToggleCameraInput;
        inputActions.Player.Disable();
    }

    private void Start()
    {
        FindCameraComponents();
        ApplyCameraMode(currentMode);
        OnPerspectiveChanged?.Invoke(currentMode);
    }

    private void OnToggleCameraInput(InputAction.CallbackContext context)
    {
        ToggleCamera();
    }

    private void Update()
    {
        if (cam != null)
        {
            float targetFov = (currentMode == CameraMode.FirstPerson) ? fppFov : tppFov;
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, fovTransitionSpeed * Time.deltaTime);
        }
    }

    public void ToggleCamera()
    {
        CameraMode newMode = (currentMode == CameraMode.ThirdPerson)
            ? CameraMode.FirstPerson
            : CameraMode.ThirdPerson;

        SetCameraMode(newMode);
    }

    public void SetCameraMode(CameraMode newMode)
    {
        FindCameraComponents();

        SyncCameraRotation(currentMode, newMode);

        currentMode = newMode;
        ApplyCameraMode(currentMode);

        OnPerspectiveChanged?.Invoke(currentMode);
    }

    public void SetTarget(Transform target)
    {
        cachedTarget = target;
        FindCameraComponents();

        if (thirdPersonCamera != null) thirdPersonCamera.SetTarget(target);
        if (firstPersonCamera != null) firstPersonCamera.SetTarget(target);

        if (target != null)
        {
            RunnerVisualVisibility visual = target.GetComponent<RunnerVisualVisibility>();
            if (visual != null)
            {
                visual.SetPerspective(currentMode);
            }
        }
    }

    private void SyncCameraRotation(CameraMode fromMode, CameraMode toMode)
    {
        if (thirdPersonCamera == null || firstPersonCamera == null) return;

        if (fromMode == CameraMode.ThirdPerson && toMode == CameraMode.FirstPerson)
        {
            firstPersonCamera.SetLookRotation(thirdPersonCamera.GetYaw(), thirdPersonCamera.GetPitch());
            if (cachedTarget != null) firstPersonCamera.SetTarget(cachedTarget);
        }
        else if (fromMode == CameraMode.FirstPerson && toMode == CameraMode.ThirdPerson)
        {
            thirdPersonCamera.SetLookRotation(firstPersonCamera.GetYaw(), firstPersonCamera.GetPitch());
            if (cachedTarget != null) thirdPersonCamera.SetTarget(cachedTarget);
        }
    }

    private void ApplyCameraMode(CameraMode mode)
    {
        FindCameraComponents();

        if (mode == CameraMode.ThirdPerson)
        {
            if (thirdPersonCamera != null) thirdPersonCamera.enabled = true;
            if (firstPersonCamera != null) firstPersonCamera.enabled = false;
        }
        else
        {
            if (firstPersonCamera != null) firstPersonCamera.enabled = true;
            if (thirdPersonCamera != null) thirdPersonCamera.enabled = false;
        }
    }

    public CameraMode GetCurrentMode() => currentMode;
    public bool IsFirstPerson() => currentMode == CameraMode.FirstPerson;
    public bool IsThirdPerson() => currentMode == CameraMode.ThirdPerson;
}
