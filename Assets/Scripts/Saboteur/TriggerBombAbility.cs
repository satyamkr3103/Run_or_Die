using UnityEngine;
using Unity.Netcode;

public class TriggerBombAbility : NetworkBehaviour
{
    [Header("Energy & Cooldown")]
    [SerializeField] private float energyCost = 20f;

    [Header("Targeting & Blast")]
    [SerializeField] private float searchRadius = 6f;
    [SerializeField] private float blastRadius = 5f;
    [SerializeField] private float runnerDamage = 45f;

    [Header("Visuals")]
    [SerializeField] private GameObject explosionPrefab;
    [SerializeField] private GameObject saboteurMarkerPrefab;

    [Header("References")]
    [SerializeField] private SaboteurEnergy energy;

    public NetworkVariable<bool> HasBeenUsedThisRound = new NetworkVariable<bool>(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private bool localOfflineUsed = false;

    public bool HasUsedThisRound
    {
        get
        {
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening && IsSpawned)
            {
                return HasBeenUsedThisRound.Value;
            }
            return localOfflineUsed;
        }
    }

    public float EnergyCost => energyCost;

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        if (IsServer)
        {
            HasBeenUsedThisRound.Value = false;
        }
    }

    private void Awake()
    {
        if (energy == null)
        {
            energy = GetComponent<SaboteurEnergy>();
        }
    }

    public void ResetUsage()
    {
        localOfflineUsed = false;
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening && IsSpawned && IsServer)
        {
            HasBeenUsedThisRound.Value = false;
        }
    }

    public void Activate(Vector3 targetPosition)
    {
        if (GameManager.Instance != null && !GameManager.Instance.IsPlaying())
            return;

        if (HasUsedThisRound)
        {

            return;
        }

        if (IsServer || NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening)
        {
            PerformTriggerBomb(targetPosition);
        }
        else
        {
            RequestTriggerBombRpc(targetPosition);
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestTriggerBombRpc(Vector3 targetPosition)
    {
        if (GameManager.Instance != null && !GameManager.Instance.IsPlaying())
            return;

        if (HasUsedThisRound)
            return;

        PerformTriggerBomb(targetPosition);
    }

    private void PerformTriggerBomb(Vector3 targetPosition)
    {
        if (HasUsedThisRound)
            return;

        SaboteurAbilityRestriction restriction = GetComponent<SaboteurAbilityRestriction>();
        if (restriction != null && restriction.IsTargetInsideDenialRadius(targetPosition))
        {
            return;
        }

        if (energy != null && !energy.TryUseEnergy(energyCost))
            return;

        DestroyableObject targetObj = FindDestroyableNear(targetPosition, searchRadius);

        if (targetObj != null)
        {
            TriggerBombTrap existingTrap = targetObj.GetComponent<TriggerBombTrap>();
            if (existingTrap != null && existingTrap.IsArmed)
            {
                existingTrap.Detonate();
                SyncDetonateRpc(targetObj.transform.position);
                return;
            }

            TriggerBombTrap trap = targetObj.gameObject.AddComponent<TriggerBombTrap>();
            trap.Initialize(targetObj, runnerDamage, blastRadius, explosionPrefab, saboteurMarkerPrefab);

            MarkUsed();
            SyncArmObjectRpc(targetObj.transform.position);
        }
        else
        {
            GameObject trapObj = new GameObject("TriggerBomb_Mine");
            trapObj.transform.position = targetPosition;

            TriggerBombTrap trap = trapObj.AddComponent<TriggerBombTrap>();
            trap.Initialize(null, runnerDamage, blastRadius, explosionPrefab, saboteurMarkerPrefab);

            MarkUsed();
            SyncArmPositionRpc(targetPosition);
        }
    }

    private void MarkUsed()
    {
        localOfflineUsed = true;
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening && IsSpawned && IsServer)
        {
            HasBeenUsedThisRound.Value = true;
        }
    }

    [Rpc(SendTo.Everyone)]
    private void SyncArmObjectRpc(Vector3 objectPos)
    {
        if (IsServer) return;

        DestroyableObject targetObj = FindDestroyableNear(objectPos, 1.5f);
        if (targetObj != null)
        {
            TriggerBombTrap trap = targetObj.GetComponent<TriggerBombTrap>() ?? targetObj.gameObject.AddComponent<TriggerBombTrap>();
            trap.Initialize(targetObj, runnerDamage, blastRadius, explosionPrefab, saboteurMarkerPrefab);
        }
    }

    [Rpc(SendTo.Everyone)]
    private void SyncArmPositionRpc(Vector3 position)
    {
        if (IsServer) return;

        GameObject trapObj = new GameObject("TriggerBomb_Mine");
        trapObj.transform.position = position;

        TriggerBombTrap trap = trapObj.AddComponent<TriggerBombTrap>();
        trap.Initialize(null, runnerDamage, blastRadius, explosionPrefab, saboteurMarkerPrefab);
    }

    public void BroadcastDetonate(Vector3 position)
    {
        if (IsServer)
        {
            SyncDetonateRpc(position);
        }
    }

    [Rpc(SendTo.Everyone)]
    private void SyncDetonateRpc(Vector3 position)
    {
        if (!IsServer && explosionPrefab != null)
        {
            GameObject explosion = Instantiate(explosionPrefab, position, Quaternion.identity);
            Destroy(explosion, 3f);
        }

        if (!IsServer)
        {
            TriggerBombTrap[] allTraps = FindObjectsByType<TriggerBombTrap>(FindObjectsSortMode.None);
            foreach (TriggerBombTrap trap in allTraps)
            {
                if (trap != null && Vector3.Distance(trap.transform.position, position) <= blastRadius + 1.0f)
                {
                    trap.CleanupLocalTrap();
                }
            }
        }
    }

    private DestroyableObject FindDestroyableNear(Vector3 position, float radius)
    {
        Collider[] hits = Physics.OverlapSphere(position, radius, Physics.AllLayers, QueryTriggerInteraction.Collide);
        DestroyableObject closest = null;
        float closestDist = float.MaxValue;

        foreach (Collider hit in hits)
        {
            DestroyableObject destroyable = hit.GetComponentInParent<DestroyableObject>();
            if (destroyable != null)
            {
                float dist = Vector3.Distance(hit.transform.position, position);
                if (dist < closestDist)
                {
                    closestDist = dist;
                    closest = destroyable;
                }
            }
        }

        if (closest == null)
        {
            DestroyableObject[] allObjects = FindObjectsByType<DestroyableObject>(FindObjectsSortMode.None);
            foreach (DestroyableObject obj in allObjects)
            {
                float dist = Vector3.Distance(obj.transform.position, position);
                if (dist < radius && dist < closestDist)
                {
                    closestDist = dist;
                    closest = obj;
                }
            }
        }

        return closest;
    }
}
