using System;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

public class PlayerNameManager : NetworkBehaviour
{
    public static PlayerNameManager Instance { get; private set; }

    public const string PLAYER_PREFS_NAME_KEY = "SavedPlayerName";
    public const string PLAYER_PREFS_RUNNER_NAME_KEY = "SavedRunnerName";
    public const string PLAYER_PREFS_SABOTEUR_NAME_KEY = "SavedSaboteurName";
    public const string DEFAULT_RUNNER_NAME = "Runner";
    public const string DEFAULT_SABOTEUR_NAME = "Saboteur";

    public NetworkVariable<FixedString64Bytes> RunnerName = new NetworkVariable<FixedString64Bytes>(DEFAULT_RUNNER_NAME, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public NetworkVariable<FixedString64Bytes> SaboteurName =
        new NetworkVariable<FixedString64Bytes>(
            DEFAULT_SABOTEUR_NAME,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    public NetworkVariable<FixedString64Bytes> RunnerPlayerId =
        new NetworkVariable<FixedString64Bytes>(
            "",
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    public NetworkVariable<FixedString64Bytes> SaboteurPlayerId =
        new NetworkVariable<FixedString64Bytes>(
            "",
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    public event Action<string, string> OnNamesChanged;

    private string localPlayerName = "";
    private string savedRunnerName = "";
    private string savedSaboteurName = "";

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        LoadNames();
    }

    private void LoadNames()
    {
        localPlayerName = PlayerPrefs.GetString(PLAYER_PREFS_NAME_KEY, "");
        savedRunnerName = PlayerPrefs.GetString(PLAYER_PREFS_RUNNER_NAME_KEY, "");
        savedSaboteurName = PlayerPrefs.GetString(PLAYER_PREFS_SABOTEUR_NAME_KEY, "");

        if (string.IsNullOrWhiteSpace(savedRunnerName))
        {
            savedRunnerName = !string.IsNullOrWhiteSpace(localPlayerName) ? localPlayerName : DEFAULT_RUNNER_NAME;
        }

        if (string.IsNullOrWhiteSpace(savedSaboteurName))
        {
            savedSaboteurName = DEFAULT_SABOTEUR_NAME;
        }

        if (string.IsNullOrWhiteSpace(localPlayerName))
        {
            localPlayerName = "Player_" + UnityEngine.Random.Range(100, 999);
            PlayerPrefs.SetString(PLAYER_PREFS_NAME_KEY, localPlayerName);
            PlayerPrefs.Save();
        }
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        RunnerName.OnValueChanged += HandleNameChanged;
        SaboteurName.OnValueChanged += HandleNameChanged;

        SendLocalNameToNetwork();
    }

    public override void OnNetworkDespawn()
    {
        RunnerName.OnValueChanged -= HandleNameChanged;
        SaboteurName.OnValueChanged -= HandleNameChanged;

        base.OnNetworkDespawn();
    }

    private void HandleNameChanged(FixedString64Bytes oldVal, FixedString64Bytes newVal)
    {
        OnNamesChanged?.Invoke(RunnerName.Value.ToString(), SaboteurName.Value.ToString());
    }

    public void SendLocalNameToNetwork()
    {
        if (!IsSpawned) return;

        bool isRunner = IsLocalPlayerRunner();
        string nameToSend = isRunner ? GetSavedRunnerName() : GetSavedSaboteurName();
        if (string.IsNullOrWhiteSpace(nameToSend) || nameToSend == DEFAULT_RUNNER_NAME || nameToSend == DEFAULT_SABOTEUR_NAME)
        {
            nameToSend = GetLocalPlayerName();
        }

        string localId = "player_" + Guid.NewGuid().ToString("N")[..6];
        PlayerRole role = isRunner ? PlayerRole.Runner : PlayerRole.Saboteur;

        if (IsServer)
        {
            AssignPlayerNameServer(NetworkManager.Singleton.LocalClientId, nameToSend, localId, role);

            string savedR = PlayerPrefs.GetString(PLAYER_PREFS_RUNNER_NAME_KEY, "");
            string savedS = PlayerPrefs.GetString(PLAYER_PREFS_SABOTEUR_NAME_KEY, "");

            if (!string.IsNullOrWhiteSpace(savedR) && RunnerName.Value == DEFAULT_RUNNER_NAME)
            {
                RunnerName.Value = savedR;
            }

            if (!string.IsNullOrWhiteSpace(savedS) && SaboteurName.Value == DEFAULT_SABOTEUR_NAME)
            {
                SaboteurName.Value = savedS;
            }
        }
        else
        {
            SubmitNameServerRpc(nameToSend, localId, role);
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void SubmitNameServerRpc(FixedString64Bytes name, FixedString64Bytes authId, PlayerRole role = PlayerRole.Unknown, RpcParams rpcParams = default)
    {
        ulong senderClientId = rpcParams.Receive.SenderClientId;
        AssignPlayerNameServer(senderClientId, name.ToString(), authId.ToString(), role);
    }

    private void AssignPlayerNameServer(ulong clientId, string playerName, string authId, PlayerRole preferredRole = PlayerRole.Unknown)
    {
        if (!IsServer) return;

        if (string.IsNullOrWhiteSpace(playerName))
        {
            playerName = "Player_" + clientId;
        }

        bool isRunner = true;

        if (preferredRole == PlayerRole.Runner)
        {
            isRunner = true;
        }
        else if (preferredRole == PlayerRole.Saboteur)
        {
            isRunner = false;
        }
        else
        {
            bool roleResolved = false;
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.ConnectedClients.TryGetValue(clientId, out var client))
            {
                if (client.PlayerObject != null)
                {
                    NetworkPlayerRole roleComponent = client.PlayerObject.GetComponent<NetworkPlayerRole>();
                    if (roleComponent != null && roleComponent.Role.Value != PlayerRole.Unknown)
                    {
                        isRunner = roleComponent.IsRunner();
                        roleResolved = true;
                    }
                }
            }

            if (!roleResolved)
            {
                bool hostIsSaboteur = NetworkSessionData.SelectedRole == NetworkRoleChoice.SaboteurClient;
                if (GameManager.Instance != null)
                {
                    if (GameManager.Instance.GetSoloTestMode() == GameManager.SoloTestMode.SoloSaboteur)
                        hostIsSaboteur = true;
                    else if (GameManager.Instance.GetSoloTestMode() == GameManager.SoloTestMode.SoloRunner)
                        hostIsSaboteur = false;
                }

                if (clientId == NetworkManager.ServerClientId)
                {
                    isRunner = !hostIsSaboteur;
                }
                else
                {
                    isRunner = hostIsSaboteur;
                }
            }
        }

        if (isRunner)
        {
            RunnerName.Value = playerName;
            RunnerPlayerId.Value = authId ?? "";

        }
        else
        {
            SaboteurName.Value = playerName;
            SaboteurPlayerId.Value = authId ?? "";

        }

        OnNamesChanged?.Invoke(RunnerName.Value.ToString(), SaboteurName.Value.ToString());
    }

    public void SyncFromPlayerRole(ulong clientId, string playerName, string authId, PlayerRole role)
    {
        if (!IsServer) return;
        AssignPlayerNameServer(clientId, playerName, authId, role);
    }

    public string GetLocalPlayerName()
    {
        if (string.IsNullOrWhiteSpace(localPlayerName))
        {
            LoadNames();
        }
        return localPlayerName;
    }

    public string GetSavedRunnerName()
    {
        if (string.IsNullOrWhiteSpace(savedRunnerName))
        {
            LoadNames();
        }
        return savedRunnerName;
    }

    public string GetSavedSaboteurName()
    {
        if (string.IsNullOrWhiteSpace(savedSaboteurName))
        {
            LoadNames();
        }
        return savedSaboteurName;
    }

    public void SetLocalPlayerName(string newName)
    {
        if (string.IsNullOrWhiteSpace(newName))
            return;

        localPlayerName = newName.Trim();
        PlayerPrefs.SetString(PLAYER_PREFS_NAME_KEY, localPlayerName);
        PlayerPrefs.Save();

        if (IsLocalPlayerRunner())
        {
            SetRunnerName(localPlayerName);
        }
        else
        {
            SetSaboteurName(localPlayerName);
        }
    }

    public void SetRunnerName(string newName)
    {
        if (string.IsNullOrWhiteSpace(newName))
            return;

        savedRunnerName = newName.Trim();
        PlayerPrefs.SetString(PLAYER_PREFS_RUNNER_NAME_KEY, savedRunnerName);
        PlayerPrefs.Save();

        if (IsSpawned)
        {
            if (IsServer)
            {
                RunnerName.Value = savedRunnerName;
                OnNamesChanged?.Invoke(RunnerName.Value.ToString(), SaboteurName.Value.ToString());
            }
            else if (IsLocalPlayerRunner())
            {
                SubmitNameServerRpc(savedRunnerName, RunnerPlayerId.Value, PlayerRole.Runner);
            }
        }
    }

    public void SetSaboteurName(string newName)
    {
        if (string.IsNullOrWhiteSpace(newName))
            return;

        savedSaboteurName = newName.Trim();
        PlayerPrefs.SetString(PLAYER_PREFS_SABOTEUR_NAME_KEY, savedSaboteurName);
        PlayerPrefs.Save();

        if (IsSpawned)
        {
            if (IsServer)
            {
                SaboteurName.Value = savedSaboteurName;
                OnNamesChanged?.Invoke(RunnerName.Value.ToString(), SaboteurName.Value.ToString());
            }
            else if (!IsLocalPlayerRunner())
            {
                SubmitNameServerRpc(savedSaboteurName, SaboteurPlayerId.Value, PlayerRole.Saboteur);
            }
        }
    }

    public bool IsLocalPlayerRunner()
    {
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.LocalClient != null && NetworkManager.Singleton.LocalClient.PlayerObject != null)
        {
            NetworkPlayerRole role = NetworkManager.Singleton.LocalClient.PlayerObject.GetComponent<NetworkPlayerRole>();
            if (role != null && role.Role.Value != PlayerRole.Unknown)
            {
                return role.IsRunner();
            }
        }

        if (GameManager.Instance != null && GameManager.Instance.GetSoloTestMode() != GameManager.SoloTestMode.Disabled)
        {
            return GameManager.Instance.GetSoloTestMode() == GameManager.SoloTestMode.SoloRunner;
        }

        if (NetworkSessionData.SelectedRole == NetworkRoleChoice.SaboteurClient)
        {
            return false;
        }

        return NetworkManager.Singleton == null || NetworkManager.Singleton.IsServer || NetworkSessionData.SelectedRole == NetworkRoleChoice.RunnerHost;
    }

    public bool IsLocalPlayerSaboteur()
    {
        return !IsLocalPlayerRunner();
    }

    public string GetRunnerName()
    {
        string name = RunnerName.Value.ToString();
        if (!string.IsNullOrWhiteSpace(name) && name != DEFAULT_RUNNER_NAME)
        {
            return name;
        }

        NetworkPlayerRole[] allRoles = FindObjectsByType<NetworkPlayerRole>(FindObjectsSortMode.None);
        foreach (var role in allRoles)
        {
            if (role != null && role.IsRunner() && !string.IsNullOrWhiteSpace(role.PlayerName.Value.ToString()))
            {
                return role.PlayerName.Value.ToString();
            }
        }

        string saved = PlayerPrefs.GetString(PLAYER_PREFS_RUNNER_NAME_KEY, "");
        if (!string.IsNullOrWhiteSpace(saved) && saved != DEFAULT_RUNNER_NAME)
        {
            return saved;
        }

        if (IsLocalPlayerRunner())
        {
            string local = GetLocalPlayerName();
            if (!string.IsNullOrWhiteSpace(local) && local != DEFAULT_RUNNER_NAME && local != DEFAULT_SABOTEUR_NAME)
            {
                return local;
            }
        }

        return !string.IsNullOrWhiteSpace(name) ? name : DEFAULT_RUNNER_NAME;
    }

    public string GetSaboteurName()
    {
        string name = SaboteurName.Value.ToString();
        if (!string.IsNullOrWhiteSpace(name) && name != DEFAULT_SABOTEUR_NAME)
        {
            return name;
        }

        NetworkPlayerRole[] allRoles = FindObjectsByType<NetworkPlayerRole>(FindObjectsSortMode.None);
        foreach (var role in allRoles)
        {
            if (role != null && role.IsSaboteur() && !string.IsNullOrWhiteSpace(role.PlayerName.Value.ToString()))
            {
                return role.PlayerName.Value.ToString();
            }
        }

        string saved = PlayerPrefs.GetString(PLAYER_PREFS_SABOTEUR_NAME_KEY, "");
        if (!string.IsNullOrWhiteSpace(saved) && saved != DEFAULT_SABOTEUR_NAME)
        {
            return saved;
        }

        if (!IsLocalPlayerRunner())
        {
            string local = GetLocalPlayerName();
            if (!string.IsNullOrWhiteSpace(local) && local != DEFAULT_RUNNER_NAME && local != DEFAULT_SABOTEUR_NAME)
            {
                return local;
            }
        }

        return !string.IsNullOrWhiteSpace(name) ? name : DEFAULT_SABOTEUR_NAME;
    }

    public string GetRunnerPlayerId()
    {
        return RunnerPlayerId.Value.ToString();
    }

    public string GetSaboteurPlayerId()
    {
        return SaboteurPlayerId.Value.ToString();
    }

    public string GetNameForRole(PlayerRole role)
    {
        return role == PlayerRole.Saboteur ? GetSaboteurName() : GetRunnerName();
    }

    public string GetPlayerIdForRole(PlayerRole role)
    {
        return role == PlayerRole.Saboteur ? GetSaboteurPlayerId() : GetRunnerPlayerId();
    }
}
