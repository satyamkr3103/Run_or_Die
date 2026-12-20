using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Netcode;
using UnityEngine.Rendering.Universal;

public enum CameraSwitcherState
{
    Idle,
    Transitioning,
    Tracking
}

public class SaboteurCameraSwitcher : MonoBehaviour
{
    [Header("CCTV Camera Reference Mounts")]
    [SerializeField] private Camera[] cameras;

    [Header("Smart Tracking")]
    [Tooltip("Enable or disable pan/tilt servo tracking.")]
    [SerializeField] private bool trackingEnabled = true;

    [Tooltip("Maximum distance from camera to Runner to engage tracking.")]
    [SerializeField] private float trackingDistance = 45f;

    [Tooltip("Maximum horizontal pan angle in degrees from rest pose.")]
    [SerializeField] private float horizontalRotationLimit = 25f;

    [Tooltip("Maximum vertical tilt angle in degrees from rest pose.")]
    [SerializeField] private float verticalRotationLimit = 15f;

    [Tooltip("Detection cone half-angle from rest forward vector. Must be within this angle to engage tracking.")]
    [SerializeField] private float trackingDetectionAngle = 23f;

    [Tooltip("Time in seconds the Runner must continuously satisfy tracking conditions before camera starts rotating.")]
    [SerializeField] private float trackingStartDelay = 0.2f;

    [Tooltip("Speed at which the camera rotates to follow the Runner.")]
    [SerializeField] private float trackingSpeed = 1.5f;

    [Tooltip("Speed at which the camera returns to its rest pose when tracking disengages.")]
    [SerializeField] private float returnSpeed = 1.5f;

    [Tooltip("Require direct line-of-sight (unobstructed raycast) to track.")]
    [SerializeField] private bool requireLineOfSight = true;

    [Tooltip("Layers that block line of sight between camera and Runner.")]
    [SerializeField] private LayerMask occludingLayers = ~0;

    [Header("Camera Finder")]
    [Tooltip("Cooldown in seconds between Find Runner activations.")]
    [SerializeField] private float findCooldown = 0.75f;

    [Tooltip("Maximum search distance when scoring cameras for Find Runner.")]
    [SerializeField] private float maxSearchDistance = 100f;

    [Header("Camera Transition")]
    [Tooltip("Duration in seconds for the smooth flight transition between CCTVs.")]
    [SerializeField] private float transitionDuration = 0.45f;

    private CameraSwitcherState currentState = CameraSwitcherState.Idle;
    private int currentCameraIndex = 0;
    private int queuedCameraIndex = -1;

    private Camera activeRenderCamera;
    private UniversalAdditionalCameraData activeRenderCameraData;

    private Vector3[] cctvRestPositions;
    private Quaternion[] cctvRestRotations;
    private float[] cctvFOVs;
    private float[] cctvNearClips;
    private float[] cctvFarClips;

    private float trackingConditionTimer = 0f;
    private bool isActivelyTracking = false;
    private float lastLOSTime = 0f;
    private bool lastLOSResult = false;
    private const float LOS_CHECK_INTERVAL = 0.1f;

    private float lastFindTime = -10f;
    private Coroutine transitionCoroutine;
    private PlayerInputActions inputActions;
    private bool controlsEnabled;
    private Transform cachedRunnerTransform;
    private bool hasRecoveredCurrentRescue = false;

    public event Action<int> OnCameraChanged;
    public event Action<CameraSwitcherState> OnStateChanged;
    public event Action<bool> OnSearchingStatusChanged;

    public static SaboteurCameraSwitcher Instance { get; private set; }

    public CameraSwitcherState CurrentState => currentState;
    public Camera CurrentCamera => activeRenderCamera != null ? activeRenderCamera : (cameras != null && cameras.Length > 0 ? cameras[0] : null);
    public Camera[] AllCameras => cameras;
    public int CurrentCameraIndex => currentCameraIndex;
    public int TotalCameras => cameras != null ? cameras.Length : 0;
    public float FindCooldownRemaining => Mathf.Max(0f, (lastFindTime + findCooldown) - Time.time);

    public bool ContainsCamera(Camera cam)
    {
        if (cam == null || cameras == null) return false;
        if (cam == activeRenderCamera) return true;
        for (int i = 0; i < cameras.Length; i++)
        {
            if (cameras[i] == cam) return true;
        }
        return false;
    }

