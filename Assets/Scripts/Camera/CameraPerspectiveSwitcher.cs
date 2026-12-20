using UnityEngine;
using UnityEngine.InputSystem;

public class CameraPerspectiveSwitcher : MonoBehaviour
{
    public enum CameraMode
    {
        ThirdPerson,
        FirstPerson
    }

    public enum TransitionState
    {
        None,
        TransitioningToFirstPerson,
        TransitioningToThirdPerson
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

    [Header("Zoom Transition Settings")]
    [Tooltip("Duration when zooming in to First-Person perspective (e.g. on grapple click).")]
    [SerializeField] private float zoomInDuration = 0.28f;

    [Tooltip("Duration when zooming out to Third-Person perspective (e.g. after landing or grapple ends).")]
    [SerializeField] private float zoomOutDuration = 0.55f;

    [SerializeField] private AnimationCurve transitionCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    private Camera cam;
    private PlayerInputActions inputActions;
    private CameraMode currentMode;
    private CameraMode targetMode;
    private TransitionState transitionState = TransitionState.None;
    private float transitionProgress = 0f;
    private Transform cachedTarget;
    private RunnerVisualVisibility cachedVisual;

    private CameraMode savedPreRescueMode = CameraMode.ThirdPerson;
    private bool isForcedDuringRescue = false;
    private bool subscribedToRescue = false;

    public event System.Action<CameraMode> OnPerspectiveChanged;
    public event System.Action<bool> OnLocalMeshVisibilityChanged;

    public bool IsTransitioning => transitionState != TransitionState.None;

    private void Awake()
    {
        cam = GetComponent<Camera>();
        inputActions = new PlayerInputActions();

        FindCameraComponents();
        currentMode = startingMode;
        targetMode = startingMode;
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
        TrySubscribeRescueEvents();
    }

    private void OnDisable()
    {
        UnsubscribeRescueEvents();
        inputActions.Player.ToggleCamera.performed -= OnToggleCameraInput;
        inputActions.Player.Disable();
    }

    private void OnDestroy()
    {
        UnsubscribeRescueEvents();
    }

    private void Start()
    {
        FindCameraComponents();
        TrySubscribeRescueEvents();
        ApplyCameraMode(currentMode);
        OnPerspectiveChanged?.Invoke(currentMode);
    }

    private void TrySubscribeRescueEvents()
    {
        if (subscribedToRescue || WaterRescueManager.Instance == null)
            return;

        WaterRescueManager.Instance.OnRescueStarted -= HandleRescueStarted;
        WaterRescueManager.Instance.OnRescueStarted += HandleRescueStarted;
        WaterRescueManager.Instance.OnRescueEnded -= HandleRescueEnded;
        WaterRescueManager.Instance.OnRescueEnded += HandleRescueEnded;
        WaterRescueManager.Instance.OnRescueStateChanged -= HandleRescueStateChanged;
        WaterRescueManager.Instance.OnRescueStateChanged += HandleRescueStateChanged;
        subscribedToRescue = true;
    }

    private void UnsubscribeRescueEvents()
    {
        if (!subscribedToRescue || WaterRescueManager.Instance == null)
            return;

        WaterRescueManager.Instance.OnRescueStarted -= HandleRescueStarted;
        WaterRescueManager.Instance.OnRescueEnded -= HandleRescueEnded;
        WaterRescueManager.Instance.OnRescueStateChanged -= HandleRescueStateChanged;
        subscribedToRescue = false;
    }

    private void HandleRescueStarted(WaterFallData fallData)
    {
        ForceThirdPersonForRescue();
    }

    private void HandleRescueStateChanged(WaterRescueState newState)
    {
        if (newState == WaterRescueState.Falling ||
            newState == WaterRescueState.Drowning ||
            newState == WaterRescueState.Contest ||
            newState == WaterRescueState.RunnerWinning ||
            newState == WaterRescueState.SaboteurWinning ||
            newState == WaterRescueState.LaboonRescue ||
            newState == WaterRescueState.ReturningToGame)
        {
            ForceThirdPersonForRescue();
        }
        else if (newState == WaterRescueState.None || newState == WaterRescueState.Complete)
        {
            RestorePerspectiveAfterRescue();
        }
    }

