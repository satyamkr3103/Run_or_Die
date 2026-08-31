using System.Collections;
using UnityEngine;
using Unity.Netcode;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
[AddComponentMenu("Gameplay/Water Rescue Manager")]
public class WaterRescueManager : NetworkBehaviour
{
    public static WaterRescueManager Instance { get; private set; }

    [Header("Scene Management")]
    [Tooltip("If true, loads WaterRescueScene additively via NetworkSceneManager. If false, uses in-scene RescueArea / camera.")]
    [SerializeField] private bool useAdditiveSceneLoading = false;
    [SerializeField] private string waterRescueSceneName = "WaterRescueScene";

    [Header("Timing (Seconds)")]
    [SerializeField] private float fallingDuration = 0.8f;
    [SerializeField] private float drowningDuration = 0.4f;
    [SerializeField] private float contestDuration = 5.0f;
    [SerializeField] private float laboonRescueDuration = 2.5f;
    [SerializeField] private float returnDelay = 1.0f;
    [SerializeField] private float landingGracePeriod = 3.0f;

    [Header("Laboon Uses")]
    [SerializeField] private int maxLaboonRescues = 3;

    [Header("Ground Recovery Settings (Mountain Platforms)")]
    [Tooltip("Maximum horizontal search radius to find mountain platforms around fall point.")]
    [SerializeField] private float groundSearchRadius = 50f;
    [Tooltip("Height above water/terrain to cast raycasts down towards mountain platforms.")]
    [SerializeField] private float groundSearchHeight = 100f;
    [Tooltip("Minimum height above water level for a platform to be considered safe.")]
    [SerializeField] private float minPlatformHeightAboveWater = 1.5f;
    [Tooltip("Minimum surface flatness (normal.y) to be considered a walkable mountain platform.")]
    [SerializeField] private float minWalkableSlope = 0.55f;
    [SerializeField] private LayerMask groundLayerMask = ~0;
    [Tooltip("Height above the nearest safe ground at which the Runner is spawned when winning the rescue contest.")]
    [SerializeField] private float runnerWinSpawnHeight = 8.0f;

    [Header("Airborne Drop & Mid-Air Controls")]
    [Tooltip("Whether to restore runner controls (movement, grapple, camera) in mid-air while falling from the sky after rescue.")]
    [SerializeField] private bool unlockControlsWhileFalling = true;
    [Tooltip("Delay in seconds after teleporting to the sky before unlocking mid-air controls (allows physics/camera to settle).")]
    [SerializeField] private float airControlUnlockDelay = 0.35f;

    [Header("References")]
    [SerializeField] private Camera waterRescueCamera;
    [SerializeField] private Transform fallbackSpawnPoint;
    [SerializeField] private GameObject laboonPrefab;
    [SerializeField] private UnderwaterVisualController underwaterVisualController;

    public enum RescueCameraMode
    {
        PositionAndLookAtRunner,
        LookAtRunnerOnly
    }

    [Header("Rescue Camera Targeting")]
    [Tooltip("How WaterRescueCamera should target the Runner.")]
    [SerializeField] private RescueCameraMode cameraTargetMode = RescueCameraMode.PositionAndLookAtRunner;

    [Tooltip("Offset relative to the Runner where WaterRescueCamera should position itself (elevated slightly above Luffy).")]
    [SerializeField] private Vector3 rescueCameraOffset = new Vector3(0f, 3.2f, 4.0f);

    [Tooltip("Offset on the Runner where the camera should look (e.g. chest / torso level).")]
    [SerializeField] private Vector3 rescueCameraLookOffset = new Vector3(0f, 1.0f, 0f);

    [Tooltip("If true, offset rotates with the Runner (e.g. in front of Runner). If false, offset is in world space.")]
    [SerializeField] private bool useRunnerRelativeOffset = true;

    [Tooltip("Smooth tracking speed of the rescue camera.")]
    [SerializeField] private float rescueCameraSmoothSpeed = 10f;

    private Coroutine cameraTargetCoroutine;