    public bool IsPhysicalCCTVCamera(Camera cam)
    {
        if (cam == null || cameras == null) return false;
        if (cam == activeRenderCamera) return false;
        for (int i = 0; i < cameras.Length; i++)
        {
            if (cameras[i] == cam) return true;
        }
        return false;
    }

    private void Awake()
    {
        Instance = this;
        transform.localRotation = Quaternion.identity;
        inputActions = new PlayerInputActions();

        CacheCCTVPoses();
        StripCCTVAudioListeners();
        SetupActiveRenderCamera();

        AudioListener existing = GetComponent<AudioListener>();
        if (existing != null)
        {
            if (Application.isPlaying) Destroy(existing);
            else DestroyImmediate(existing);
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void CacheCCTVPoses()
    {
        if (cameras == null || cameras.Length == 0) return;

        int count = cameras.Length;
        cctvRestPositions = new Vector3[count];
        cctvRestRotations = new Quaternion[count];
        cctvFOVs = new float[count];
        cctvNearClips = new float[count];
        cctvFarClips = new float[count];

        for (int i = 0; i < count; i++)
        {
            if (cameras[i] != null)
            {
                cctvRestPositions[i] = cameras[i].transform.position;
                cctvRestRotations[i] = cameras[i].transform.rotation;
                cctvFOVs[i] = cameras[i].fieldOfView;
                cctvNearClips[i] = cameras[i].nearClipPlane;
                cctvFarClips[i] = cameras[i].farClipPlane;

                cameras[i].enabled = false;
                cameras[i].gameObject.SetActive(true);
            }
            else
            {
                cctvRestPositions[i] = transform.position;
                cctvRestRotations[i] = transform.rotation;
                cctvFOVs[i] = 60f;
                cctvNearClips[i] = 0.3f;
                cctvFarClips[i] = 1000f;
            }
        }
    }

    private void SetupActiveRenderCamera()
    {
        if (activeRenderCamera != null) return;

        Transform existingCam = transform.Find("[SaboteurActiveCamera]");
        if (existingCam != null)
        {
            activeRenderCamera = existingCam.GetComponent<Camera>();
        }

        if (activeRenderCamera == null)
        {
            GameObject camObj = new GameObject("[SaboteurActiveCamera]");
            camObj.transform.SetParent(transform, false);
            activeRenderCamera = camObj.AddComponent<Camera>();
        }

        Camera template = (cameras != null && cameras.Length > 0 && cameras[0] != null) ? cameras[0] : Camera.main;
        if (template != null)
        {
            activeRenderCamera.CopyFrom(template);
            activeRenderCamera.clearFlags = template.clearFlags;
            activeRenderCamera.backgroundColor = template.backgroundColor;
            activeRenderCamera.cullingMask = template.cullingMask;
            activeRenderCamera.depth = template.depth;
            activeRenderCamera.renderingPath = template.renderingPath;
        }

        activeRenderCameraData = activeRenderCamera.GetUniversalAdditionalCameraData();
        if (activeRenderCameraData == null)
        {
            activeRenderCameraData = activeRenderCamera.gameObject.AddComponent<UniversalAdditionalCameraData>();
        }

        if (template != null)
        {
            UniversalAdditionalCameraData templateData = template.GetUniversalAdditionalCameraData();
            if (templateData != null && activeRenderCameraData != null)
            {
                activeRenderCameraData.renderPostProcessing = templateData.renderPostProcessing;
                activeRenderCameraData.renderShadows = templateData.renderShadows;
                activeRenderCameraData.requiresColorTexture = templateData.requiresColorTexture;
                activeRenderCameraData.requiresDepthTexture = templateData.requiresDepthTexture;
            }
        }

        activeRenderCamera.enabled = true;
        activeRenderCamera.gameObject.SetActive(true);

        if (cameras != null && cameras.Length > 0 && cameras[0] != null)
        {
            activeRenderCamera.transform.position = cctvRestPositions[0];
            activeRenderCamera.transform.rotation = cctvRestRotations[0];
            activeRenderCamera.fieldOfView = cctvFOVs[0];
            activeRenderCamera.nearClipPlane = cctvNearClips[0];
            activeRenderCamera.farClipPlane = cctvFarClips[0];
        }
    }

    private void StripCCTVAudioListeners()
    {
        if (cameras == null) return;
        if (AudioListenerManager.Instance != null)
        {
            AudioListenerManager.Instance.StripCCTVAudioListeners(cameras);
        }
    }

    public void SyncListenerToCurrentCamera()
    {
        if (activeRenderCamera != null && AudioListenerManager.Instance != null)
        {
            AudioListenerManager.Instance.SyncSaboteurListener(activeRenderCamera.transform);
        }
    }

    private void OnEnable()
    {
        transform.localRotation = Quaternion.identity;
        StartCoroutine(Initialize());
        SubscribeRescueEvents();
        SyncListenerToCurrentCamera();
    }

    private void OnDisable()
    {
        UnsubscribeRescueEvents();
        DisableControls();
        if (activeRenderCamera != null)
        {
            activeRenderCamera.gameObject.SetActive(false);
        }
    }

    private void SubscribeRescueEvents()
    {
        if (WaterRescueManager.Instance != null)
        {
            WaterRescueManager.Instance.OnRescueEnded -= HandleRescueEnded;
            WaterRescueManager.Instance.OnRescueEnded += HandleRescueEnded;
            WaterRescueManager.Instance.OnRescueStateChanged -= HandleRescueStateChanged;
            WaterRescueManager.Instance.OnRescueStateChanged += HandleRescueStateChanged;
        }
    }

    private void UnsubscribeRescueEvents()
    {
        if (WaterRescueManager.Instance != null)
        {
            WaterRescueManager.Instance.OnRescueEnded -= HandleRescueEnded;
            WaterRescueManager.Instance.OnRescueStateChanged -= HandleRescueStateChanged;
        }
    }

    private void HandleRescueEnded()
    {
        NetworkPlayerRole playerRole = FindLocalPlayerRole();
        if (playerRole != null && !playerRole.IsSaboteur())
        {
            DisableAllCameras();
            return;
        }

        Vector3 respawnPos = Vector3.zero;
        int preferredCamIndex = -1;
        if (WaterRescueManager.Instance != null)
        {
            respawnPos = WaterRescueManager.Instance.CurrentFallData.nearestSafeGround;
            preferredCamIndex = WaterRescueManager.Instance.GetRespawnCameraIndex(respawnPos);
        }

        RecoverAfterRescue(respawnPos, preferredCamIndex);
    }

    private void HandleRescueStateChanged(WaterRescueState state)
    {
        NetworkPlayerRole playerRole = FindLocalPlayerRole();
        if (playerRole != null && !playerRole.IsSaboteur())
        {
            DisableAllCameras();
            return;
        }

        if (state == WaterRescueState.Falling || state == WaterRescueState.Contest || state == WaterRescueState.LaboonRescue)
        {

            hasRecoveredCurrentRescue = false;
        }
        else if (state == WaterRescueState.Complete || state == WaterRescueState.None)
        {
            Vector3 respawnPos = Vector3.zero;
            int preferredCamIndex = -1;
            if (WaterRescueManager.Instance != null)
            {
                respawnPos = WaterRescueManager.Instance.CurrentFallData.nearestSafeGround;
                preferredCamIndex = WaterRescueManager.Instance.GetRespawnCameraIndex(respawnPos);
            }

            RecoverAfterRescue(respawnPos, preferredCamIndex);
        }
    }

    public void RecoverAfterRescue(Vector3 targetRespawnPos = default, int preferredCameraIndex = -1)
    {
        NetworkPlayerRole playerRole = FindLocalPlayerRole();
        if (playerRole != null && !playerRole.IsSaboteur())
        {
            DisableAllCameras();
            return;
        }

        if (hasRecoveredCurrentRescue)
        {
            return;
        }
        hasRecoveredCurrentRescue = true;

        if (transitionCoroutine != null)
        {
            StopCoroutine(transitionCoroutine);
            transitionCoroutine = null;
        }

        SetState(trackingEnabled ? CameraSwitcherState.Tracking : CameraSwitcherState.Idle);
        queuedCameraIndex = -1;

        if (activeRenderCamera == null)
        {
            SetupActiveRenderCamera();
        }

        if (activeRenderCamera != null)
        {
            activeRenderCamera.gameObject.SetActive(true);
            activeRenderCamera.enabled = true;
        }

        cachedRunnerTransform = null;
        lastFindTime = -10f;

        if (preferredCameraIndex >= 0 && cameras != null && preferredCameraIndex < cameras.Length)
        {
            SwitchToCamera(preferredCameraIndex);
        }
        else
        {

            Transform liveRunner = FindRunnerTransform();
            if (liveRunner != null)
            {
                FocusOnPosition(liveRunner.position);
            }
            else if (targetRespawnPos != Vector3.zero)
            {
                FocusOnPosition(targetRespawnPos);
            }
            else
            {
                FindRunner(ignoreCooldown: true);
            }
        }

        SyncListenerToCurrentCamera();
        EnableControls();
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
        {
            FindRunner();
        }
    }

    private void LateUpdate()
    {
        if (currentState == CameraSwitcherState.Tracking)
        {
            UpdateTracking();
        }

        SyncListenerToCurrentCamera();
    }

    private IEnumerator Initialize()
    {
        while (NetworkManager.Singleton == null ||
               NetworkManager.Singleton.LocalClient == null ||
               NetworkManager.Singleton.LocalClient.PlayerObject == null)
        {
            yield return null;
        }

        NetworkPlayerRole playerRole =
            NetworkManager.Singleton.LocalClient.PlayerObject
                .GetComponent<NetworkPlayerRole>();

        while (playerRole == null ||
               playerRole.Role.Value == PlayerRole.Unknown)
        {
            yield return null;

            if (NetworkManager.Singleton == null ||
                NetworkManager.Singleton.LocalClient == null ||
                NetworkManager.Singleton.LocalClient.PlayerObject == null)
            {
                yield break;
            }

            playerRole =
                NetworkManager.Singleton.LocalClient.PlayerObject
                    .GetComponent<NetworkPlayerRole>();
        }

        if (!playerRole.IsSaboteur())
        {
            DisableAllCameras();
            yield break;
        }

        if (activeRenderCamera != null)
        {
            activeRenderCamera.gameObject.SetActive(true);
        }

        SnapToCamera(0);
        EnableControls();
    }

    private void EnableControls()
    {
        if (controlsEnabled)
            return;

        inputActions.Saboteur.CameraLeft.performed += OnCameraLeft;
        inputActions.Saboteur.CameraRight.performed += OnCameraRight;
        inputActions.Saboteur.FindRunner.performed += OnFindRunnerInput;

        inputActions.Saboteur.Enable();
        controlsEnabled = true;
    }

    private void DisableControls()
    {
        if (!controlsEnabled)
            return;

        inputActions.Saboteur.CameraLeft.performed -= OnCameraLeft;
        inputActions.Saboteur.CameraRight.performed -= OnCameraRight;
        inputActions.Saboteur.FindRunner.performed -= OnFindRunnerInput;

        inputActions.Saboteur.Disable();
        controlsEnabled = false;
    }

    private void OnCameraLeft(InputAction.CallbackContext context)
    {
        if (currentCameraIndex <= 0)
            return;

        SwitchCamera(-1);
    }

    private void OnCameraRight(InputAction.CallbackContext context)
    {
        if (cameras != null && currentCameraIndex >= cameras.Length - 1)
            return;

        SwitchCamera(1);
    }

    private void OnFindRunnerInput(InputAction.CallbackContext context)
    {
        FindRunner();
    }

    public void SwitchCamera(int direction)
    {
        if (cameras == null || cameras.Length <= 1)
            return;

        if (currentCameraIndex == 0 && direction < 0)
            return;

        if (currentCameraIndex >= cameras.Length - 1 && direction > 0)
            return;

        int nextIndex = currentCameraIndex + direction;

        if (nextIndex < 0 || nextIndex >= cameras.Length)
        {
            return;
        }

        SwitchToCamera(nextIndex);
    }

    public void SwitchToCamera(int index)
    {
        if (cameras == null || index < 0 || index >= cameras.Length)
            return;

        if (currentState == CameraSwitcherState.Transitioning && transitionCoroutine != null)
        {
            queuedCameraIndex = index;
            return;
        }

        if (index == currentCameraIndex && currentState != CameraSwitcherState.Transitioning)
        {
            SetState(trackingEnabled ? CameraSwitcherState.Tracking : CameraSwitcherState.Idle);
            return;
        }

        StartCameraTransition(index);
    }

    private void StartCameraTransition(int targetIndex)
    {
        if (transitionCoroutine != null)
        {
            StopCoroutine(transitionCoroutine);
        }

        transitionCoroutine = StartCoroutine(TransitionRoutine(targetIndex));
    }

    private IEnumerator TransitionRoutine(int targetIndex)
    {
        SetState(CameraSwitcherState.Transitioning);
        isActivelyTracking = false;
        trackingConditionTimer = 0f;

        if (activeRenderCamera == null)
        {
            SetupActiveRenderCamera();
            if (activeRenderCamera == null)
            {
                SetState(CameraSwitcherState.Idle);
                yield break;
            }
        }

        if (!activeRenderCamera.gameObject.activeSelf)
        {
            activeRenderCamera.gameObject.SetActive(true);
        }
        if (!activeRenderCamera.enabled)
        {
            activeRenderCamera.enabled = true;
        }

        Vector3 startPos = activeRenderCamera.transform.position;
        Quaternion startRot = activeRenderCamera.transform.rotation;
        float startFOV = activeRenderCamera.fieldOfView;
        float startNear = activeRenderCamera.nearClipPlane;
        float startFar = activeRenderCamera.farClipPlane;

        Vector3 targetPos = cctvRestPositions[targetIndex];
        Quaternion targetRot = cctvRestRotations[targetIndex];
        float targetFOV = cctvFOVs[targetIndex];
        float targetNear = cctvNearClips[targetIndex];
        float targetFar = cctvFarClips[targetIndex];

        float duration = Mathf.Max(0.05f, transitionDuration);
        float elapsed = 0f;

        GameAudio.PlayCCTVSwitch();

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float rawT = Mathf.Clamp01(elapsed / duration);

            float t = rawT * rawT * (3f - 2f * rawT);

            activeRenderCamera.transform.position = Vector3.Lerp(startPos, targetPos, t);
            activeRenderCamera.transform.rotation = Quaternion.Slerp(startRot, targetRot, t);
            activeRenderCamera.fieldOfView = Mathf.Lerp(startFOV, targetFOV, t);
            activeRenderCamera.nearClipPlane = Mathf.Lerp(startNear, targetNear, t);
            activeRenderCamera.farClipPlane = Mathf.Lerp(startFar, targetFar, t);

            SyncListenerToCurrentCamera();
            yield return null;
        }

        activeRenderCamera.transform.position = targetPos;
        activeRenderCamera.transform.rotation = targetRot;
        activeRenderCamera.fieldOfView = targetFOV;
        activeRenderCamera.nearClipPlane = targetNear;
        activeRenderCamera.farClipPlane = targetFar;

        currentCameraIndex = targetIndex;
        OnCameraChanged?.Invoke(currentCameraIndex);
        SyncListenerToCurrentCamera();

        if (queuedCameraIndex >= 0)
        {
            int nextQueued = queuedCameraIndex;
            queuedCameraIndex = -1;
            transitionCoroutine = StartCoroutine(TransitionRoutine(nextQueued));
        }
        else
        {
            SetState(trackingEnabled ? CameraSwitcherState.Tracking : CameraSwitcherState.Idle);
            transitionCoroutine = null;
        }
    }

    private void SnapToCamera(int index)
    {
        if (cameras == null || index < 0 || index >= cameras.Length)
            return;

        currentCameraIndex = index;
        if (activeRenderCamera != null)
        {
            activeRenderCamera.transform.position = cctvRestPositions[index];
            activeRenderCamera.transform.rotation = cctvRestRotations[index];
            activeRenderCamera.fieldOfView = cctvFOVs[index];
            activeRenderCamera.nearClipPlane = cctvNearClips[index];
            activeRenderCamera.farClipPlane = cctvFarClips[index];
        }

        SetState(trackingEnabled ? CameraSwitcherState.Tracking : CameraSwitcherState.Idle);
        OnCameraChanged?.Invoke(currentCameraIndex);
        SyncListenerToCurrentCamera();
    }

    private void SetState(CameraSwitcherState newState)
    {
        if (currentState == newState) return;
        currentState = newState;
        OnStateChanged?.Invoke(currentState);
    }

    private void UpdateTracking()
    {
        if (!trackingEnabled || activeRenderCamera == null || cameras == null || cameras.Length == 0)
            return;

        Vector3 restPos = cctvRestPositions[currentCameraIndex];
        Quaternion restRot = cctvRestRotations[currentCameraIndex];

        Transform runner = FindRunnerTransform();
        bool satisfiesConditions = false;

        if (runner != null)
        {
            Vector3 runnerAimPos = runner.position + Vector3.up * 1.0f;
            Vector3 toRunner = runnerAimPos - restPos;
            float distance = toRunner.magnitude;

            if (distance <= trackingDistance)
            {
                Vector3 dirToRunner = toRunner / Mathf.Max(0.001f, distance);
                float angle = Vector3.Angle(restRot * Vector3.forward, dirToRunner);

                if (angle <= trackingDetectionAngle)
                {
                    if (requireLineOfSight)
                    {
                        if (Time.time - lastLOSTime >= LOS_CHECK_INTERVAL)
                        {
                            lastLOSTime = Time.time;
                            lastLOSResult = !Physics.Raycast(restPos, dirToRunner, distance, occludingLayers, QueryTriggerInteraction.Ignore);
                        }
                        satisfiesConditions = lastLOSResult;
                    }
                    else
                    {
                        satisfiesConditions = true;
                    }
                }
            }
        }

        if (satisfiesConditions)
        {
            trackingConditionTimer += Time.deltaTime;
            if (trackingConditionTimer >= trackingStartDelay)
            {
                isActivelyTracking = true;
            }
        }
        else
        {
            trackingConditionTimer = 0f;
            isActivelyTracking = false;
        }

        if (isActivelyTracking && runner != null)
        {
            Vector3 runnerAimPos = runner.position + Vector3.up * 1.0f;
            Vector3 toRunner = runnerAimPos - restPos;
            Quaternion desiredLookRot = Quaternion.LookRotation(toRunner, Vector3.up);

            Quaternion localOffset = Quaternion.Inverse(restRot) * desiredLookRot;
            Vector3 euler = localOffset.eulerAngles;

            float pitch = Mathf.DeltaAngle(0f, euler.x);
            float yaw = Mathf.DeltaAngle(0f, euler.y);

            pitch = Mathf.Clamp(pitch, -verticalRotationLimit, verticalRotationLimit);
            yaw = Mathf.Clamp(yaw, -horizontalRotationLimit, horizontalRotationLimit);

            Quaternion clampedRot = restRot * Quaternion.Euler(pitch, yaw, 0f);
            activeRenderCamera.transform.rotation = Quaternion.Slerp(activeRenderCamera.transform.rotation, clampedRot, trackingSpeed * Time.deltaTime);
        }
        else
        {
            activeRenderCamera.transform.rotation = Quaternion.Slerp(activeRenderCamera.transform.rotation, restRot, returnSpeed * Time.deltaTime);
        }

        activeRenderCamera.transform.position = restPos;
    }

    public void FindRunner(bool ignoreCooldown = false)
    {
        if (!ignoreCooldown && Time.time - lastFindTime < findCooldown)
            return;

        if (cameras == null || cameras.Length == 0)
            return;

        Transform runner = FindRunnerTransform();
        if (runner == null)
            return;

        lastFindTime = Time.time;
        Vector3 runnerAimPos = runner.position + Vector3.up * 1.0f;
        FocusOnPositionInternal(runnerAimPos);
    }

    public void FocusOnPosition(Vector3 targetPosition)
    {
        if (cameras == null || cameras.Length == 0)
            return;

        lastFindTime = Time.time;
        Vector3 aimPos = targetPosition + Vector3.up * 1.0f;
        FocusOnPositionInternal(aimPos);
    }

    private void FocusOnPositionInternal(Vector3 aimPos)
    {
        float bestScore = -10000f;
        int bestIndex = currentCameraIndex;
        bool bestHasLOS = false;

        for (int i = 0; i < cameras.Length; i++)
        {
            if (cameras[i] == null) continue;

            Vector3 camPos = cctvRestPositions[i];
            Quaternion camRot = cctvRestRotations[i];
            Vector3 toTarget = aimPos - camPos;
            float distance = toTarget.magnitude;

            if (distance > maxSearchDistance)
                continue;

            Vector3 dirToTarget = toTarget / Mathf.Max(0.001f, distance);
            float forwardDot = Vector3.Dot(camRot * Vector3.forward, dirToTarget);
            if (forwardDot <= 0.1f)
                continue;

            float angle = Vector3.Angle(camRot * Vector3.forward, dirToTarget);
            if (angle >= 80f)
                continue;

            Vector3 vp = cameras[i].WorldToViewportPoint(aimPos);
            bool inFrustum = (vp.z > 0.1f && vp.x >= 0f && vp.x <= 1.0f && vp.y >= 0f && vp.y <= 1.0f);

            bool hasLOS = !Physics.Raycast(camPos, dirToTarget, distance, occludingLayers, QueryTriggerInteraction.Ignore);

            float fovHalf = (cctvFOVs[i] > 0 ? cctvFOVs[i] : 60f) * 0.5f;
            float clampedDist = Mathf.Min(distance, maxSearchDistance);
            float normDist = Mathf.Clamp01(clampedDist / maxSearchDistance);
            float normOffset = Mathf.Clamp01(angle / fovHalf);

            float baseScore;
            if (inFrustum && hasLOS)
            {
                baseScore = 1000f;
            }
            else if (inFrustum)
            {
                baseScore = 500f;
            }
            else if (hasLOS && angle < fovHalf * 1.5f)
            {
                baseScore = 250f;
            }
            else
            {
                baseScore = 50f;
            }

            float score = baseScore + (1f - normDist) * 100f + (1f - normOffset) * 50f;

            if (score > bestScore)
            {
                bestScore = score;
                bestIndex = i;
                bestHasLOS = hasLOS;
            }
        }

        OnSearchingStatusChanged?.Invoke(!bestHasLOS);
        SwitchToCamera(bestIndex);
    }

    private float lastRunnerSearchTime = 0f;

    public Transform FindRunnerTransform()
    {
        if (cachedRunnerTransform != null && cachedRunnerTransform.gameObject.activeInHierarchy)
        {
            return cachedRunnerTransform;
        }

        if (Time.time - lastRunnerSearchTime < 0.25f)
        {
            return cachedRunnerTransform;
        }

        lastRunnerSearchTime = Time.time;
        NetworkPlayerRole[] allRoles = FindObjectsByType<NetworkPlayerRole>(FindObjectsSortMode.None);
        for (int i = 0; i < allRoles.Length; i++)
        {
            if (allRoles[i] != null && allRoles[i].IsRunner())
            {
                cachedRunnerTransform = allRoles[i].transform;
                return cachedRunnerTransform;
            }
        }

        return null;
    }

    public Vector3 GetCCTVRestPosition(int index)
    {
        if (cctvRestPositions != null && index >= 0 && index < cctvRestPositions.Length)
            return cctvRestPositions[index];
        if (cameras != null && index >= 0 && index < cameras.Length && cameras[index] != null)
            return cameras[index].transform.position;
        return transform.position;
    }

    private void DisableAllCameras()
    {
        if (activeRenderCamera != null)
        {
            activeRenderCamera.gameObject.SetActive(false);
        }

        if (cameras == null)
            return;

        foreach (Camera camera in cameras)
        {
            if (camera != null)
            {
                camera.enabled = false;
                camera.gameObject.SetActive(false);
            }
        }
    }

    private NetworkPlayerRole FindLocalPlayerRole()
    {
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.LocalClient != null && NetworkManager.Singleton.LocalClient.PlayerObject != null)
        {
            NetworkPlayerRole role = NetworkManager.Singleton.LocalClient.PlayerObject.GetComponent<NetworkPlayerRole>();
            if (role != null) return role;
        }

        NetworkPlayerRole[] roles = FindObjectsByType<NetworkPlayerRole>(FindObjectsSortMode.None);
        foreach (var r in roles)
        {
            if (r.IsOwner) return r;
        }
        return null;
    }
}
