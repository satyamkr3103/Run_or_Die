using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;

public enum SpikeSequenceMode
{
    Sequential,
    Random
}

[DisallowMultipleComponent]
[AddComponentMenu("Gameplay/Spike Control Station")]
public class SpikeControlStation : NetworkBehaviour
{
    [Header("Spike References")]
    [SerializeField] private List<MountainSpike> spikes = new List<MountainSpike>();

    [Header("Sequence Settings")]
    [SerializeField] private SpikeSequenceMode defaultSequenceMode = SpikeSequenceMode.Sequential;
    [SerializeField] private float defaultInterval = 3.0f;
    [SerializeField] private float minInterval = 1.0f;
    [SerializeField] private float maxInterval = 10.0f;

    // Network Variables
    private NetworkVariable<bool> isStationActive =
        new NetworkVariable<bool>(
            true,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private NetworkVariable<bool> isSequenceRunning =
        new NetworkVariable<bool>(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private NetworkVariable<float> spikeInterval =
        new NetworkVariable<float>(
            3.0f,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private NetworkVariable<int> activeSpikeIndex =
        new NetworkVariable<int>(
            -1,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private Coroutine sequenceCoroutine;
    private int currentSequenceStep = 0;

    public IReadOnlyList<MountainSpike> Spikes => spikes;
    public bool IsStationActive => isStationActive.Value;
    public bool IsSequenceRunning => isSequenceRunning.Value;
    public float SpikeInterval => spikeInterval.Value;
    public int ActiveSpikeIndex => activeSpikeIndex.Value;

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

        // Auto-assign spike numbers 1..N based on list order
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
            spikeInterval.Value = defaultInterval;
            isStationActive.Value = true;
            isSequenceRunning.Value = false;
            activeSpikeIndex.Value = -1;
        }
    }

    // ==========================================
    // Saboteur Validation Helper
    // ==========================================
    private bool ValidateSaboteurCaller(RpcParams rpcParams)
    {
        if (!IsServer)
            return false;

        if (GameManager.Instance != null && !GameManager.Instance.IsPlaying())
            return false;

        ulong senderClientId = rpcParams.Receive.SenderClientId;

        if (!NetworkManager.Singleton.ConnectedClients.TryGetValue(senderClientId, out NetworkClient client))
            return false;

        if (client.PlayerObject == null)
            return false;

        NetworkPlayerRole playerRole = client.PlayerObject.GetComponent<NetworkPlayerRole>();
        return playerRole != null && playerRole.IsSaboteur();
    }

    // ==========================================
    // Server RPCs (Commands from Saboteur)
    // ==========================================

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void RequestToggleStationRpc(RpcParams rpcParams = default)
    {
        if (!ValidateSaboteurCaller(rpcParams))
            return;

        isStationActive.Value = !isStationActive.Value;

        if (!isStationActive.Value && isSequenceRunning.Value)
        {
            StopSequenceServer();
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void RequestSetIntervalRpc(float newInterval, RpcParams rpcParams = default)
    {
        if (!ValidateSaboteurCaller(rpcParams))
            return;

        spikeInterval.Value = Mathf.Clamp(newInterval, minInterval, maxInterval);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void RequestStartSequenceRpc(RpcParams rpcParams = default)
    {
        if (!ValidateSaboteurCaller(rpcParams))
            return;

        if (!isStationActive.Value || isSequenceRunning.Value)
            return;

        StartSequenceServer();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void RequestStopSequenceRpc(RpcParams rpcParams = default)
    {
        if (!ValidateSaboteurCaller(rpcParams))
            return;

        if (!isSequenceRunning.Value)
            return;

        StopSequenceServer();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void RequestTriggerSpikeRpc(int spikeIndex, RpcParams rpcParams = default)
    {
        if (!ValidateSaboteurCaller(rpcParams))
            return;

        if (!isStationActive.Value)
            return;

        if (spikeIndex < 0 || spikeIndex >= spikes.Count)
            return;

        MountainSpike targetSpike = spikes[spikeIndex];
        if (targetSpike == null)
            return;

        // Anti-spam protection: Can only trigger when currently Underground
        if (targetSpike.CurrentState != SpikeState.Underground)
            return;

        TriggerSpikeServer(spikeIndex);
    }

    // ==========================================
    // Server Authority Execution
    // ==========================================

    private void StartSequenceServer()
    {
        isSequenceRunning.Value = true;
        currentSequenceStep = 0;

        if (sequenceCoroutine != null)
        {
            StopCoroutine(sequenceCoroutine);
        }

        sequenceCoroutine = StartCoroutine(SequenceLoopRoutine());
    }

    private void StopSequenceServer()
    {
        isSequenceRunning.Value = false;
        activeSpikeIndex.Value = -1;

        if (sequenceCoroutine != null)
        {
            StopCoroutine(sequenceCoroutine);
            sequenceCoroutine = null;
        }
    }

    private IEnumerator SequenceLoopRoutine()
    {
        while (isSequenceRunning.Value)
        {
            if (GameManager.Instance != null && !GameManager.Instance.IsPlaying())
            {
                StopSequenceServer();
                yield break;
            }

            if (spikes.Count == 0)
            {
                yield return new WaitForSeconds(1f);
                continue;
            }

            // Pick next spike index
            int nextIndex = 0;
            if (defaultSequenceMode == SpikeSequenceMode.Sequential)
            {
                nextIndex = currentSequenceStep % spikes.Count;
                currentSequenceStep++;
            }
            else
            {
                nextIndex = Random.Range(0, spikes.Count);
            }

            MountainSpike spike = spikes[nextIndex];
            if (spike != null && spike.CurrentState == SpikeState.Underground)
            {
                TriggerSpikeServer(nextIndex);
            }

            // Wait configured interval between spike activations
            yield return new WaitForSeconds(spikeInterval.Value);
        }
    }

    private void TriggerSpikeServer(int spikeIndex)
    {
        if (spikeIndex < 0 || spikeIndex >= spikes.Count)
            return;

        MountainSpike spike = spikes[spikeIndex];
        if (spike == null)
            return;

        activeSpikeIndex.Value = spikeIndex;

        // Broadcast activation to all clients so they execute 3D audio and emergence
        BroadcastSpikeActivatedRpc(spikeIndex);

        // Server executes spike sequence locally (with damage enabled)
        spike.ExecuteSpikeSequence(true);
    }

    [Rpc(SendTo.Everyone)]
    private void BroadcastSpikeActivatedRpc(int spikeIndex)
    {
        if (IsServer)
            return; // Server already running it directly

        if (spikeIndex >= 0 && spikeIndex < spikes.Count)
        {
            MountainSpike spike = spikes[spikeIndex];
            if (spike != null)
            {
                spike.ExecuteSpikeSequence(false);
            }
        }
    }

    // ==========================================
    // Round Reset / Rematch Hook
    // ==========================================

    public void ResetStation()
    {
        if (sequenceCoroutine != null)
        {
            StopCoroutine(sequenceCoroutine);
            sequenceCoroutine = null;
        }

        if (IsServer)
        {
            isSequenceRunning.Value = false;
            activeSpikeIndex.Value = -1;
            spikeInterval.Value = defaultInterval;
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
