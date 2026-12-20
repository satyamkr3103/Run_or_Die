using UnityEngine;
using Unity.Netcode;

public class BoulderAbility : MonoBehaviour
{
    [Header("Boulder")]
    [SerializeField] private GameObject boulderPrefab;
    [SerializeField] private float boulderSpeed = 10f;
    [SerializeField] private float boulderLifetime = 12f;

    [Header("Energy")]
    [SerializeField] private float energyCost = 30f;

    [Header("References")]
    [SerializeField] private SaboteurEnergy energy;

    public float EnergyCost => energyCost;
    public float BoulderLifetime => boulderLifetime;

    private void Awake()
    {
        if (energy == null)
        {
            energy = GetComponent<SaboteurEnergy>() ?? GetComponentInParent<SaboteurEnergy>();
        }
    }

    public void Activate(
        Vector3 position,
        Vector3 direction)
    {
        if (GameManager.Instance != null &&
            !GameManager.Instance.IsPlaying())
        {
            return;
        }

        if (boulderPrefab == null)
        {

            return;
        }

        if (energy == null)
        {
            energy = GetComponent<SaboteurEnergy>() ?? GetComponentInParent<SaboteurEnergy>();
        }

        SaboteurAbilityRestriction restriction = GetComponent<SaboteurAbilityRestriction>();
        if (restriction != null && restriction.IsTargetInsideDenialRadius(position))
        {
            return;
        }

        if (energy != null && !energy.TryUseEnergy(energyCost))
        {
            return;
        }

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening && !NetworkManager.Singleton.IsServer)
        {
            return;
        }

        GameObject boulder = Instantiate(
            boulderPrefab,
            position,
            Quaternion.identity
        );

        BoulderDamage damageComp = boulder.GetComponent<BoulderDamage>();
        if (damageComp != null)
        {
            damageComp.SetLifetime(boulderLifetime);
        }

        NetworkObject networkObject = boulder.GetComponent<NetworkObject>();

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
        {
            if (networkObject != null)
            {
                networkObject.Spawn();
            }
        }

        Rigidbody rb = boulder.GetComponent<Rigidbody>();
        if (rb != null)
        {
            Vector3 rollDir = direction.normalized;
            if (rollDir.sqrMagnitude < 0.01f)
            {
                rollDir = Vector3.forward;
            }
            rb.linearVelocity = rollDir * boulderSpeed;
        }
    }
}
