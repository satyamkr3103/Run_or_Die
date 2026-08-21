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
        SaboteurWon,
        RematchWaiting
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

    private NetworkVariable<int> rematchReadyCount =
        new NetworkVariable<int>(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private GameTimer gameTimer;
    private InputAction unlockCursorAction;

    private bool runnerReady;
    private bool saboteurReady;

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
        rematchReadyCount.Value = 0;

        runnerReady = false;
        saboteurReady = false;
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

    public void RequestRematch()
    {
        if (IsServer)
        {
            RegisterRematch(
                NetworkManager.Singleton.LocalClientId
            );

            return;
        }

        RequestRematchRpc();
    }

    [Rpc(
        SendTo.Server,
        InvokePermission = RpcInvokePermission.Everyone
    )]
    private void RequestRematchRpc(
        RpcParams rpcParams = default)
    {
        RegisterRematch(
            rpcParams.Receive.SenderClientId
        );
    }

    private void RegisterRematch(ulong clientId)
    {
        if (!IsServer || !IsGameOver())
            return;

        NetworkPlayerRole playerRole =
            FindPlayerRole(clientId);

        if (playerRole == null)
            return;

        if (playerRole.IsRunner())
        {
            runnerReady = true;
        }
        else if (playerRole.IsSaboteur())
        {
            saboteurReady = true;
        }
        else
        {
            return;
        }

        UpdateRematchReadyCount();

        if (runnerReady && saboteurReady)
        {
            RestartRound();
        }
        else
        {
            gameState.Value = GameState.RematchWaiting;
        }
    }

    private void UpdateRematchReadyCount()
    {
        rematchReadyCount.Value =
            (runnerReady ? 1 : 0) +
            (saboteurReady ? 1 : 0);
    }

    private NetworkPlayerRole FindPlayerRole(
        ulong clientId)
    {
        if (!NetworkManager.Singleton.ConnectedClients
            .TryGetValue(
                clientId,
                out NetworkClient client))
        {
            return null;
        }

        if (client.PlayerObject == null)
            return null;

        return client.PlayerObject
            .GetComponent<NetworkPlayerRole>();
    }

    private void RestartRound()
    {
        if (!IsServer)
            return;

        runnerReady = false;
        saboteurReady = false;

        rematchReadyCount.Value = 0;

        ResetPlayers();
        ResetLevel();
        ResetTimer();

        gameState.Value = GameState.Playing;
    }

    private void ResetLevel()
    {
        FinishZone finishZone =
            FindFirstObjectByType<FinishZone>();

        if (finishZone != null)
        {
            finishZone.ResetFinish();
        }

        DestroyablePair[] destroyablePairs =
            FindObjectsByType<DestroyablePair>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None
            );

        foreach (DestroyablePair pair in destroyablePairs)
        {
            if (pair != null)
            {
                pair.ResetPair();
            }
        }
    }

    private void ResetPlayers()
    {
        foreach (
            NetworkClient client
            in NetworkManager.Singleton.ConnectedClientsList)
        {
            if (client.PlayerObject == null)
                continue;

            NetworkPlayerRole player =
                client.PlayerObject
                    .GetComponent<NetworkPlayerRole>();

            if (player == null)
                continue;

            if (player.IsRunner())
            {
                MovePlayerToSpawn(
                    player,
                    runnerSpawnPoint
                );

                ResetRunner(player);
            }
            else if (player.IsSaboteur())
            {
                MovePlayerToSpawn(
                    player,
                    saboteurSpawnPoint
                );

                ResetSaboteur(player);
            }
        }
    }

    private void MovePlayerToSpawn(
        NetworkPlayerRole player,
        Transform spawnPoint)
    {
        if (spawnPoint == null)
            return;

        player.transform.SetPositionAndRotation(
            spawnPoint.position,
            spawnPoint.rotation
        );
    }

    private void ResetRunner(
        NetworkPlayerRole player)
    {
        Rigidbody rb =
            player.GetComponent<Rigidbody>();

        if (rb != null)
        {
            rb.isKinematic = false;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        PlayerHealth health =
            player.GetComponent<PlayerHealth>();

        if (health != null)
        {
            health.ResetHealth();
        }

        RunnerShield shield =
            player.GetComponent<RunnerShield>();

        if (shield != null)
        {
            shield.ResetShield();
        }

        PlayerDeath death =
            player.GetComponent<PlayerDeath>();

        if (death != null)
        {
            death.ResetDeath();
        }

        LuffyGrapple grapple =
            player.GetComponent<LuffyGrapple>();

        if (grapple != null)
        {
            grapple.ResetGrapple();
        }
    }

    private void ResetSaboteur(
        NetworkPlayerRole player)
    {
        Rigidbody rb =
            player.GetComponent<Rigidbody>();

        if (rb != null)
        {
            rb.isKinematic = false;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        SaboteurEnergy energy =
            player.GetComponent<SaboteurEnergy>();

        if (energy != null)
        {
            energy.ResetEnergy();
        }

        SaboteurAbilityManager abilityManager =
            player.GetComponent<SaboteurAbilityManager>();

        if (abilityManager != null)
        {
            abilityManager.ResetCooldown();
        }
    }

    private void ResetTimer()
    {
        if (!IsServer)
            return;

        gameTimer.ResetTimer();
    }

    public int GetRematchReadyCount()
    {
        return rematchReadyCount.Value;
    }

    public bool IsRunnerReady()
    {
        return runnerReady;
    }

    public bool IsSaboteurReady()
    {
        return saboteurReady;
    }
}