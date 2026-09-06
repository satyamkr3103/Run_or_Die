using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using Unity.Netcode;
using UnityEngine.InputSystem;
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
    [SerializeField] private TMP_Text waitingStatusText;
    [SerializeField] private TMP_Text roomCodeText;
    [SerializeField] private Button copyRoomCodeButton;
    [SerializeField] private Button startGameButton;

    [Header("Countdown UI (Optional Canvas References)")]
    [SerializeField] private GameObject countdownPanel;
    [SerializeField] private TMP_Text countdownText;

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

        unlockCursorAction = new InputAction(
            "Unlock Cursor",
            InputActionType.Button,
            "<Keyboard>/escape"
        );
        unlockCursorAction.performed += OnUnlockCursor;

        BindUIButtons();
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
    }

    private void OnUnlockCursor(InputAction.CallbackContext context)
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void LockCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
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

        if (gameState.Value == GameState.WaitingForPlayers)
        {
            if (soloTestMode != SoloTestMode.Disabled || (NetworkManager.Singleton != null && NetworkManager.Singleton.ConnectedClientsIds.Count >= 2))
            {
                gameState.Value = GameState.ReadyToStart;
            }
        }
    }

    private void HandleClientDisconnected(ulong clientId)
    {
        if (!IsServer) return;

        if (gameState.Value == GameState.ReadyToStart && soloTestMode == SoloTestMode.Disabled)
        {
            if (NetworkManager.Singleton == null || NetworkManager.Singleton.ConnectedClientsIds.Count < 2)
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
        if (roomCodeText != null)
        {
            string code = RelayManager.Instance != null ? RelayManager.Instance.JoinCode : "";
            roomCodeText.text = !string.IsNullOrEmpty(code) ? code : "Creating...";
        }
    }

    public void CopyRoomCode()
    {
        string code = RelayManager.Instance != null ? RelayManager.Instance.JoinCode : "";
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

        if (gameTimer != null)
        {
            gameTimer.StartTimer();
        }

        countdownCoroutine = null;
    }

    private void UpdateUIState(GameState state)
    {
        switch (state)
        {
            case GameState.WaitingForPlayers:
                if (waitingPanel != null) waitingPanel.SetActive(true);
                if (countdownPanel != null) countdownPanel.SetActive(false);
                if (waitingStatusText != null)
                {
                    waitingStatusText.text = "<color=#FFAA00>Waiting for Saboteur to join (1/2)...</color>";
                }
                if (startGameButton != null)
                {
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
                    waitingStatusText.text = soloTestMode != SoloTestMode.Disabled
                        ? "<color=#00FF88>Solo Test Mode Active! Press START GAME to begin.</color>"
                        : "<color=#00FF88>Saboteur Connected (2/2)! Host can press START GAME.</color>";
                }
                if (startGameButton != null)
                {
                    startGameButton.interactable = IsServer;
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
}
