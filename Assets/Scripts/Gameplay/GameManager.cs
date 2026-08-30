using UnityEngine;
using Unity.Netcode;
using UnityEngine.InputSystem;

public class GameManager : NetworkBehaviour
{
    public static GameManager Instance { get; private set; }

    public enum GameState
    {
        Playing,
        RunnerWon,
        SaboteurWon
    }

    [Header("Spawn Points")]
    [SerializeField] private Transform runnerSpawnPoint;
    [SerializeField] private Transform saboteurSpawnPoint;

    private NetworkVariable<GameState> gameState =
        new NetworkVariable<GameState>(
            GameState.Playing,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private GameTimer gameTimer;
    private InputAction unlockCursorAction;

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
    }

    private void OnEnable()
    {
        unlockCursorAction?.Enable();
    }

    private void OnDisable()
    {
        unlockCursorAction?.Disable();
    }

    public override void OnDestroy()
    {
        if (unlockCursorAction == null)
        {
            base.OnDestroy();
            return;
        }

        unlockCursorAction.performed -= OnUnlockCursor;
        unlockCursorAction.Dispose();
        base.OnDestroy();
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

        if (gameTimer == null)
        {
            enabled = false;
            return;
        }

        LockCursor();

        if (!IsServer)
            return;

        gameState.Value = GameState.Playing;
    }

    public void RunnerWins()
    {
        if (!IsServer || !IsPlaying())
            return;

        gameState.Value = GameState.RunnerWon;

        gameTimer.StopTimer();
    }

    public void RunnerLoses()
    {
        if (!IsServer || !IsPlaying())
            return;

        gameState.Value = GameState.SaboteurWon;

        gameTimer.StopTimer();
    }

    public bool IsGameOver()
    {
        return gameState.Value != GameState.Playing;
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
