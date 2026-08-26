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

        PerformTriggerBomb(targetPosition);
    }

    private void PerformTriggerBomb(Vector3 targetPosition)
    {
        if (energy != null && !energy.TryUseEnergy(energyCost))
            return;

        DestroyableObject targetObj = FindDestroyableNear(targetPosition, searchRadius);

        if (targetObj != null)
        {
            // If already armed, detonate immediately (remote manual trigger)
            TriggerBombTrap existingTrap = targetObj.GetComponent<TriggerBombTrap>();
            if (existingTrap != null && existingTrap.IsArmed)
            {
                existingTrap.Detonate();
                SyncDetonateRpc(targetObj.transform.position);
                return;
            }

            // Arm the target DestroyableObject
            TriggerBombTrap trap = targetObj.gameObject.AddComponent<TriggerBombTrap>();
            trap.Initialize(targetObj, runnerDamage, blastRadius, explosionPrefab, saboteurMarkerPrefab);

            SyncArmObjectRpc(targetObj.transform.position);
        }
        else
        {
            // Standalone trigger bomb landmine at targetPosition
            GameObject trapObj = new GameObject("TriggerBomb_Mine");
            trapObj.transform.position = targetPosition;

            TriggerBombTrap trap = trapObj.AddComponent<TriggerBombTrap>();
            trap.Initialize(null, runnerDamage, blastRadius, explosionPrefab, saboteurMarkerPrefab);

            SyncArmPositionRpc(targetPosition);
        }
    }

    [Rpc(SendTo.Everyone)]
    private void SyncArmObjectRpc(Vector3 objectPos)
    {
        if (IsServer) return; // Server already armed it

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
        if (IsServer) return; // Server already armed it

        GameObject trapObj = new GameObject("TriggerBomb_Mine");
        trapObj.transform.position = position;

        TriggerBombTrap trap = trapObj.AddComponent<TriggerBombTrap>();
        trap.Initialize(null, runnerDamage, blastRadius, explosionPrefab, saboteurMarkerPrefab);
    }

    [Rpc(SendTo.Everyone)]
    private void SyncDetonateRpc(Vector3 position)
    {
        if (explosionPrefab != null)
        {
            GameObject explosion = Instantiate(explosionPrefab, position, Quaternion.identity);
            Destroy(explosion, 3f);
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
