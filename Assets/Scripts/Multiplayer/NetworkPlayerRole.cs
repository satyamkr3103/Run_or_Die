using UnityEngine;
using Unity.Netcode;

public class NetworkPlayerRole : NetworkBehaviour
{
    public NetworkVariable<PlayerRole> Role =
        new NetworkVariable<PlayerRole>(
            PlayerRole.Unknown,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    public NetworkVariable<Unity.Collections.FixedString64Bytes> PlayerName =
        new NetworkVariable<Unity.Collections.FixedString64Bytes>(
            "",
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    public NetworkVariable<Unity.Collections.FixedString64Bytes> PlayerId =
        new NetworkVariable<Unity.Collections.FixedString64Bytes>(
            "",
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        WaterBubblePassThrough.RegisterPlayer(transform);

        Role.OnValueChanged += OnRoleChanged;

        if (IsServer)
        {
            AssignRole();
        }

        if (IsOwner)
        {
            SubmitLocalIdentity();
        }

        ApplyRole(Role.Value);
    }

    private void SubmitLocalIdentity()
    {
        string localName = "";
        bool isRunnerRole = NetworkSessionData.SelectedRole == NetworkRoleChoice.RunnerHost || (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer);

        if (isRunnerRole)
        {
            localName = PlayerPrefs.GetString(PlayerNameManager.PLAYER_PREFS_RUNNER_NAME_KEY, "");
        }
        else
        {
            localName = PlayerPrefs.GetString(PlayerNameManager.PLAYER_PREFS_SABOTEUR_NAME_KEY, "");
        }

        if (string.IsNullOrWhiteSpace(localName) || localName == PlayerNameManager.DEFAULT_RUNNER_NAME || localName == PlayerNameManager.DEFAULT_SABOTEUR_NAME)
        {
            localName = PlayerPrefs.GetString(PlayerNameManager.PLAYER_PREFS_NAME_KEY, "");
        }

        if (string.IsNullOrWhiteSpace(localName))
        {
            localName = isRunnerRole ? PlayerNameManager.DEFAULT_RUNNER_NAME : PlayerNameManager.DEFAULT_SABOTEUR_NAME;
        }

        string localId = "player_" + System.Guid.NewGuid().ToString("N")[..6];

        if (IsServer)
        {
            PlayerName.Value = localName;
            PlayerId.Value = localId;

        }
        else
        {
            SubmitPlayerNameServerRpc(localName, localId);
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void SubmitPlayerNameServerRpc(Unity.Collections.FixedString64Bytes name, Unity.Collections.FixedString64Bytes id, RpcParams rpcParams = default)
    {
        PlayerName.Value = name;
        PlayerId.Value = id;

        if (PlayerNameManager.Instance != null)
        {
            PlayerNameManager.Instance.SyncFromPlayerRole(rpcParams.Receive.SenderClientId, name.ToString(), id.ToString(), Role.Value);
        }
    }

    public override void OnNetworkDespawn()
    {
        WaterBubblePassThrough.UnregisterPlayer(transform);

        Role.OnValueChanged -= OnRoleChanged;

        base.OnNetworkDespawn();
    }

    private void AssignRole()
    {
        bool hostIsSaboteur = NetworkSessionData.SelectedRole == NetworkRoleChoice.SaboteurClient;

        if (GameManager.Instance != null)
        {
            if (GameManager.Instance.GetSoloTestMode() == GameManager.SoloTestMode.SoloSaboteur)
            {
                hostIsSaboteur = true;
            }
            else if (GameManager.Instance.GetSoloTestMode() == GameManager.SoloTestMode.SoloRunner)
            {
                hostIsSaboteur = false;
            }
        }

        if (OwnerClientId == NetworkManager.ServerClientId)
        {
            Role.Value = hostIsSaboteur ? PlayerRole.Saboteur : PlayerRole.Runner;
        }
        else
        {
            Role.Value = hostIsSaboteur ? PlayerRole.Runner : PlayerRole.Saboteur;
        }

    }

    private void OnRoleChanged(
        PlayerRole oldRole,
        PlayerRole newRole)
    {

        ApplyRole(newRole);
    }

    private void ApplyRole(PlayerRole role)
    {
    }

    public bool IsRunner()
    {
        return Role.Value == PlayerRole.Runner;
    }

    public bool IsSaboteur()
    {
        return Role.Value == PlayerRole.Saboteur;
    }
}