    private void HandleRescueEnded()
    {
        RestorePerspectiveAfterRescue();
    }

    private void ForceThirdPersonForRescue()
    {
        if (isForcedDuringRescue)
            return;

        savedPreRescueMode = GetTargetMode();
        isForcedDuringRescue = true;

        if (savedPreRescueMode == CameraMode.FirstPerson)
        {
            SetCameraMode(CameraMode.ThirdPerson, smooth: false);
        }
    }

    private void RestorePerspectiveAfterRescue()
    {
        if (!isForcedDuringRescue)
            return;

        isForcedDuringRescue = false;
        SetCameraMode(savedPreRescueMode, smooth: false);
    }

    private void OnToggleCameraInput(InputAction.CallbackContext context)
    {
        if (WaterRescueManager.Instance != null && WaterRescueManager.Instance.IsRescueActive)
            return;

        ToggleCamera();
    }

    private void Update()
    {
        if (!subscribedToRescue)
        {
            TrySubscribeRescueEvents();
        }

        if (transitionState != TransitionState.None)
        {
            UpdateTransition();
        }
        else
        {
            if (cam != null)
            {
                float targetFov = (currentMode == CameraMode.FirstPerson) ? fppFov : tppFov;
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, fovTransitionSpeed * Time.deltaTime);
            }
        }
    }

    private void LateUpdate()
    {
        if (transitionState != TransitionState.None)
        {
            PerformTransitionLateUpdate();
        }
    }

    private void UpdateTransition()
    {
        Vector2 lookInput = inputActions.Player.Look.ReadValue<Vector2>();
        if (thirdPersonCamera != null) thirdPersonCamera.UpdateLook(lookInput);
        if (firstPersonCamera != null) firstPersonCamera.UpdateLook(lookInput);

        if (thirdPersonCamera != null && firstPersonCamera != null)
        {
            firstPersonCamera.SetLookRotation(thirdPersonCamera.GetYaw(), thirdPersonCamera.GetPitch());
        }

        float currentDuration = (transitionState == TransitionState.TransitioningToThirdPerson)
            ? zoomOutDuration
            : zoomInDuration;

        float step = (1f / Mathf.Max(currentDuration, 0.01f)) * Time.deltaTime;
        transitionProgress += step;

        if (transitionState == TransitionState.TransitioningToFirstPerson)
        {
            if (transitionProgress >= 0.7f)
            {
                NotifyMeshVisibility(false);
            }
        }
        else if (transitionState == TransitionState.TransitioningToThirdPerson)
        {
            NotifyMeshVisibility(true);
        }

        if (transitionProgress >= 1f)
        {
            CompleteTransition();
        }
    }

    private void PerformTransitionLateUpdate()
    {
        var (tppPos, tppRot) = (thirdPersonCamera != null)
            ? thirdPersonCamera.CalculateCameraTransform()
            : (transform.position, transform.rotation);

        var (fppPos, fppRot) = (firstPersonCamera != null)
            ? firstPersonCamera.CalculateCameraTransform()
            : (transform.position, transform.rotation);

        float curveT = transitionCurve != null ? transitionCurve.Evaluate(Mathf.Clamp01(transitionProgress)) : Mathf.Clamp01(transitionProgress);

        if (transitionState == TransitionState.TransitioningToFirstPerson)
        {
            transform.position = Vector3.Lerp(tppPos, fppPos, curveT);
            transform.rotation = Quaternion.Slerp(tppRot, fppRot, curveT);
            if (cam != null)
            {
                cam.fieldOfView = Mathf.Lerp(tppFov, fppFov, curveT);
            }
        }
        else if (transitionState == TransitionState.TransitioningToThirdPerson)
        {
            transform.position = Vector3.Lerp(fppPos, tppPos, curveT);
            transform.rotation = Quaternion.Slerp(fppRot, tppRot, curveT);
            if (cam != null)
            {
                cam.fieldOfView = Mathf.Lerp(fppFov, tppFov, curveT);
            }
        }
    }