    [Header("Network State")]
    private readonly NetworkVariable<WaterRescueState> currentState =
        new NetworkVariable<WaterRescueState>(
            WaterRescueState.None,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private readonly NetworkVariable<bool> isRescueActive =
        new NetworkVariable<bool>(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private readonly NetworkVariable<int> remainingLaboonRescues =
        new NetworkVariable<int>(
            3,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    [Header("Contest Dynamic Red Vignette")]
    private readonly NetworkVariable<float> drowningVignetteProgress =
        new NetworkVariable<float>(
            0f,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private WaterFallData currentFallData;
    private Coroutine serverSequenceCoroutine;
    private GameTimer gameTimer;

    [Header("Anti-Cheat / Contest Validation")]
    [Tooltip("Minimum seconds required between taps to filter out hardware macros / autoclickers (0.035s ~ 28 taps/sec).")]
    [SerializeField] private float minTapInterval = 0.035f;

    private int runnerTapCount = 0;
    private int saboteurTapCount = 0;
    private float lastRunnerTapTime = 0f;
    private float lastSaboteurTapTime = 0f;

    private readonly System.Collections.Generic.List<Camera> cachedDisabledCameras =
        new System.Collections.Generic.List<Camera>();
    private GameObject cachedRunnerHUD;
    private GameObject cachedSaboteurHUD;
    private bool isTrackingRescueCamera = false;
    private Transform trackingRunnerTransform;
    private Vector3 cameraVelocity = Vector3.zero;

    public bool IsRescueActive => isRescueActive.Value;
    public WaterRescueState CurrentState => currentState.Value;
    public int RemainingLaboonRescues => remainingLaboonRescues.Value;
    public float DrowningVignetteProgress => drowningVignetteProgress.Value;
    public WaterFallData CurrentFallData => currentFallData;
    public float ContestDuration => contestDuration;
    public int RunnerTapCount => runnerTapCount;
    public int SaboteurTapCount => saboteurTapCount;
    public Camera WaterRescueCamera => waterRescueCamera;
    public Camera GetRescueCamera() => waterRescueCamera;

    public event System.Action<float> OnDrowningVignetteProgressChanged;

    public event System.Action<WaterRescueState> OnRescueStateChanged;
    public event System.Action<WaterFallData> OnRescueStarted;
    public event System.Action OnRescueEnded;
    public event System.Action<int> OnLaboonRescuesChanged;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        UniqueEventSystem.DeduplicateAll();
    }

    private void OnEnable()
    {
        UniqueEventSystem.DeduplicateAll();
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        UniqueEventSystem.DeduplicateAll();

        if (scene.name == waterRescueSceneName)
        {
            ConfigureRescueSceneColliders(scene);

            Camera rescueCam = FindRescueCameraInScene(scene);
            if (rescueCam != null)
            {
                waterRescueCamera = rescueCam;
                AudioListenerManager.Instance.ConfigureRescueSceneCamera(rescueCam, isRescueActive.Value);
            }

            if (underwaterVisualController == null)
            {
                underwaterVisualController = FindFirstObjectByType<UnderwaterVisualController>();
            }

            if (isRescueActive.Value || currentState.Value != WaterRescueState.None)
            {
                EnableRescuePresentation(true);

                if (IsServer && currentFallData.runnerNetworkObjectId != 0)
                {
                    PositionRunnerInRescueScene(currentFallData.runnerNetworkObjectId);
                }
            }
        }
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        gameTimer = FindFirstObjectByType<GameTimer>();

        currentState.OnValueChanged += HandleStateChanged;
        isRescueActive.OnValueChanged += HandleActiveChanged;
        remainingLaboonRescues.OnValueChanged += HandleLaboonRescuesChanged;
        drowningVignetteProgress.OnValueChanged += HandleVignetteProgressChanged;

        if (IsServer)
        {
            currentState.Value = WaterRescueState.None;
            isRescueActive.Value = false;
            remainingLaboonRescues.Value = maxLaboonRescues;
            drowningVignetteProgress.Value = 0f;
        }
    }

    public override void OnNetworkDespawn()
    {
        currentState.OnValueChanged -= HandleStateChanged;
        isRescueActive.OnValueChanged -= HandleActiveChanged;
        remainingLaboonRescues.OnValueChanged -= HandleLaboonRescuesChanged;
        drowningVignetteProgress.OnValueChanged -= HandleVignetteProgressChanged;

        base.OnNetworkDespawn();
    }

    private void HandleVignetteProgressChanged(float oldVal, float newVal)
    {
        OnDrowningVignetteProgressChanged?.Invoke(newVal);
    }

    private void HandleStateChanged(WaterRescueState previousState, WaterRescueState newState)
    {
        OnRescueStateChanged?.Invoke(newState);

        if (newState == WaterRescueState.Contest)
        {
            GameAudio.StartHeartbeatLoop();
        }
        else if (previousState == WaterRescueState.Contest)
        {
            GameAudio.StopHeartbeatLoop();
        }

        if (newState == WaterRescueState.ReturningToGame)
        {
            GameAudio.StartSkyLaunchWind();
        }

        if (newState == WaterRescueState.Falling)
        {
            EnableRescuePresentation(true);
        }
        else if (newState == WaterRescueState.ReturningToGame || newState == WaterRescueState.Complete || newState == WaterRescueState.None)
        {
            EnableRescuePresentation(false);
        }
    }

    private void HandleActiveChanged(bool previousVal, bool newVal)
    {
        if (!newVal)
        {
            EnableRescuePresentation(false);
            OnRescueEnded?.Invoke();
        }
    }

    private void HandleLaboonRescuesChanged(int previousVal, int newVal)
    {
        OnLaboonRescuesChanged?.Invoke(newVal);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void RequestRescueServerRpc(Vector3 fallPosition, ulong runnerNetworkObjectId)
    {
        StartRescueServer(fallPosition, runnerNetworkObjectId);
    }

    public void StartRescueServer(Vector3 fallPosition, ulong runnerNetworkObjectId)
    {
        if (!IsServer)
            return;

        if (isRescueActive.Value)
            return;

        if (GameManager.Instance != null && !GameManager.Instance.IsPlaying())
            return;

        isRescueActive.Value = true;

        if (useAdditiveSceneLoading && !string.IsNullOrEmpty(waterRescueSceneName))
        {
            LoadRescueSceneServer();
        }

        Vector3 safeGround = FindNearestSafeGround(fallPosition);

        Transform spawnPoint = fallbackSpawnPoint != null
            ? fallbackSpawnPoint
            : (GameManager.Instance != null ? GameManager.Instance.GetRunnerSpawnPoint() : null);

        Vector3 spawnPos = spawnPoint != null ? spawnPoint.position : Vector3.zero;

        currentFallData = new WaterFallData
        {
            fallPosition = fallPosition,
            fallTime = Time.time,
            savedRemainingTime = (gameTimer != null) ? gameTimer.GetRemainingTime() : 0f,
            runnerSpawnPosition = spawnPos,
            nearestSafeGround = safeGround,
            runnerNetworkObjectId = runnerNetworkObjectId
        };

        if (gameTimer != null)
        {
            gameTimer.StopTimer();
        }

        SetRunnerLockRpc(runnerNetworkObjectId, true);

        if (!useAdditiveSceneLoading || string.IsNullOrEmpty(waterRescueSceneName))
        {
            PositionRunnerInRescueScene(runnerNetworkObjectId);
        }

        NotifyRescueStartedRpc(currentFallData);

        if (serverSequenceCoroutine != null)
        {
            StopCoroutine(serverSequenceCoroutine);
        }

        serverSequenceCoroutine = StartCoroutine(ServerRescueSequenceCoroutine());

        Debug.Log($"[WaterRescueManager] Rescue sequence started at {fallPosition}. Remaining Laboons: {remainingLaboonRescues.Value}");
    }

    [Rpc(SendTo.Everyone)]
    private void NotifyRescueStartedRpc(WaterFallData fallData)
    {
        currentFallData = fallData;
        OnRescueStarted?.Invoke(fallData);
    }

    [Rpc(SendTo.Everyone)]
    public void SetRunnerLockRpc(ulong runnerNetworkObjectId, bool locked)
    {
        if (NetworkManager.Singleton != null &&
            NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(runnerNetworkObjectId, out NetworkObject netObj))
        {
            RunnerMovement movement = netObj.GetComponent<RunnerMovement>();
            if (movement != null)
            {
                movement.SetRescueLock(locked);
            }
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void SubmitContestTapServerRpc(RpcParams rpcParams = default)
    {
        if (!IsServer || currentState.Value != WaterRescueState.Contest)
            return;

        ulong senderClientId = rpcParams.Receive.SenderClientId;
        float now = Time.time;

        if (IsClientRunner(senderClientId))
        {
            if (now - lastRunnerTapTime >= minTapInterval)
            {
                lastRunnerTapTime = now;
                runnerTapCount++;

                drowningVignetteProgress.Value = Mathf.Clamp(drowningVignetteProgress.Value - 0.045f, 0.04f, 0.98f);
            }
        }
        else if (IsClientSaboteur(senderClientId))
        {
            if (now - lastSaboteurTapTime >= minTapInterval)
            {
                lastSaboteurTapTime = now;
                saboteurTapCount++;

                drowningVignetteProgress.Value = Mathf.Clamp(drowningVignetteProgress.Value + 0.045f, 0.04f, 0.98f);
            }
        }
    }

    private bool IsClientRunner(ulong clientId)
    {
        if (NetworkManager.Singleton == null)
            return false;

        if (NetworkManager.Singleton.ConnectedClients.TryGetValue(clientId, out var client))
        {
            if (client.PlayerObject != null)
            {
                NetworkPlayerRole role = client.PlayerObject.GetComponent<NetworkPlayerRole>();
                if (role != null) return role.IsRunner();
            }
        }

        return clientId == NetworkManager.ServerClientId;
    }

    private bool IsClientSaboteur(ulong clientId)
    {
        if (NetworkManager.Singleton == null)
            return false;

        if (NetworkManager.Singleton.ConnectedClients.TryGetValue(clientId, out var client))
        {
            if (client.PlayerObject != null)
            {
                NetworkPlayerRole role = client.PlayerObject.GetComponent<NetworkPlayerRole>();
                if (role != null) return role.IsSaboteur();
            }
        }

        return clientId != NetworkManager.ServerClientId;
    }

    private IEnumerator ServerRescueSequenceCoroutine()
    {
        currentState.Value = WaterRescueState.Falling;
        drowningVignetteProgress.Value = 0.20f;
        yield return new WaitForSeconds(fallingDuration);

        if (GameManager.Instance != null && !GameManager.Instance.IsPlaying())
            yield break;

        currentState.Value = WaterRescueState.Drowning;
        drowningVignetteProgress.Value = 0.45f;
        yield return new WaitForSeconds(drowningDuration);

        if (GameManager.Instance != null && !GameManager.Instance.IsPlaying())
            yield break;

        if (remainingLaboonRescues.Value > 0)
        {
            runnerTapCount = 0;
            saboteurTapCount = 0;
            lastRunnerTapTime = 0f;
            lastSaboteurTapTime = 0f;

            currentState.Value = WaterRescueState.Contest;
            drowningVignetteProgress.Value = 0.50f;

            float contestElapsed = 0f;
            while (contestElapsed < contestDuration)
            {
                contestElapsed += Time.deltaTime;

                drowningVignetteProgress.Value = Mathf.Clamp(drowningVignetteProgress.Value + 0.035f * Time.deltaTime, 0.04f, 0.98f);
                yield return null;
            }

            if (GameManager.Instance != null && !GameManager.Instance.IsPlaying())
                yield break;

            EvaluateContestWinnerServer();
        }
        else
        {
            Debug.Log("[WaterRescueManager] Runner has 0 Laboons remaining. Saboteur automatically wins!");
            drowningVignetteProgress.Value = 1.0f;
            currentState.Value = WaterRescueState.SaboteurWinning;
            yield return new WaitForSeconds(1.0f);
            StartCoroutine(ExecuteSaboteurWinSequence());
        }
    }

    public void ResolveContestWinner(bool runnerWon)
    {
        if (!IsServer)
            return;

        if (runnerWon && remainingLaboonRescues.Value > 0)
        {
            drowningVignetteProgress.Value = 0.0f;
            remainingLaboonRescues.Value--;
            currentState.Value = WaterRescueState.RunnerWinning;
            StartCoroutine(ExecuteRunnerWinSequence());
        }
        else
        {
            drowningVignetteProgress.Value = 1.0f;
            currentState.Value = WaterRescueState.SaboteurWinning;
            StartCoroutine(ExecuteSaboteurWinSequence());
        }
    }

    public event System.Action<int, int, bool> OnContestResult;

    private void EvaluateContestWinnerServer()
    {
        if (!IsServer || currentState.Value != WaterRescueState.Contest)
            return;

        bool runnerWon = runnerTapCount > saboteurTapCount;

        Debug.Log($"[WaterRescueManager] Contest Ended! Runner: {runnerTapCount} vs Saboteur: {saboteurTapCount} => {(runnerWon ? "Runner Won" : "Saboteur Won")}");

        NotifyContestResultRpc(runnerTapCount, saboteurTapCount, runnerWon);

        ResolveContestWinner(runnerWon);
    }

    [Rpc(SendTo.Everyone)]
    private void NotifyContestResultRpc(int runnerCount, int saboteurCount, bool runnerWon)
    {
        OnContestResult?.Invoke(runnerCount, saboteurCount, runnerWon);
    }

    private IEnumerator ExecuteRunnerWinSequence()
    {
        PlayLaboonRescueRpc(currentFallData.fallPosition);

        currentState.Value = WaterRescueState.LaboonRescue;
        yield return new WaitForSeconds(laboonRescueDuration);

        currentState.Value = WaterRescueState.ReturningToGame;
        yield return new WaitForSeconds(returnDelay);

        TeleportRunnerRpc(currentFallData.runnerNetworkObjectId, currentFallData.nearestSafeGround + Vector3.up * runnerWinSpawnHeight);

        currentState.Value = WaterRescueState.Complete;

        if (unlockControlsWhileFalling)
        {
            yield return new WaitForSeconds(airControlUnlockDelay);
            SetRunnerLockRpc(currentFallData.runnerNetworkObjectId, false);
            CompleteRescueServer(unlockImmediately: true);
        }
        else
        {
            yield return new WaitForSeconds(0.5f);
            CompleteRescueServer(unlockImmediately: false);
        }
    }

    [Rpc(SendTo.Everyone)]
    private void PlayLaboonRescueRpc(Vector3 fallPosition)
    {
        if (underwaterVisualController != null) underwaterVisualController.PrepareForLaboon();
        else UnderwaterVisualController.Instance?.PrepareForLaboon();

        LaboonRescueVisual.PlayRescueAnimation(fallPosition, laboonPrefab);
    }

    private IEnumerator ExecuteSaboteurWinSequence()
    {
        currentState.Value = WaterRescueState.ReturningToGame;
        yield return new WaitForSeconds(returnDelay);

        TeleportRunnerRpc(currentFallData.runnerNetworkObjectId, currentFallData.runnerSpawnPosition + Vector3.up * 0.5f);

        currentState.Value = WaterRescueState.Complete;
        yield return new WaitForSeconds(0.5f);

        CompleteRescueServer(unlockImmediately: true);
    }

    [Rpc(SendTo.Everyone)]
    private void TeleportRunnerRpc(ulong runnerNetworkObjectId, Vector3 targetPosition)
    {
        if (NetworkManager.Singleton != null &&
            NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(runnerNetworkObjectId, out NetworkObject netObj))
        {
            var netTransform = netObj.GetComponent<Unity.Netcode.Components.NetworkTransform>();
            if (netTransform != null)
            {
                netTransform.Teleport(targetPosition, netObj.transform.rotation, netObj.transform.localScale);
            }
            else
            {
                netObj.transform.position = targetPosition;
            }

            Rigidbody rb = netObj.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.position = targetPosition;
                if (!rb.isKinematic)
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
            }

            if (netObj.IsOwner)
            {
                RunnerMovement movement = netObj.GetComponent<RunnerMovement>();
                if (movement != null)
                {
                    StartCoroutine(WaitForRunnerLanding(movement));
                }
            }
        }
    }

    private IEnumerator WaitForRunnerLanding(RunnerMovement movement)
    {
        if (movement == null)
            yield break;

        if (unlockControlsWhileFalling)
        {
            yield return new WaitForSeconds(airControlUnlockDelay);
            if (movement != null)
            {
                movement.SetRescueLock(false);
            }
            yield break;
        }

        yield return new WaitForSeconds(0.2f);
        float elapsed = 0.2f;

        while (elapsed < landingGracePeriod)
        {
            if (movement == null)
                yield break;

            if (movement.IsGrounded())
            {
                GameAudio.StopSkyLaunchWind();
                CameraShake.ShakeLanding();
                GameAudio.PlayLanding(movement.transform.position, isHeavy: true);
                movement.SetRescueLock(false);
                yield break;
            }

            elapsed += Time.deltaTime;
            yield return null;
        }

        GameAudio.StopSkyLaunchWind();
        if (movement != null)
        {
            movement.SetRescueLock(false);
        }
    }

    public void CompleteRescueServer(bool unlockImmediately = false)
    {
        if (!IsServer)
            return;

        if (unlockImmediately)
        {
            SetRunnerLockRpc(currentFallData.runnerNetworkObjectId, false);
        }

        isRescueActive.Value = false;
        currentState.Value = WaterRescueState.None;

        if (gameTimer != null && GameManager.Instance != null && GameManager.Instance.IsPlaying())
        {
            gameTimer.StartTimer();
        }

        UnloadRescueSceneServer();

        Debug.Log("[WaterRescueManager] Sequence finalized. Game timer resumed.");
    }

    private void LoadRescueSceneServer()
    {
        Scene rescueScene = SceneManager.GetSceneByName(waterRescueSceneName);
        if (!rescueScene.isLoaded)
        {
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.SceneManager != null)
            {
                NetworkManager.Singleton.SceneManager.LoadScene(waterRescueSceneName, LoadSceneMode.Additive);
            }
            else
            {
                SceneManager.LoadSceneAsync(waterRescueSceneName, LoadSceneMode.Additive);
            }
        }
    }

    private void UnloadRescueSceneServer()
    {
        if (!useAdditiveSceneLoading || string.IsNullOrEmpty(waterRescueSceneName))
            return;

        RestoreGameplayCamerasRpc();

        Scene rescueScene = SceneManager.GetSceneByName(waterRescueSceneName);
        if (rescueScene.isLoaded)
        {
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.SceneManager != null)
            {
                NetworkManager.Singleton.SceneManager.UnloadScene(rescueScene);
            }
            else
            {
                SceneManager.UnloadSceneAsync(rescueScene);
            }
        }
    }

    [Rpc(SendTo.Everyone)]
    private void RestoreGameplayCamerasRpc()
    {
        EnableRescuePresentation(false);
    }

    private void EnableRescuePresentation(bool enable)
    {
        if (waterRescueCamera == null)
        {
            waterRescueCamera = FindRescueCamera();
        }

        if (cachedRunnerHUD == null)
        {
            RunnerHUD rHud = FindFirstObjectByType<RunnerHUD>(FindObjectsInactive.Include);
            if (rHud != null) cachedRunnerHUD = rHud.gameObject;
        }

        if (cachedSaboteurHUD == null)
        {
            SaboteurHUD sHud = FindFirstObjectByType<SaboteurHUD>(FindObjectsInactive.Include);
            if (sHud != null) cachedSaboteurHUD = sHud.gameObject;
        }

        if (enable)
        {
            if (waterRescueCamera == null)
            {
                waterRescueCamera = FindRescueCamera();
            }

            if (waterRescueCamera != null)
            {
                if (cachedDisabledCameras.Count == 0)
                {
                    Camera[] allCameras = FindObjectsByType<Camera>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                    foreach (Camera cam in allCameras)
                    {
                        if (cam != waterRescueCamera && cam.enabled)
                        {
                            cam.enabled = false;
                            cachedDisabledCameras.Add(cam);
                        }
                    }
                }

                waterRescueCamera.gameObject.SetActive(true);
                waterRescueCamera.enabled = true;
                waterRescueCamera.depth = 100f;

                StartRescueCameraTracking();

                AudioListenerManager.Instance.SetRescueMode(true, waterRescueCamera);
                GameAudio.StartUnderwaterAmbience();

                if (underwaterVisualController == null) underwaterVisualController = UnderwaterVisualController.Instance ?? FindFirstObjectByType<UnderwaterVisualController>();
                if (underwaterVisualController != null) underwaterVisualController.EnterUnderwater();

                if (cachedRunnerHUD != null) cachedRunnerHUD.SetActive(false);
                if (cachedSaboteurHUD != null) cachedSaboteurHUD.SetActive(false);
            }
        }
        else
        {
            StopRescueCameraTracking();

            if (underwaterVisualController == null) underwaterVisualController = UnderwaterVisualController.Instance ?? FindFirstObjectByType<UnderwaterVisualController>();
            if (underwaterVisualController != null) underwaterVisualController.ExitUnderwater();

            AudioListenerManager.Instance.SetRescueMode(false, null);
            GameAudio.StopUnderwaterAmbience();
            GameAudio.StopHeartbeatLoop();
            GameAudio.StopSkyLaunchWind();

            if (waterRescueCamera != null)
            {
                waterRescueCamera.enabled = false;
            }

            bool restoredAny = false;
            foreach (Camera cam in cachedDisabledCameras)
            {
                if (cam != null)
                {
                    cam.enabled = true;
                    restoredAny = true;
                }
            }
            cachedDisabledCameras.Clear();

            if (!restoredAny)
            {
                Camera fallbackCam = Camera.main;
                if (fallbackCam != null && fallbackCam != waterRescueCamera)
                {
                    fallbackCam.enabled = true;
                }
                else
                {
                    Camera[] anyCams = FindObjectsByType<Camera>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                    foreach (Camera c in anyCams)
                    {
                        if (c != waterRescueCamera)
                        {
                            c.enabled = true;
                            break;
                        }
                    }
                }
            }

            RestoreLocalHUD();
        }
    }

    private Camera FindRescueCamera()
    {
        if (!string.IsNullOrEmpty(waterRescueSceneName))
        {
            Scene rescueScene = SceneManager.GetSceneByName(waterRescueSceneName);
            if (rescueScene.isLoaded)
            {
                Camera camInScene = FindRescueCameraInScene(rescueScene);
                if (camInScene != null) return camInScene;
            }
        }

        Camera[] cams = FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (Camera cam in cams)
        {
            if (cam.gameObject.name.Contains("Rescue") || cam.gameObject.name.Contains("WaterRescue"))
            {
                return cam;
            }
        }
        return null;
    }

    private Camera FindRescueCameraInScene(Scene scene)
    {
        GameObject[] roots = scene.GetRootGameObjects();
        foreach (GameObject root in roots)
        {
            Camera[] cams = root.GetComponentsInChildren<Camera>(true);
            foreach (Camera cam in cams)
            {
                if (cam.gameObject.name.Contains("Rescue") || cam.gameObject.name.Contains("WaterRescue"))
                {
                    return cam;
                }
            }
        }
        return null;
    }

    private void RestoreLocalHUD()
    {
        NetworkPlayerRole localRole = FindLocalPlayerRole();
        if (localRole == null) return;

        if (localRole.IsRunner() && cachedRunnerHUD != null)
        {
            cachedRunnerHUD.SetActive(true);
        }
        else if (localRole.IsSaboteur() && cachedSaboteurHUD != null)
        {
            cachedSaboteurHUD.SetActive(true);
        }
    }

    private NetworkPlayerRole FindLocalPlayerRole()
    {
        NetworkPlayerRole[] roles = FindObjectsByType<NetworkPlayerRole>(FindObjectsSortMode.None);
        foreach (var r in roles)
        {
            if (r.IsOwner) return r;
        }
        return null;
    }

    public Vector3 FindNearestSafeGround(Vector3 fallPosition)
    {
        if (NearestGroundFinder.Instance != null)
        {
            return NearestGroundFinder.Instance.FindNearestSafeGround(fallPosition, fallPosition.y, fallbackSpawnPoint);
        }

        return FindMountainPlatformOnTerrain(fallPosition, fallPosition.y, fallbackSpawnPoint);
    }

    public Vector3 FindMountainPlatformOnTerrain(Vector3 fallPosition, float waterLevelY, Transform fallbackPoint)
    {
        float bestDistSqr = float.MaxValue;
        Vector3 bestPlatformPoint = Vector3.zero;
        bool foundPlatform = false;

        GroundSurface[] groundSurfaces = FindObjectsByType<GroundSurface>(FindObjectsSortMode.None);
        foreach (GroundSurface gs in groundSurfaces)
        {
            if (gs == null) continue;

            if (gs.GetComponent<Terrain>() != null) continue;

            Collider[] colliders = gs.GetComponentsInChildren<Collider>();
            foreach (Collider col in colliders)
            {
                if (col == null || col.isTrigger) continue;

                Vector3 closest = GetSafeClosestPoint(col, fallPosition);

                if (closest.y <= waterLevelY + minPlatformHeightAboveWater) continue;

                float castY = Mathf.Max(closest.y + 10f, col.bounds.max.y + 5f);
                Vector3 rayStart = new Vector3(closest.x, castY, closest.z);
                float rayDist = castY - (waterLevelY - 1f);

                if (Physics.Raycast(rayStart, Vector3.down, out RaycastHit hit, rayDist, groundLayerMask, QueryTriggerInteraction.Ignore))
                {
                    if (hit.point.y > waterLevelY + minPlatformHeightAboveWater &&
                        (hit.normal.y >= minWalkableSlope || hit.collider.GetComponentInParent<GroundSurface>() != null))
                    {
                        if (HasCharacterClearance(hit.point))
                        {
                            float horizDistSqr = (hit.point.x - fallPosition.x) * (hit.point.x - fallPosition.x) +
                                                 (hit.point.z - fallPosition.z) * (hit.point.z - fallPosition.z);

                            if (horizDistSqr <= groundSearchRadius * groundSearchRadius && horizDistSqr < bestDistSqr)
                            {
                                bestDistSqr = horizDistSqr;
                                bestPlatformPoint = hit.point;
                                foundPlatform = true;
                            }
                        }
                    }
                }
            }
        }

        if (foundPlatform)
        {
            return bestPlatformPoint;
        }

        Terrain terrain = Terrain.activeTerrain ?? FindFirstObjectByType<Terrain>();
        Vector3 terrainPos = terrain != null ? terrain.transform.position : Vector3.zero;
        Vector3 terrainSize = terrain != null ? terrain.terrainData.size : new Vector3(500f, 150f, 500f);
        float castStartY = terrain != null ? (terrainPos.y + terrainSize.y + 10f) : (fallPosition.y + groundSearchHeight);
        float castDistance = castStartY - (waterLevelY - 2.0f);

        int ringCount = 10;
        int samplesPerRing = 16;
        float maxRadius = Mathf.Max(groundSearchRadius, 45f);

        for (int ring = 1; ring <= ringCount; ring++)
        {
            float radius = (maxRadius / ringCount) * ring;

            for (int sample = 0; sample < samplesPerRing; sample++)
            {
                float angle = (360f / samplesPerRing) * sample * Mathf.Deg2Rad;
                float sampleX = fallPosition.x + Mathf.Cos(angle) * radius;
                float sampleZ = fallPosition.z + Mathf.Sin(angle) * radius;

                if (terrain != null &&
                    sampleX >= terrainPos.x && sampleX <= terrainPos.x + terrainSize.x &&
                    sampleZ >= terrainPos.z && sampleZ <= terrainPos.z + terrainSize.z)
                {
                    float terrainHeight = terrain.SampleHeight(new Vector3(sampleX, 0f, sampleZ)) + terrainPos.y;

                    if (terrainHeight > waterLevelY + minPlatformHeightAboveWater)
                    {
                        float normX = (sampleX - terrainPos.x) / terrainSize.x;
                        float normZ = (sampleZ - terrainPos.z) / terrainSize.z;
                        Vector3 normal = terrain.terrainData.GetInterpolatedNormal(normX, normZ);

                        if (normal.y >= minWalkableSlope)
                        {
                            Vector3 candidatePoint = new Vector3(sampleX, terrainHeight, sampleZ);
                            if (HasCharacterClearance(candidatePoint))
                            {
                                return candidatePoint;
                            }
                        }
                    }
                }

                Vector3 rayOrigin = new Vector3(sampleX, castStartY, sampleZ);
                if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, castDistance, groundLayerMask, QueryTriggerInteraction.Ignore))
                {
                    if (hit.point.y > waterLevelY + minPlatformHeightAboveWater)
                    {
                        bool isWalkable = hit.normal.y >= minWalkableSlope || hit.collider.GetComponentInParent<GroundSurface>() != null;
                        if (isWalkable && HasCharacterClearance(hit.point))
                        {
                            return hit.point;
                        }
                    }
                }
            }
        }

        if (fallbackPoint != null)
            return fallbackPoint.position;

        if (GameManager.Instance != null && GameManager.Instance.GetRunnerSpawnPoint() != null)
            return GameManager.Instance.GetRunnerSpawnPoint().position;

        return fallPosition + Vector3.up * 5f;
    }

    private bool HasCharacterClearance(Vector3 groundPoint)
    {
        Vector3 bottom = groundPoint + Vector3.up * 0.4f;
        Vector3 top = groundPoint + Vector3.up * 1.8f;
        Collider[] colliders = Physics.OverlapCapsule(bottom, top, 0.4f, groundLayerMask, QueryTriggerInteraction.Ignore);

        foreach (Collider col in colliders)
        {
            if (col.GetComponentInParent<Terrain>() != null) continue;
            if (col.GetComponentInParent<GroundSurface>() != null) continue;
            return false;
        }

        return true;
    }

    public void ResetRescueState()
    {
        if (cameraTargetCoroutine != null)
        {
            StopCoroutine(cameraTargetCoroutine);
            cameraTargetCoroutine = null;
        }

        if (serverSequenceCoroutine != null)
        {
            StopCoroutine(serverSequenceCoroutine);
            serverSequenceCoroutine = null;
        }

        if (IsServer)
        {
            currentState.Value = WaterRescueState.None;
            isRescueActive.Value = false;
            remainingLaboonRescues.Value = maxLaboonRescues;
            UnloadRescueSceneServer();
        }

        EnableRescuePresentation(false);
    }

    private Transform FindRunnerTransform()
    {
        if (currentFallData.runnerNetworkObjectId != 0 &&
            NetworkManager.Singleton != null &&
            NetworkManager.Singleton.SpawnManager != null &&
            NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(currentFallData.runnerNetworkObjectId, out NetworkObject netObj))
        {
            return netObj.transform;
        }

        NetworkPlayerRole[] roles = FindObjectsByType<NetworkPlayerRole>(FindObjectsSortMode.None);
        foreach (var r in roles)
        {
            if (r.IsRunner()) return r.transform;
        }

        GameObject playerObj = GameObject.FindWithTag("Player");
        if (playerObj != null) return playerObj.transform;

        return null;
    }

    private void StartRescueCameraTracking()
    {
        trackingRunnerTransform = FindRunnerTransform();
        cameraVelocity = Vector3.zero;
        if (trackingRunnerTransform != null && waterRescueCamera != null)
        {
            UpdateRescueCameraTarget(trackingRunnerTransform, snap: true);
        }
        isTrackingRescueCamera = true;
    }

    private void StopRescueCameraTracking()
    {
        isTrackingRescueCamera = false;
        trackingRunnerTransform = null;
        cameraVelocity = Vector3.zero;
    }

    private void LateUpdate()
    {
        if (isTrackingRescueCamera && waterRescueCamera != null && (isRescueActive.Value || currentState.Value != WaterRescueState.None))
        {
            if (trackingRunnerTransform == null)
            {
                trackingRunnerTransform = FindRunnerTransform();
                if (trackingRunnerTransform == null) return;
                UpdateRescueCameraTarget(trackingRunnerTransform, snap: true);
            }

            UpdateRescueCameraTarget(trackingRunnerTransform, snap: false);
        }
    }

    private void UpdateRescueCameraTarget(Transform runner, bool snap)
    {
        if (waterRescueCamera == null || runner == null)
            return;

        Vector3 lookTarget = runner.position + rescueCameraLookOffset;

        if (cameraTargetMode == RescueCameraMode.PositionAndLookAtRunner)
        {
            Vector3 desiredPos;
            if (useRunnerRelativeOffset)
            {
                float yaw = runner.eulerAngles.y;
                Quaternion flatRot = Quaternion.Euler(0f, yaw, 0f);
                desiredPos = runner.position + (flatRot * rescueCameraOffset);
            }
            else
            {
                desiredPos = runner.position + rescueCameraOffset;
            }

            if (snap)
            {
                waterRescueCamera.transform.position = desiredPos;
                cameraVelocity = Vector3.zero;
            }
            else
            {
                float smoothTime = Mathf.Clamp(1f / Mathf.Max(rescueCameraSmoothSpeed, 1f), 0.05f, 0.25f);
                waterRescueCamera.transform.position = Vector3.SmoothDamp(
                    waterRescueCamera.transform.position,
                    desiredPos,
                    ref cameraVelocity,
                    smoothTime
                );
            }
        }

        Vector3 direction = lookTarget - waterRescueCamera.transform.position;
        if (direction.sqrMagnitude > 0.001f)
        {
            Quaternion targetRot = Quaternion.LookRotation(direction);
            if (snap)
            {
                waterRescueCamera.transform.rotation = targetRot;
            }
            else
            {
                float rotSpeed = Mathf.Max(rescueCameraSmoothSpeed, 5f);
                waterRescueCamera.transform.rotation = Quaternion.Slerp(
                    waterRescueCamera.transform.rotation,
                    targetRot,
                    Time.deltaTime * rotSpeed
                );
            }
        }
    }

    private void PositionRunnerInRescueScene(ulong runnerNetworkObjectId)
    {
        Transform spawnPoint = FindRescueRunnerSpawnPoint();
        Vector3 targetPos = spawnPoint != null
            ? spawnPoint.position
            : currentFallData.fallPosition + Vector3.up * 8f;

        if (underwaterVisualController != null) underwaterVisualController.PlayWaterEntryBurst(targetPos);
        else UnderwaterVisualController.Instance?.PlayWaterEntryBurst(targetPos);

        TeleportRunnerRpc(runnerNetworkObjectId, targetPos, new Vector3(0f, -4.5f, 0f));
    }

    [Rpc(SendTo.Everyone)]
    private void TeleportRunnerRpc(ulong runnerNetworkObjectId, Vector3 position, Vector3 initialVelocity)
    {
        if (NetworkManager.Singleton != null &&
            NetworkManager.Singleton.SpawnManager != null &&
            NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(runnerNetworkObjectId, out NetworkObject netObj))
        {
            var netTransform = netObj.GetComponent<Unity.Netcode.Components.NetworkTransform>();
            if (netTransform != null)
            {
                netTransform.Teleport(position, netObj.transform.rotation, netObj.transform.localScale);
            }
            else
            {
                netObj.transform.position = position;
            }

            Rigidbody rb = netObj.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.position = position;
                if (!rb.isKinematic)
                {
                    rb.linearVelocity = initialVelocity;
                }
            }
        }
    }

