using UnityEngine;
using Unity.Netcode;

public class TriggerBombAbility : NetworkBehaviour
{
    [Header("Energy & Cooldown")]
    [SerializeField] private float energyCost = 20f;

    [Header("Targeting")]
    [SerializeField] private LayerMask bridgeLayers = ~0;
    [SerializeField] private float searchRadius = 4f;

    [Header("References")]
    [SerializeField] private SaboteurEnergy energy;

    private void Awake()
    {
        if (energy == null)
        {
            energy = GetComponent<SaboteurEnergy>();
        }
    }

    public void Activate(Vector3 targetPosition)
    {
        if (GameManager.Instance != null && !GameManager.Instance.IsPlaying())
            return;

        if (FindTargetBridge(targetPosition, out DestroyablePair pair, out int bridgeIndex))
        {
            if (IsServer)
            {
                ApplyTriggerBomb(pair, bridgeIndex);
            }
            else
            {
                NetworkObject netObj = pair.GetComponent<NetworkObject>();
                if (netObj != null)
                {
                    RequestTriggerBombRpc(netObj.NetworkObjectId, bridgeIndex);
                }
                else
                {
                    RequestTriggerBombByPositionRpc(targetPosition);
                }
            }
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestTriggerBombRpc(ulong pairNetworkId, int bridgeIndex)
    {
        if (GameManager.Instance != null && !GameManager.Instance.IsPlaying())
            return;

        if (!NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(pairNetworkId, out NetworkObject netObj))
            return;

        DestroyablePair pair = netObj.GetComponent<DestroyablePair>();
        if (pair == null)
            return;

        ApplyTriggerBomb(pair, bridgeIndex);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestTriggerBombByPositionRpc(Vector3 position)
    {
        if (GameManager.Instance != null && !GameManager.Instance.IsPlaying())
            return;

        if (FindTargetBridge(position, out DestroyablePair pair, out int bridgeIndex))
        {
            ApplyTriggerBomb(pair, bridgeIndex);
        }
    }

    private void ApplyTriggerBomb(DestroyablePair pair, int bridgeIndex)
    {
        if (!IsServer || pair == null)
            return;

        if (energy != null && !energy.TryUseEnergy(energyCost))
            return;

        pair.ArmTriggerBomb(bridgeIndex);
        SyncTriggerBombRpc(pair.transform.position, bridgeIndex);
    }

    [Rpc(SendTo.Everyone)]
    private void SyncTriggerBombRpc(Vector3 pairPos, int bridgeIndex)
    {
        DestroyablePair[] pairs = FindObjectsByType<DestroyablePair>(FindObjectsSortMode.None);
        foreach (DestroyablePair pair in pairs)
        {
            if (Vector3.Distance(pair.transform.position, pairPos) < 1f)
            {
                pair.ArmTriggerBomb(bridgeIndex);
                break;
            }
        }
    }

    private bool FindTargetBridge(Vector3 position, out DestroyablePair foundPair, out int foundIndex)
    {
        foundPair = null;
        foundIndex = 0;

        Collider[] hits = Physics.OverlapSphere(position, searchRadius, bridgeLayers, QueryTriggerInteraction.Collide);
        float closestDist = float.MaxValue;

        foreach (Collider hit in hits)
        {
            DestroyableObject destroyable = hit.GetComponentInParent<DestroyableObject>();
            if (destroyable != null)
            {
                DestroyablePair pair = destroyable.GetComponentInParent<DestroyablePair>() ?? FindPairForDestroyable(destroyable);
                if (pair != null)
                {
                    int index = (pair.ObjectB == destroyable) ? 1 : 0;
                    float dist = Vector3.Distance(hit.transform.position, position);
                    if (dist < closestDist)
                    {
                        closestDist = dist;
                        foundPair = pair;
                        foundIndex = index;
                    }
                }
            }
        }

        if (foundPair == null)
        {
            DestroyablePair[] allPairs = FindObjectsByType<DestroyablePair>(FindObjectsSortMode.None);
            foreach (DestroyablePair pair in allPairs)
            {
                if (pair.ObjectA != null)
                {
                    float distA = Vector3.Distance(pair.ObjectA.transform.position, position);
                    if (distA < searchRadius && distA < closestDist)
                    {
                        closestDist = distA;
                        foundPair = pair;
                        foundIndex = 0;
                    }
                }

                if (pair.ObjectB != null)
                {
                    float distB = Vector3.Distance(pair.ObjectB.transform.position, position);
                    if (distB < searchRadius && distB < closestDist)
                    {
                        closestDist = distB;
                        foundPair = pair;
                        foundIndex = 1;
                    }
                }
            }
        }

        return foundPair != null;
    }

    private DestroyablePair FindPairForDestroyable(DestroyableObject destroyable)
    {
        DestroyablePair[] allPairs = FindObjectsByType<DestroyablePair>(FindObjectsSortMode.None);
        foreach (DestroyablePair pair in allPairs)
        {
            if (pair.ObjectA == destroyable || pair.ObjectB == destroyable)
                return pair;
        }
        return null;
    }
}
