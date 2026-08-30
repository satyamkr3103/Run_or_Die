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

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        Role.OnValueChanged += OnRoleChanged;

        if (IsServer)
        {
            AssignRole();
        }

        ApplyRole(Role.Value);
    }

    public override void OnNetworkDespawn()
    {
        Role.OnValueChanged -= OnRoleChanged;

        base.OnNetworkDespawn();
    }

    private void AssignRole()
    {
        bool hostIsSaboteur = NetworkSessionData.SelectedRole == NetworkRoleChoice.SaboteurClient;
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
