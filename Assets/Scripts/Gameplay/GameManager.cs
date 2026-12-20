using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using Unity.Netcode;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using TMPro;

public class GameManager : NetworkBehaviour
{
    public static GameManager Instance { get; private set; }

    public enum SoloTestMode
    {
        Disabled,
        SoloRunner,
        SoloSaboteur
    }

    public enum GameState
    {
        WaitingForPlayers,
        ReadyToStart,
        Countdown,
        Playing,
        RunnerWon,
        SaboteurWon
    }

    [Header("Solo Test Mode (For direct testing in Prototype scene)")]
    [SerializeField] private SoloTestMode soloTestMode = SoloTestMode.Disabled;

    [Header("Match Start & Countdown Settings")]
    [SerializeField] private float countdownDuration = 3.0f;

    [Header("Spawn Points")]
    [SerializeField] private Transform runnerSpawnPoint;
    [SerializeField] private Transform saboteurSpawnPoint;

    [Header("Pre-Match Lobby / Waiting UI (Optional Canvas References)")]
    [SerializeField] private GameObject waitingPanel;
    [SerializeField] private TMP_Text lobbyTitleText;
    [SerializeField] private TMP_Text roomCodeLabelText;
    [SerializeField] private TMP_Text roomCodeText;
    [SerializeField] private TMP_Text waitingStatusText;
    [SerializeField] private TMP_Text mainMenuButtonText;
    [SerializeField] private Button copyRoomCodeButton;
    [SerializeField] private Button startGameButton;
    [SerializeField] private Button mainMenuButton;

    [Header("Lobby Text Customization")]
    [SerializeField] private string hostTitleText = "Host Game";
    [SerializeField] private string joinGameTitleText = "Join Game";
    [SerializeField] private string roomCodeLabelString = "Room Code";
    [SerializeField] private string mainMenuButtonString = "Main Menu";
    [SerializeField] private string hostWaitingStatusString = "Waiting for Saboteur to join (1/2)...";
    [SerializeField] private string clientWaitingStatusString = "Connected to room! Waiting for Host to start...";
    [SerializeField] private string hostReadyStatusString = "Saboteur Connected (2/2)! Host can press START GAME.";
    [SerializeField] private string clientReadyStatusString = "Connected to room! Waiting for Host to start match...";

    [Header("Countdown UI (Optional Canvas References)")]
    [SerializeField] private GameObject countdownPanel;
    [SerializeField] private TMP_Text countdownText;

    [Header("Match Result UI (Optional Canvas References)")]
    [SerializeField] private GameObject matchResultPanel;
    [SerializeField] private MatchResultUIController matchResultUIController;