    private void CompleteTransition()
    {
        transitionProgress = 1f;
        currentMode = targetMode;
        transitionState = TransitionState.None;

        ApplyCameraMode(currentMode);
        OnPerspectiveChanged?.Invoke(currentMode);
        NotifyMeshVisibility(currentMode == CameraMode.ThirdPerson);

        if (cam != null)
        {
            cam.fieldOfView = (currentMode == CameraMode.FirstPerson) ? fppFov : tppFov;
        }
    }

    public void ToggleCamera(bool smooth = true)
    {
        CameraMode nextMode = (GetTargetMode() == CameraMode.ThirdPerson)
            ? CameraMode.FirstPerson
            : CameraMode.ThirdPerson;

        SetCameraMode(nextMode, smooth);
    }

    public void SetCameraMode(CameraMode newMode, bool smooth = true)
    {
        FindCameraComponents();

        float targetDuration = (newMode == CameraMode.ThirdPerson) ? zoomOutDuration : zoomInDuration;

        if (!smooth || targetDuration <= 0f)
        {
            transitionState = TransitionState.None;
            transitionProgress = 1f;
            SyncCameraRotation(currentMode, newMode);

            currentMode = newMode;
            targetMode = newMode;
            ApplyCameraMode(currentMode);

            if (cam != null)
            {
                cam.fieldOfView = (currentMode == CameraMode.FirstPerson) ? fppFov : tppFov;
            }

            OnPerspectiveChanged?.Invoke(currentMode);
            NotifyMeshVisibility(currentMode == CameraMode.ThirdPerson);
            return;
        }

        if (newMode == currentMode && transitionState == TransitionState.None)
        {
            return;
        }

        if (transitionState != TransitionState.None)
        {
            if (targetMode == newMode)
            {
                return;
            }

            transitionProgress = Mathf.Clamp01(1f - transitionProgress);
            targetMode = newMode;
            transitionState = (newMode == CameraMode.FirstPerson)
                ? TransitionState.TransitioningToFirstPerson
                : TransitionState.TransitioningToThirdPerson;
            return;
        }

        targetMode = newMode;
        transitionProgress = 0f;
        transitionState = (newMode == CameraMode.FirstPerson)
            ? TransitionState.TransitioningToFirstPerson
            : TransitionState.TransitioningToThirdPerson;

        SyncCameraRotation(currentMode, targetMode);

        if (thirdPersonCamera != null) thirdPersonCamera.enabled = false;
        if (firstPersonCamera != null) firstPersonCamera.enabled = false;

        if (transitionState == TransitionState.TransitioningToThirdPerson)
        {
            NotifyMeshVisibility(true);
        }
    }

    public void SetTarget(Transform target)
    {
        cachedTarget = target;
        cachedVisual = target != null ? target.GetComponent<RunnerVisualVisibility>() : null;
        FindCameraComponents();

        if (thirdPersonCamera != null) thirdPersonCamera.SetTarget(target);
        if (firstPersonCamera != null) firstPersonCamera.SetTarget(target);

        if (cachedVisual != null)
        {
            cachedVisual.SetPerspective(currentMode);
        }
    }

    private void NotifyMeshVisibility(bool isVisible)
    {
        OnLocalMeshVisibilityChanged?.Invoke(isVisible);
        if (cachedVisual != null)
        {
            cachedVisual.SetMeshVisibility(isVisible);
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
    public CameraMode GetTargetMode() => (transitionState != TransitionState.None) ? targetMode : currentMode;
    public bool IsFirstPerson() => GetTargetMode() == CameraMode.FirstPerson;
    public bool IsThirdPerson() => GetTargetMode() == CameraMode.ThirdPerson;
}
