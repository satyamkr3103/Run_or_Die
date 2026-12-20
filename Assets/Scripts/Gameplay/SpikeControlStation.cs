using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;

[DisallowMultipleComponent]
[AddComponentMenu("Gameplay/Spike Control Station")]
public class SpikeControlStation : NetworkBehaviour
{
    [Header("Spike References")]
    [SerializeField] private List<MountainSpike> spikes = new List<MountainSpike>();

    [Header("Warning Camera Shake")]
    [Tooltip("Horizontal radius within which a Runner receives a warning camera shake when a spike is triggered.")]
    [SerializeField] private float runnerWarningShakeRadius = 8f;

    private NetworkVariable<bool> isStationActive =
        new NetworkVariable<bool>(
            true,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    public IReadOnlyList<MountainSpike> Spikes => spikes;
    public bool IsStationActive => isStationActive.Value;
    public float RunnerWarningShakeRadius
    {
        get => runnerWarningShakeRadius;
        set => runnerWarningShakeRadius = value;
    }

    private void Awake()
    {
        AutoDiscoverSpikes();
    }

    private void AutoDiscoverSpikes()
    {
        if (spikes == null || spikes.Count == 0)
        {
            spikes = new List<MountainSpike>(GetComponentsInChildren<MountainSpike>());
            if (spikes.Count == 0)
            {
                spikes = new List<MountainSpike>(FindObjectsByType<MountainSpike>(FindObjectsSortMode.None));
            }
        }

        for (int i = 0; i < spikes.Count; i++)
        {
            if (spikes[i] != null)
            {
                spikes[i].SpikeNumber = i + 1;
            }
        }
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (IsServer)
        {
            isStationActive.Value = true;
        }
    }

    private bool ValidateSaboteurCaller(RpcParams rpcParams)
    {
        if (!IsServer)
            return false;

        if (GameManager.Instance != null && !GameManager.Instance.IsPlaying())
            return false;

        ulong senderClientId = rpcParams.Receive.SenderClientId;

        if (senderClientId == NetworkManager.ServerClientId)
        {
            if (GameManager.Instance != null && GameManager.Instance.GetSoloTestMode() == GameManager.SoloTestMode.SoloRunner)
            {
                return false;
            }
            return true;
        }

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.ConnectedClients.TryGetValue(senderClientId, out NetworkClient client))
        {
            if (client.PlayerObject != null)
            {
                NetworkPlayerRole playerRole = client.PlayerObject.GetComponent<NetworkPlayerRole>();
                if (playerRole != null && playerRole.Role.Value == PlayerRole.Runner)
                {
                    return false;
                }
            }
        }

        return true;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void RequestToggleStationRpc(RpcParams rpcParams = default)
    {
        if (!ValidateSaboteurCaller(rpcParams))
            return;

        isStationActive.Value = !isStationActive.Value;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void RequestTriggerSpikeRpc(int spikeIndex, RpcParams rpcParams = default)
    {
        if (!isStationActive.Value)
            return;

        if (spikeIndex < 0 || spikeIndex >= spikes.Count)
            return;

        MountainSpike targetSpike = spikes[spikeIndex];
        if (targetSpike == null)
            return;

        if (!ValidateSaboteurCaller(rpcParams))
            return;

        if (targetSpike.CurrentState != SpikeState.Underground)
            return;

        TriggerSpikeServer(spikeIndex);
    }

    private void TriggerSpikeServer(int spikeIndex)
    {
        if (spikeIndex < 0 || spikeIndex >= spikes.Count)
            return;

        MountainSpike spike = spikes[spikeIndex];
        if (spike == null)
            return;

        CheckAndSendRunnerWarningShake(spike);

        BroadcastSpikeActivatedRpc(spikeIndex);

        spike.ExecuteSpikeSequence(true);
    }

    private void CheckAndSendRunnerWarningShake(MountainSpike spike)
    {
        if (spike == null)
            return;

        NetworkPlayerRole runner = FindRunnerPlayer();
        if (runner == null)
            return;

        Vector3 runnerPos = runner.transform.position;
        Vector3 spikePos = spike.SurfacePosition;

        float dx = runnerPos.x - spikePos.x;
        float dz = runnerPos.z - spikePos.z;
        float sqrDistance = dx * dx + dz * dz;

        if (sqrDistance <= (runnerWarningShakeRadius * runnerWarningShakeRadius))
        {
            ulong runnerClientId = runner.OwnerClientId;
            BroadcastRunnerWarningShakeRpc(runnerClientId, spikePos);
        }
    }

    private NetworkPlayerRole FindRunnerPlayer()
    {
        NetworkPlayerRole[] players = FindObjectsByType<NetworkPlayerRole>(FindObjectsSortMode.None);
        foreach (NetworkPlayerRole player in players)
        {
            if (player != null && player.IsRunner())
                return player;
        }
        return null;
    }

    [Rpc(SendTo.Everyone)]
    private void BroadcastSpikeActivatedRpc(int spikeIndex)
    {
        if (IsServer)
            return;

        if (spikeIndex >= 0 && spikeIndex < spikes.Count)
        {
            MountainSpike spike = spikes[spikeIndex];
            if (spike != null)
            {
                spike.ExecuteSpikeSequence(false);
            }
        }
    }

    [Rpc(SendTo.Everyone)]
    private void BroadcastRunnerWarningShakeRpc(ulong runnerClientId, Vector3 spikePos)
    {

        if (NetworkManager.Singleton == null || NetworkManager.Singleton.LocalClientId != runnerClientId)
            return;

        NetworkPlayerRole[] players = FindObjectsByType<NetworkPlayerRole>(FindObjectsSortMode.None);
        foreach (NetworkPlayerRole player in players)
        {
            if (player.IsOwner && player.IsRunner())
            {
                CameraShake.ShakeSpikes(spikePos);
                break;
            }
        }
    }

    public void ResetStation()
    {
        if (IsServer)
        {
            isStationActive.Value = true;
        }

        foreach (MountainSpike spike in spikes)
        {
            if (spike != null)
            {
                spike.ResetSpike();
            }
        }
    }
}