    private NetworkVariable<GameState> gameState =
        new NetworkVariable<GameState>(
            GameState.WaitingForPlayers,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private NetworkVariable<float> countdownRemaining =
        new NetworkVariable<float>(
            3.0f,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private GameTimer gameTimer;
    private InputAction unlockCursorAction;
    private Coroutine countdownCoroutine;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        if (GetComponent<MatchScoreManager>() == null)
        {
            gameObject.AddComponent<MatchScoreManager>();

        }

        if (GetComponent<SeagullDeliveryManager>() == null)
        {
            gameObject.AddComponent<SeagullDeliveryManager>();

        }
        if (GetComponent<SeagullDeliveryVisuals>() == null)
        {
            gameObject.AddComponent<SeagullDeliveryVisuals>();
        }
        if (GetComponent<SeagullDeliveryCameraPresenter>() == null)
        {
            gameObject.AddComponent<SeagullDeliveryCameraPresenter>();
        }

        if (NetworkSessionData.SelectedRole != NetworkRoleChoice.None)
        {
            soloTestMode = SoloTestMode.Disabled;

        }

        unlockCursorAction = new InputAction(
            "Unlock Cursor",
            InputActionType.Button,
            "<Keyboard>/escape"
        );
        unlockCursorAction.performed += OnUnlockCursor;

        ResolveLobbyUIReferences();
        BindUIButtons();
    }

    private void ResolveLobbyUIReferences()
    {
        if (waitingPanel != null)
        {
            if (lobbyTitleText == null)
            {
                Transform t = waitingPanel.transform.Find("HostLobby");
                if (t != null) lobbyTitleText = t.GetComponent<TMP_Text>();
            }

            if (roomCodeLabelText == null)
            {
                Transform t = waitingPanel.transform.Find("RoomCode Label");
                if (t != null) roomCodeLabelText = t.GetComponent<TMP_Text>();
            }

            if (roomCodeText == null)
            {
                Transform t = waitingPanel.transform.Find("Room Code");
                if (t != null) roomCodeText = t.GetComponent<TMP_Text>();
            }

            if (waitingStatusText == null)
            {
                Transform t = waitingPanel.transform.Find("WaitingStatusText");
                if (t != null) waitingStatusText = t.GetComponent<TMP_Text>();
            }

            if (copyRoomCodeButton == null)
            {
                Transform t = waitingPanel.transform.Find("Copy");
                if (t != null) copyRoomCodeButton = t.GetComponent<Button>();
            }

            if (startGameButton == null)
            {
                Transform t = waitingPanel.transform.Find("Start Game");
                if (t != null) startGameButton = t.GetComponent<Button>();
            }

            if (mainMenuButton == null)
            {
                Transform t = waitingPanel.transform.Find("Back");
                if (t != null)
                {
                    mainMenuButton = t.GetComponent<Button>();
                    if (mainMenuButtonText == null) mainMenuButtonText = t.GetComponentInChildren<TMP_Text>();
                }
            }
        }
    }

    private void OnEnable()
    {
        unlockCursorAction?.Enable();
    }

    private void OnDisable()
    {
        unlockCursorAction?.Disable();
    }

    private void Start()
    {
        UpdateRoomCodeDisplay();
        UpdateUIState(gameState.Value);
    }

    public override void OnDestroy()
    {
        if (unlockCursorAction != null)
        {
            unlockCursorAction.performed -= OnUnlockCursor;
            unlockCursorAction.Dispose();
        }

        if (Instance == this)
        {
            Instance = null;
        }

        base.OnDestroy();
    }

    private void BindUIButtons()
    {
        if (startGameButton != null)
        {
            startGameButton.onClick.RemoveListener(RequestStartGame);
            startGameButton.onClick.AddListener(RequestStartGame);
        }

        if (copyRoomCodeButton != null)
        {
            copyRoomCodeButton.onClick.RemoveListener(CopyRoomCode);
            copyRoomCodeButton.onClick.AddListener(CopyRoomCode);
        }

        if (mainMenuButton != null)
        {
            mainMenuButton.onClick.RemoveListener(ReturnToMainMenu);
            mainMenuButton.onClick.AddListener(ReturnToMainMenu);
        }
    }

    private void OnUnlockCursor(InputAction.CallbackContext context)
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void LockCursor()
    {
        NetworkPlayerRole localRole = FindLocalPlayerRole();
        if (localRole != null && localRole.IsSaboteur())
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            return;
        }

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private NetworkPlayerRole FindLocalPlayerRole()
    {
        if (NetworkManager.Singleton != null &&
            NetworkManager.Singleton.LocalClient != null &&
            NetworkManager.Singleton.LocalClient.PlayerObject != null)
        {
            return NetworkManager.Singleton.LocalClient.PlayerObject.GetComponent<NetworkPlayerRole>();
        }

        NetworkPlayerRole[] roles = FindObjectsByType<NetworkPlayerRole>(FindObjectsSortMode.None);
        foreach (var r in roles)
        {
            if (r.IsOwner) return r;
        }
        return null;
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        gameTimer = GetComponent<GameTimer>();

        gameState.OnValueChanged += OnGameStateChanged;
        countdownRemaining.OnValueChanged += OnCountdownRemainingChanged;

        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientConnectedCallback += HandleClientConnected;
            NetworkManager.Singleton.OnClientDisconnectCallback += HandleClientDisconnected;
        }

        if (RelayManager.Instance != null)
        {
            RelayManager.Instance.OnJoinCodeGenerated += OnRelayJoinCodeGenerated;
        }

        if (IsServer)
        {
            if (soloTestMode != SoloTestMode.Disabled)
            {
                gameState.Value = GameState.ReadyToStart;

            }
            else if (NetworkManager.Singleton != null && NetworkManager.Singleton.ConnectedClientsIds.Count >= 2)
            {
                gameState.Value = GameState.ReadyToStart;

            }
            else
            {
                gameState.Value = GameState.WaitingForPlayers;

            }
        }

        UpdateRoomCodeDisplay();
        UpdateUIState(gameState.Value);
    }