    private Transform FindRescueRunnerSpawnPoint()
    {
        if (!string.IsNullOrEmpty(waterRescueSceneName))
        {
            Scene rescueScene = SceneManager.GetSceneByName(waterRescueSceneName);
            if (rescueScene.isLoaded)
            {
                foreach (GameObject root in rescueScene.GetRootGameObjects())
                {
                    Transform[] all = root.GetComponentsInChildren<Transform>(true);
                    foreach (Transform t in all)
                    {
                        if (t.name == "RunnerSpawnPoint") return t;
                    }
                }
            }
        }

        GameObject rescueArea = GameObject.Find("RescueArea");
        if (rescueArea != null)
        {
            Transform sp = rescueArea.transform.Find("RunnerSpawnPoint");
            if (sp != null) return sp;
        }

        GameObject directSp = GameObject.Find("RunnerSpawnPoint");
        if (directSp != null) return directSp.transform;

        return null;
    }

    private static Vector3 GetSafeClosestPoint(Collider col, Vector3 point)
    {
        if (col == null) return point;

        if (col is MeshCollider mc && !mc.convex)
        {
            return col.bounds.ClosestPoint(point);
        }

        if (col is TerrainCollider)
        {
            return col.bounds.ClosestPoint(point);
        }

        return col.ClosestPoint(point);
    }

    private void ConfigureRescueSceneColliders(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            string lower = root.name.ToLower();
            if (lower.Contains("water") || lower.Contains("plane"))
            {
                Collider[] cols = root.GetComponentsInChildren<Collider>(true);
                foreach (Collider col in cols)
                {
                    if (col is MeshCollider mc)
                    {
                        if (!mc.convex)
                        {
                            mc.convex = true;
                        }

                        if (!mc.convex)
                        {
                            mc.enabled = false;
                            continue;
                        }
                    }

                    col.isTrigger = true;
                }
            }
        }
    }
}
