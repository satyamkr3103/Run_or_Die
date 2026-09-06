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

    [Header("Fixed Respawn Points (Prototype Scene)")]
    [Tooltip("Fixed points in the map where the player can respawn after water rescue. The closest point to where the player fell into the water will be chosen.")]
    [SerializeField] private System.Collections.Generic.List<Transform> fixedRespawnPoints = new System.Collections.Generic.List<Transform>();

    [Tooltip("If true, runnerWinSpawnHeight is added above the fixed point so the runner drops in from the air. If false, runner spawns exactly at the fixed point.")]
    [SerializeField] private bool applySpawnHeightToFixedPoints = true;

    [Header("Prototype Scene Laboon Paths (Multiple Pairs)")]
    [Tooltip("Multiple pairs of (startPoint, endPoint) for Laboon in the Prototype scene. The pair whose starting point is closest to the player's chosen respawn point will be chosen.")]
    [SerializeField] private System.Collections.Generic.List<LaboonPathPair> prototypeLaboonPaths = new System.Collections.Generic.List<LaboonPathPair>();

    [Tooltip("Prefab for Laboon in the Prototype scene (if null, falls back to laboonPrefab).")]
    [SerializeField] private GameObject prototypeLaboonPrefab;

    [Tooltip("Default travel duration in seconds for Laboon in the Prototype scene.")]
    [SerializeField] private float prototypeLaboonTravelDuration = 3.5f;

    [Tooltip("Default height arc for Laboon travel in Prototype (e.g. 4m gives an arched jump across the sky).")]
    [SerializeField] private float prototypeLaboonArcHeight = 4.0f;

    [Tooltip("Whether Laboon in the Prototype scene faces its movement direction.")]
    [SerializeField] private bool prototypeLaboonFaceDirection = true;

    [Tooltip("Whether Prototype Laboon travel plays the whale call audio.")]
    [SerializeField] private bool prototypeLaboonPlayWhaleCall = true;

    public enum LaboonPathMode
    {
        CameraRelativeAlwaysVisible,
        FixedWorldTransforms
    }

    [Header("Laboon View Framing Mode")]
    [Tooltip("CameraRelativeAlwaysVisible dynamically positions Laboon in the background directly behind Luffy facing towards Luffy, so Laboon is ALWAYS 100% visible on screen regardless of jump angle or 180° camera rotation.")]
    [SerializeField] private LaboonPathMode laboonPathMode = LaboonPathMode.CameraRelativeAlwaysVisible;

    [Header("Camera-Relative Trajectory Settings")]
    [Tooltip("Distance behind Luffy (in background view) where Laboon spawns.")]
    [SerializeField] private float laboonStartDistanceBehindLuffy = 25.0f;

    [Tooltip("Distance past Luffy towards foreground/camera where Laboon ends.")]
    [SerializeField] private float laboonEndDistancePastLuffy = 10.0f;

    [Tooltip("Master vertical Y offset for Laboon trajectory (negative values push Laboon deeper into the ocean).")]
    [SerializeField] private float laboonVerticalOffset = 0.0f;

    [Tooltip("Height offset for Laboon start point relative to Luffy.")]
    [SerializeField] private float laboonStartHeightOffset = -1.5f;

    [Tooltip("Height offset for Laboon end point relative to Luffy.")]
    [SerializeField] private float laboonEndHeightOffset = -1.5f;

    [Tooltip("Arc height for camera-relative travel.")]
    [SerializeField] private float laboonCameraRelativeArc = 3.5f;

    [Header("Water Rescue Scene Laboon References")]
    [Tooltip("Reference to WaterRescueSceneLaboonPath in the WaterRescueScene.")]
    [SerializeField] private WaterRescueSceneLaboonPath waterRescueSceneLaboonPath;
    [Tooltip("Fallback start transform in Water Rescue Scene if WaterRescueSceneLaboonPath component is not used.")]
    [SerializeField] private Transform rescueSceneLaboonStartPoint;
    [Tooltip("Fallback end transform in Water Rescue Scene if WaterRescueSceneLaboonPath component is not used.")]
    [SerializeField] private Transform rescueSceneLaboonEndPoint;
    [Tooltip("Prefab for Laboon in Water Rescue Scene (falls back to laboonPrefab if null).")]
    [SerializeField] private GameObject rescueSceneLaboonPrefab;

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

            if (waterRescueSceneLaboonPath == null)
            {
                waterRescueSceneLaboonPath = FindFirstObjectByType<WaterRescueSceneLaboonPath>();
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

        Vector3 safeGround = FindBestRespawnGround(fallPosition);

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
        drowningVignetteProgress.Value = 0.0f;

        // 1. Slow, gradual rise during Falling state (0.00 -> 0.15 over fallingDuration)
        float fallingElapsed = 0f;
        while (fallingElapsed < fallingDuration)
        {
            fallingElapsed += Time.deltaTime;
            float t = Mathf.Clamp01(fallingElapsed / fallingDuration);
            drowningVignetteProgress.Value = Mathf.Lerp(0.00f, 0.15f, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }

        if (GameManager.Instance != null && !GameManager.Instance.IsPlaying())
            yield break;

        currentState.Value = WaterRescueState.Drowning;

        // 2. Slow, gradual continuation during Drowning state (0.15 -> 0.30 over drowningDuration)
        float drowningElapsed = 0f;
        while (drowningElapsed < drowningDuration)
        {
            drowningElapsed += Time.deltaTime;
            float t = Mathf.Clamp01(drowningElapsed / drowningDuration);
            drowningVignetteProgress.Value = Mathf.Lerp(0.15f, 0.30f, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }

        if (GameManager.Instance != null && !GameManager.Instance.IsPlaying())
            yield break;

        if (remainingLaboonRescues.Value > 0)
        {
            runnerTapCount = 0;
            saboteurTapCount = 0;
            lastRunnerTapTime = 0f;
            lastSaboteurTapTime = 0f;

            currentState.Value = WaterRescueState.Contest;
            // Contest starts seamlessly at current 0.30f without any sudden snap or decrease

            float contestElapsed = 0f;
            while (contestElapsed < contestDuration)
            {
                contestElapsed += Time.deltaTime;

                // Subtle ambient creep inward (0.02f / sec) if no one taps
                drowningVignetteProgress.Value = Mathf.Clamp(drowningVignetteProgress.Value + 0.02f * Time.deltaTime, 0.04f, 0.98f);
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
    [Header("Laboon Throw Settings")]
    [Tooltip("Duration in seconds of Luffy being thrown from Laboon to the island spawn point.")]
    [SerializeField] private float laboonThrowDuration = 1.4f;

    [Tooltip("Arc height in meters of Luffy's thrown trajectory to the island.")]
    [SerializeField] private float laboonThrowArcHeight = 12.0f;

    private IEnumerator ExecuteRunnerWinSequence()
    {
        // 1. Play Laboon travel in WaterRescueScene (underwater presentation)
        PlayLaboonRescueRpc(currentFallData.fallPosition);

        currentState.Value = WaterRescueState.LaboonRescue;
        yield return new WaitForSeconds(laboonRescueDuration);

        // 2. Select closest Laboon path pair & nearest spawn point on island based on fall position
        currentState.Value = WaterRescueState.ReturningToGame;

        Vector3 targetSpawnPos = currentFallData.nearestSafeGround;
        LaboonPathPair chosenPair = GetClosestLaboonPathPair(currentFallData.fallPosition);

        Vector3 throwStartPos = (chosenPair != null && chosenPair.startPoint != null)
            ? chosenPair.startPoint.position + Vector3.up * 2f
            : targetSpawnPos + Vector3.up * 15f;

        // 3. Play Prototype Laboon travel in Prototype scene
        PlayPrototypeLaboonRescueRpc(currentFallData.fallPosition);

        // 4. Animate Luffy being thrown by Laboon from the path start onto the nearest spawn point!
        AnimateRunnerThrowRpc(currentFallData.runnerNetworkObjectId, throwStartPos, targetSpawnPos, laboonThrowDuration, laboonThrowArcHeight);

        yield return new WaitForSeconds(Mathf.Max(laboonThrowDuration, returnDelay));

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
    private void AnimateRunnerThrowRpc(ulong runnerNetworkObjectId, Vector3 startPos, Vector3 targetPos, float duration, float arcHeight)
    {
        StartCoroutine(RunnerThrowRoutine(runnerNetworkObjectId, startPos, targetPos, duration, arcHeight));
    }

    private IEnumerator RunnerThrowRoutine(ulong runnerNetworkObjectId, Vector3 startPos, Vector3 targetPos, float duration, float arcHeight)
    {
        if (NetworkManager.Singleton == null ||
            NetworkManager.Singleton.SpawnManager == null ||
            !NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(runnerNetworkObjectId, out NetworkObject netObj))
        {
            yield break;
        }

        Transform runnerTr = netObj.transform;
        Rigidbody rb = netObj.GetComponent<Rigidbody>();
        RunnerMovement movement = netObj.GetComponent<RunnerMovement>();

        if (movement != null)
        {
            movement.SetRescueLock(true);
        }

        bool origWasKinematic = rb != null && rb.isKinematic;
        if (rb != null)
        {
            rb.isKinematic = true;
            rb.linearVelocity = Vector3.zero;
        }

        float elapsed = 0f;
        duration = Mathf.Max(duration, 0.2f);

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float smoothT = Mathf.SmoothStep(0f, 1f, t);

            Vector3 currentPos = Vector3.Lerp(startPos, targetPos, smoothT);
            currentPos.y += Mathf.Sin(t * Mathf.PI) * arcHeight;

            float nextT = Mathf.Clamp01((elapsed + 0.03f) / duration);
            Vector3 nextPos = Vector3.Lerp(startPos, targetPos, Mathf.SmoothStep(0f, 1f, nextT));
            nextPos.y += Mathf.Sin(nextT * Mathf.PI) * arcHeight;

            Vector3 flightDir = nextPos - currentPos;

            var netTransform = netObj.GetComponent<Unity.Netcode.Components.NetworkTransform>();
            if (netTransform != null)
            {
                netTransform.Teleport(
                    currentPos,
                    flightDir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(flightDir.normalized) : runnerTr.rotation,
                    runnerTr.localScale
                );
            }
            else
            {
                runnerTr.position = currentPos;
                if (flightDir.sqrMagnitude > 0.001f)
                {
                    runnerTr.rotation = Quaternion.LookRotation(flightDir.normalized);
                }
            }

            yield return null;
        }

        runnerTr.position = targetPos;

        if (rb != null)
        {
            rb.isKinematic = origWasKinematic;
            rb.position = targetPos;
            rb.linearVelocity = Vector3.zero;
        }

        if (netObj.IsOwner && movement != null)
        {
            CameraShake.ShakeLanding();
            GameAudio.PlayLanding(targetPos, isHeavy: true);
            movement.SetRescueLock(false);
        }
    }

    public GameObject GetLaboonPrefab()
    {
        if (laboonPrefab != null) return laboonPrefab;
        if (prototypeLaboonPrefab != null) return prototypeLaboonPrefab;
        if (rescueSceneLaboonPrefab != null) return rescueSceneLaboonPrefab;
        return null;
    }

    public (Vector3 startPos, Vector3 endPos) GetCameraRelativeLaboonPath(Vector3 fallPosition)
    {
        Transform runner = FindRunnerTransform();

        // Prefer active runner's current transform position in the active scene (e.g. WaterRescueScene or Prototype)
        Vector3 runnerCenter;
        if (runner != null && runner.gameObject.activeInHierarchy)
        {
            runnerCenter = runner.position;
        }
        else if (fallPosition != Vector3.zero)
        {
            runnerCenter = fallPosition;
        }
        else
        {
            runnerCenter = Vector3.zero;
        }

        // Prefer waterRescueCamera if active during rescue presentation, otherwise Camera.main
        Camera cam = (waterRescueCamera != null && waterRescueCamera.enabled && waterRescueCamera.gameObject.activeInHierarchy)
            ? waterRescueCamera
            : Camera.main;

        if (cam == null || !cam.enabled)
        {
            cam = FindFirstObjectByType<Camera>();
        }

        Vector3 viewForward = Vector3.forward;

        if (cam != null && cam.enabled)
        {
            // Direction from camera towards Luffy (pointing straight into background behind Luffy)
            Vector3 camToLuffy = runnerCenter - cam.transform.position;
            camToLuffy.y = 0f;

            if (camToLuffy.sqrMagnitude > 0.01f)
            {
                viewForward = camToLuffy.normalized;
            }
            else
            {
                viewForward = cam.transform.forward;
                viewForward.y = 0f;
                if (viewForward.sqrMagnitude > 0.01f) viewForward.Normalize();
                else viewForward = runner != null ? runner.forward : Vector3.forward;
            }
        }
        else if (runner != null)
        {
            viewForward = runner.forward;
            viewForward.y = 0f;
            if (viewForward.sqrMagnitude > 0.01f) viewForward.Normalize();
            else viewForward = Vector3.forward;
        }

        float startYOffset = laboonStartHeightOffset + laboonVerticalOffset;
        float endYOffset = laboonEndHeightOffset + laboonVerticalOffset;

        Vector3 startPos = runnerCenter + viewForward * laboonStartDistanceBehindLuffy + Vector3.up * startYOffset;
        Vector3 endPos = runnerCenter - viewForward * laboonEndDistancePastLuffy + Vector3.up * endYOffset;

        return (startPos, endPos);
    }

    [Rpc(SendTo.Everyone)]
    private void PlayLaboonRescueRpc(Vector3 fallPosition)
    {
        if (underwaterVisualController != null) underwaterVisualController.PrepareForLaboon();
        else UnderwaterVisualController.Instance?.PrepareForLaboon();

        GameObject prefab = rescueSceneLaboonPrefab != null ? rescueSceneLaboonPrefab : GetLaboonPrefab();

        // 1. Use fixed world transforms ONLY if explicitly configured in Inspector mode
        if (laboonPathMode == LaboonPathMode.FixedWorldTransforms)
        {
            if (waterRescueSceneLaboonPath == null)
            {
                waterRescueSceneLaboonPath = WaterRescueSceneLaboonPath.Instance ?? FindFirstObjectByType<WaterRescueSceneLaboonPath>();
            }

            if (waterRescueSceneLaboonPath != null && waterRescueSceneLaboonPath.StartPoint != null && waterRescueSceneLaboonPath.EndPoint != null)
            {
                waterRescueSceneLaboonPath.PlayTravel(laboonRescueDuration, prefab);
                return;
            }
        }

        // 2. CameraRelativeAlwaysVisible (Default): Dynamically position Laboon directly behind Luffy facing towards Luffy & camera!
        var (startPos, endPos) = GetCameraRelativeLaboonPath(fallPosition);
        LaboonTravelVisual.SpawnAndTravel(
            prefab,
            startPos,
            endPos,
            laboonRescueDuration,
            arcHeight: laboonCameraRelativeArc,
            faceDirection: true,
            playWhaleCall: true
        );
    }

    [Rpc(SendTo.Everyone)]
    private void PlayPrototypeLaboonRescueRpc(Vector3 targetRespawnPoint)
    {
        GameObject prefabToUse = prototypeLaboonPrefab != null ? prototypeLaboonPrefab : GetLaboonPrefab();

        // 1. Prioritize custom Prototype Laboon Path pairs (e.g. 1stPoint set up in Inspector!)
        LaboonPathPair chosenPair = GetClosestLaboonPathPair(targetRespawnPoint);

        if (chosenPair != null && chosenPair.startPoint != null && chosenPair.endPoint != null)
        {
            float duration = chosenPair.customDuration > 0f ? chosenPair.customDuration : prototypeLaboonTravelDuration;
            float arc = chosenPair.customArcHeight >= 0f ? chosenPair.customArcHeight : prototypeLaboonArcHeight;

            LaboonTravelVisual.SpawnAndTravel(
                prefabToUse,
                chosenPair.startPoint.position,
                chosenPair.endPoint.position,
                duration,
                arc,
                prototypeLaboonFaceDirection,
                prototypeLaboonPlayWhaleCall
            );

            Debug.Log($"[WaterRescueManager] Spawning Prototype Laboon travel along custom path '{chosenPair.pathName}' near respawn point {targetRespawnPoint}.");
            return;
        }

        // 2. Fallback to Camera-Relative travel if no custom path pair was configured
        var (startPos, endPos) = GetCameraRelativeLaboonPath(targetRespawnPoint);
        LaboonTravelVisual.SpawnAndTravel(
            prefabToUse,
            startPos,
            endPos,
            prototypeLaboonTravelDuration,
            arcHeight: prototypeLaboonArcHeight,
            faceDirection: prototypeLaboonFaceDirection,
            playWhaleCall: prototypeLaboonPlayWhaleCall
        );

        Debug.Log($"[WaterRescueManager] Spawning Prototype Laboon travel near target respawn point {targetRespawnPoint}.");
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

    /// <summary>
    /// Chooses the respawn ground position for the Runner.
    /// Prefers the closest fixed respawn point near the water fall point.
    /// If none are configured, falls back to procedural safe ground detection.
    /// </summary>
    public Vector3 FindBestRespawnGround(Vector3 fallPosition)
    {
        Transform bestFixed = GetClosestFixedRespawnPointTransform(fallPosition);
        if (bestFixed != null)
        {
            Vector3 pos = bestFixed.position;
            if (applySpawnHeightToFixedPoints)
            {
                pos.y += runnerWinSpawnHeight;
            }
            Debug.Log($"[WaterRescueManager] Selected closest fixed respawn point: '{bestFixed.name}' at {pos} for water fall at {fallPosition}.");
            return pos;
        }

        return FindNearestSafeGround(fallPosition);
    }

    /// <summary>
    /// Returns true if an active fixed respawn point is configured and will be used for this fall position.
    /// </summary>
    public bool HasActiveFixedRespawnPoint(Vector3 fallPosition)
    {
        return GetClosestFixedRespawnPointTransform(fallPosition) != null;
    }

    /// <summary>
    /// Searches for the closest fixed respawn point transform to the given water fall position.
    /// Supports points assigned directly in the inspector list, FixedRespawnPoint components in scene,
    /// or children under a GameObject named 'FixedRespawnPoints'.
    /// </summary>
    public Transform GetClosestFixedRespawnPointTransform(Vector3 fallPosition)
    {
        // 1. Check inspector-assigned fixed respawn points list
        if (fixedRespawnPoints != null && fixedRespawnPoints.Count > 0)
        {
            Transform best = null;
            float minSqr = float.MaxValue;
            foreach (Transform pt in fixedRespawnPoints)
            {
                if (pt == null) continue;
                float sqr = (pt.position - fallPosition).sqrMagnitude;
                if (sqr < minSqr)
                {
                    minSqr = sqr;
                    best = pt;
                }
            }
            if (best != null) return best;
        }

        // 2. Check scene for any FixedRespawnPoint components
        FixedRespawnPoint[] sceneFixedPoints = FindObjectsByType<FixedRespawnPoint>(FindObjectsSortMode.None);
        if (sceneFixedPoints != null && sceneFixedPoints.Length > 0)
        {
            Transform best = null;
            float minSqr = float.MaxValue;
            foreach (var sfp in sceneFixedPoints)
            {
                if (sfp == null) continue;
                float sqr = (sfp.transform.position - fallPosition).sqrMagnitude;
                if (sqr < minSqr)
                {
                    minSqr = sqr;
                    best = sfp.transform;
                }
            }
            if (best != null) return best;
        }

        // 3. Check for a parent GameObject named 'FixedRespawnPoints'
        GameObject pointsContainer = GameObject.Find("FixedRespawnPoints");
        if (pointsContainer != null && pointsContainer.transform.childCount > 0)
        {
            Transform best = null;
            float minSqr = float.MaxValue;
            for (int i = 0; i < pointsContainer.transform.childCount; i++)
            {
                Transform child = pointsContainer.transform.GetChild(i);
                float sqr = (child.position - fallPosition).sqrMagnitude;
                if (sqr < minSqr)
                {
                    minSqr = sqr;
                    best = child;
                }
            }
            if (best != null) return best;
        }

        return null;
    }

    /// <summary>
    /// Selects the Prototype Laboon path pair whose trajectory/start point is closest to the given fall position.
    /// </summary>
    public LaboonPathPair GetClosestLaboonPathPair(Vector3 referencePoint)
    {
        // Check for container GameObjects if inspector list is empty
        if (prototypeLaboonPaths == null || prototypeLaboonPaths.Count == 0)
        {
            GameObject container = GameObject.Find("PairPoints") ?? GameObject.Find("PrototypeLaboonPaths");
            if (container != null)
            {
                PopulatePrototypeLaboonPathsFromContainer(container.transform);
            }
        }

        if (prototypeLaboonPaths == null || prototypeLaboonPaths.Count == 0)
            return null;

        LaboonPathPair bestPair = null;
        float minSqrDist = float.MaxValue;

        foreach (var pair in prototypeLaboonPaths)
        {
            if (pair == null || pair.startPoint == null || pair.endPoint == null)
                continue;

            Vector3 closestOnSegment = GetClosestPointOnSegment(referencePoint, pair.startPoint.position, pair.endPoint.position);
            float sqrDist = (closestOnSegment - referencePoint).sqrMagnitude;

            if (sqrDist < minSqrDist)
            {
                minSqrDist = sqrDist;
                bestPair = pair;
            }
        }

        return bestPair;
    }

    private Vector3 GetClosestPointOnSegment(Vector3 point, Vector3 segStart, Vector3 segEnd)
    {
        Vector3 segVector = segEnd - segStart;
        float segLengthSqr = segVector.sqrMagnitude;
        if (segLengthSqr < 0.0001f) return segStart;

        float t = Vector3.Dot(point - segStart, segVector) / segLengthSqr;
        t = Mathf.Clamp01(t);
        return segStart + segVector * t;
    }

    private void PopulatePrototypeLaboonPathsFromContainer(Transform container)
    {
        if (container == null) return;
        if (prototypeLaboonPaths == null) prototypeLaboonPaths = new System.Collections.Generic.List<LaboonPathPair>();
        prototypeLaboonPaths.Clear();

        for (int i = 0; i < container.childCount; i++)
        {
            Transform pathTr = container.GetChild(i);
            Transform start = pathTr.Find("StartPoint") ?? pathTr.Find("Start");
            Transform end = pathTr.Find("EndPoint") ?? pathTr.Find("End");

            if (start != null && end != null)
            {
                prototypeLaboonPaths.Add(new LaboonPathPair
                {
                    pathName = pathTr.name,
                    startPoint = start,
                    endPoint = end
                });
            }
        }
    }

    private void OnDrawGizmosSelected()
    {
        // 1. Draw Fixed Respawn Points in Cyan
        if (fixedRespawnPoints != null)
        {
            Gizmos.color = new Color(0.1f, 0.9f, 0.95f, 0.9f);
            foreach (var pt in fixedRespawnPoints)
            {
                if (pt == null) continue;
                Gizmos.DrawWireSphere(pt.position, 1.2f);
                Gizmos.DrawRay(pt.position, Vector3.up * runnerWinSpawnHeight);
            }
        }

        // 2. Draw Prototype Laboon Paths in Yellow/Green/Red
        if (prototypeLaboonPaths != null)
        {
            foreach (var pair in prototypeLaboonPaths)
            {
                if (pair == null || pair.startPoint == null || pair.endPoint == null) continue;

                Gizmos.color = new Color(0.2f, 1.0f, 0.3f, 0.9f);
                Gizmos.DrawWireSphere(pair.startPoint.position, 1.5f);

                Gizmos.color = new Color(1.0f, 0.3f, 0.3f, 0.9f);
                Gizmos.DrawWireSphere(pair.endPoint.position, 1.5f);

                Gizmos.color = Color.yellow;
                float arc = pair.customArcHeight >= 0f ? pair.customArcHeight : prototypeLaboonArcHeight;
                if (arc > 0.01f)
                {
                    Vector3 prev = pair.startPoint.position;
                    for (int i = 1; i <= 20; i++)
                    {
                        float t = (float)i / 20;
                        Vector3 curr = Vector3.Lerp(pair.startPoint.position, pair.endPoint.position, t);
                        curr.y += Mathf.Sin(t * Mathf.PI) * arc;
                        Gizmos.DrawLine(prev, curr);
                        prev = curr;
                    }
                }
                else
                {
                    Gizmos.DrawLine(pair.startPoint.position, pair.endPoint.position);
                }
            }
        }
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