    public override void OnNetworkDespawn()
    {
        gameState.OnValueChanged -= OnGameStateChanged;
        countdownRemaining.OnValueChanged -= OnCountdownRemainingChanged;

        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientConnectedCallback -= HandleClientConnected;
            NetworkManager.Singleton.OnClientDisconnectCallback -= HandleClientDisconnected;
        }

        if (RelayManager.Instance != null)
        {
            RelayManager.Instance.OnJoinCodeGenerated -= OnRelayJoinCodeGenerated;
        }

        base.OnNetworkDespawn();
    }

    private void OnRelayJoinCodeGenerated(string joinCode)
    {

        UpdateRoomCodeDisplay();
    }

    private void HandleClientConnected(ulong clientId)
    {
        if (!IsServer) return;

        int clientCount = NetworkManager.Singleton != null ? NetworkManager.Singleton.ConnectedClientsIds.Count : 1;

        if (gameState.Value == GameState.WaitingForPlayers)
        {
            if (soloTestMode != SoloTestMode.Disabled || clientCount >= 2)
            {
                gameState.Value = GameState.ReadyToStart;

            }
        }
    }

    private void HandleClientDisconnected(ulong clientId)
    {
        if (!IsServer) return;

        int clientCount = NetworkManager.Singleton != null ? NetworkManager.Singleton.ConnectedClientsIds.Count : 0;

        if (gameState.Value == GameState.ReadyToStart && soloTestMode == SoloTestMode.Disabled)
        {
            if (clientCount < 2)
            {
                gameState.Value = GameState.WaitingForPlayers;

            }
        }
    }

    private void OnGameStateChanged(GameState oldState, GameState newState)
    {

        UpdateUIState(newState);
    }

    private void OnCountdownRemainingChanged(float oldVal, float newVal)
    {
        UpdateCountdownDisplay(newVal);
    }

    private void UpdateRoomCodeDisplay()
    {
        if (roomCodeLabelText != null)
        {
            roomCodeLabelText.text = roomCodeLabelString;
        }

        if (roomCodeText != null)
        {
            bool isHost = IsServer;
            if (NetworkManager.Singleton != null && !NetworkManager.Singleton.IsListening)
            {
                isHost = NetworkSessionData.ConnectionMode != NetworkConnectionMode.Client &&
                         NetworkSessionData.SelectedRole != NetworkRoleChoice.SaboteurClient;
            }

            if (isHost)
            {
                string code = RelayManager.Instance != null ? RelayManager.Instance.JoinCode : "";
                roomCodeText.text = !string.IsNullOrEmpty(code) ? code : "Creating...";
            }
            else
            {
                string code = !string.IsNullOrEmpty(NetworkSessionData.TargetRoomCode)
                    ? NetworkSessionData.TargetRoomCode
                    : (RelayManager.Instance != null ? RelayManager.Instance.JoinCode : "");
                roomCodeText.text = !string.IsNullOrEmpty(code) ? code : "Connected";
            }
        }
    }

    public void CopyRoomCode()
    {
        string code = RelayManager.Instance != null ? RelayManager.Instance.JoinCode : "";
        if (string.IsNullOrEmpty(code) && !string.IsNullOrEmpty(NetworkSessionData.TargetRoomCode))
        {
            code = NetworkSessionData.TargetRoomCode;
        }

        if (!string.IsNullOrEmpty(code))
        {
            GUIUtility.systemCopyBuffer = code;
            if (waitingStatusText != null)
            {
                waitingStatusText.text = $"<color=#00FF88>Copied Join Code ({code}) to clipboard!</color>";
            }
        }
        else
        {
            if (waitingStatusText != null)
            {
                waitingStatusText.text = "<color=#FFAA00>Join code not ready yet...</color>";
            }
        }
    }

    public void ReturnToMainMenu()
    {

        if (NetworkManager.Singleton != null)
        {
            if (NetworkManager.Singleton.IsServer || NetworkManager.Singleton.IsClient)
            {
                NetworkManager.Singleton.Shutdown();
            }
            Destroy(NetworkManager.Singleton.gameObject);
        }

        if (RelayManager.Instance != null)
        {
            RelayManager.Instance.ResetRelay();
        }

        NetworkSessionData.Reset();

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Time.timeScale = 1.0f;

        SceneManager.LoadScene("MainMenu");
    }

    public void RequestStartGame()
    {
        if (IsServer)
        {
            StartCountdownServer();
        }
        else
        {
            RequestStartGameServerRpc();
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestStartGameServerRpc()
    {
        StartCountdownServer();
    }

    private void StartCountdownServer()
    {
        if (!IsServer) return;

        if (gameState.Value != GameState.ReadyToStart && soloTestMode == SoloTestMode.Disabled)
        {
            return;
        }

        if (countdownCoroutine != null)
        {
            StopCoroutine(countdownCoroutine);
        }

        countdownCoroutine = StartCoroutine(CountdownRoutine());
    }

    private IEnumerator CountdownRoutine()
    {
        gameState.Value = GameState.Countdown;
        float timer = Mathf.Max(0.5f, countdownDuration);

        while (timer > 0f)
        {
            countdownRemaining.Value = timer;
            yield return null;
            timer -= Time.deltaTime;
        }

        countdownRemaining.Value = 0f;
        gameState.Value = GameState.Playing;

        if (MatchScoreManager.Instance != null && IsServer)
        {
            MatchScoreManager.Instance.ResetMatchStatistics();
        }

        if (SeagullDeliveryManager.Instance != null && IsServer)
        {
            SeagullDeliveryManager.Instance.ResetDeliveryState();
        }

        TriggerBombAbility[] bombAbilities = FindObjectsByType<TriggerBombAbility>(FindObjectsSortMode.None);
        foreach (TriggerBombAbility ability in bombAbilities)
        {
            if (ability != null)
            {
                ability.ResetUsage();
            }
        }

        if (gameTimer != null)
        {
            gameTimer.StartTimer();
        }

        countdownCoroutine = null;
    }

    private void UpdateUIState(GameState state)
    {
        bool isHost = IsServer;
        if (NetworkManager.Singleton != null && !NetworkManager.Singleton.IsListening)
        {
            isHost = NetworkSessionData.ConnectionMode != NetworkConnectionMode.Client &&
                     NetworkSessionData.SelectedRole != NetworkRoleChoice.SaboteurClient;
        }

        if (lobbyTitleText != null)
        {
            lobbyTitleText.text = isHost ? hostTitleText : joinGameTitleText;
        }

        if (roomCodeLabelText != null)
        {
            roomCodeLabelText.text = roomCodeLabelString;
        }

        if (mainMenuButtonText != null)
        {
            mainMenuButtonText.text = mainMenuButtonString;
        }

        switch (state)
        {
            case GameState.WaitingForPlayers:
                if (waitingPanel != null) waitingPanel.SetActive(true);
                if (countdownPanel != null) countdownPanel.SetActive(false);
                if (waitingStatusText != null)
                {
                    waitingStatusText.text = isHost
                        ? $"<color=#FFAA00>{hostWaitingStatusString}</color>"
                        : $"<color=#00FF88>{clientWaitingStatusString}</color>";
                }
                if (startGameButton != null)
                {
                    startGameButton.gameObject.SetActive(isHost);
                    startGameButton.interactable = false;
                }
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                break;

            case GameState.ReadyToStart:
                if (waitingPanel != null) waitingPanel.SetActive(true);
                if (countdownPanel != null) countdownPanel.SetActive(false);
                if (waitingStatusText != null)
                {
                    if (isHost)
                    {
                        waitingStatusText.text = soloTestMode != SoloTestMode.Disabled
                            ? "<color=#00FF88>Solo Test Mode Active! Press START GAME to begin.</color>"
                            : $"<color=#00FF88>{hostReadyStatusString}</color>";
                    }
                    else
                    {
                        waitingStatusText.text = $"<color=#00FF88>{clientReadyStatusString}</color>";
                    }
                }
                if (startGameButton != null)
                {
                    startGameButton.gameObject.SetActive(isHost);
                    startGameButton.interactable = isHost;
                }
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                break;

            case GameState.Countdown:
                if (waitingPanel != null) waitingPanel.SetActive(false);
                if (countdownPanel != null) countdownPanel.SetActive(true);
                UpdateCountdownDisplay(countdownRemaining.Value);
                LockCursor();
                break;

            case GameState.Playing:
                if (waitingPanel != null) waitingPanel.SetActive(false);
                if (countdownPanel != null) countdownPanel.SetActive(false);
                LockCursor();
                break;

            case GameState.RunnerWon:
            case GameState.SaboteurWon:
                if (waitingPanel != null) waitingPanel.SetActive(false);
                if (countdownPanel != null) countdownPanel.SetActive(false);
                if (matchResultPanel != null) matchResultPanel.SetActive(true);
                if (matchResultUIController != null && MatchScoreManager.Instance != null && MatchScoreManager.Instance.HasValidMatchResult)
                {
                    matchResultUIController.DisplayResult(MatchScoreManager.Instance.LastMatchResult);
                }
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                break;
        }
    }

    private void UpdateCountdownDisplay(float remaining)
    {
        if (countdownText == null) return;

        if (remaining > 0.05f)
        {
            int number = Mathf.CeilToInt(remaining);
            countdownText.text = number.ToString();
        }
        else
        {
            countdownText.text = "GO!";
        }
    }

    public void RunnerWins()
    {
        if (!IsServer || !IsPlaying())
            return;

        gameState.Value = GameState.RunnerWon;

        if (gameTimer != null)
        {
            gameTimer.StopTimer();
        }

        if (MatchScoreManager.Instance != null)
        {
            MatchScoreManager.Instance.RegisterMatchOutcome(true);
        }
    }

    public void RunnerLoses()
    {
        if (!IsServer || !IsPlaying())
            return;

        gameState.Value = GameState.SaboteurWon;

        if (gameTimer != null)
        {
            gameTimer.StopTimer();
        }

        if (MatchScoreManager.Instance != null)
        {
            MatchScoreManager.Instance.RegisterMatchOutcome(false);
        }
    }

    public bool IsGameOver()
    {
        return gameState.Value == GameState.RunnerWon || gameState.Value == GameState.SaboteurWon;
    }

    public bool IsPlaying()
    {
        return gameState.Value == GameState.Playing;
    }

    public bool IsRunnerWinner()
    {
        return gameState.Value == GameState.RunnerWon;
    }

    public bool IsSaboteurWinner()
    {
        return gameState.Value == GameState.SaboteurWon;
    }

    public GameState GetGameState()
    {
        return gameState.Value;
    }

    public SoloTestMode GetSoloTestMode()
    {
        return soloTestMode;
    }

    public Transform GetRunnerSpawnPoint()
    {
        return runnerSpawnPoint;
    }

    public Transform GetSaboteurSpawnPoint()
    {
        return saboteurSpawnPoint;
    }

    public void ResetMountainHazard()
    {
        SpikeControlStation[] stations = FindObjectsByType<SpikeControlStation>(FindObjectsSortMode.None);
        foreach (SpikeControlStation station in stations)
        {
            if (station != null)
            {
                station.ResetStation();
            }
        }
    }

    public void ResetWaterHazard()
    {
        WaterSprinkle[] sprinkles = FindObjectsByType<WaterSprinkle>(FindObjectsSortMode.None);
        foreach (WaterSprinkle sprinkle in sprinkles)
        {
            if (sprinkle != null)
            {
                sprinkle.ResetHazard();
            }
        }
    }

    public void ResetWaterRescue()
    {
        if (WaterRescueManager.Instance != null)
        {
            WaterRescueManager.Instance.ResetRescueState();
        }
    }

    public void ResetSeagullDelivery()
    {
        if (SeagullDeliveryManager.Instance != null)
        {
            SeagullDeliveryManager.Instance.ResetDeliveryState();
        }
    }
}
