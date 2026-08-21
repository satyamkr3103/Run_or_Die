using UnityEngine;
using Unity.Netcode;

public class BoulderDamage : MonoBehaviour
{
    [SerializeField] private float damage = 30f;

    private bool hasHitPlayer;

    private NetworkObject networkObject;

    private void Awake()
    {
        networkObject =
            GetComponent<NetworkObject>();
    }

    private void OnCollisionEnter(
        Collision collision)
    {
        if (hasHitPlayer)
            return;

        PlayerHealth playerHealth =
            collision.gameObject.GetComponent<PlayerHealth>();

        if (playerHealth == null)
            return;

        hasHitPlayer = true;

        playerHealth.TakeDamage(damage);

        if (networkObject != null &&
            networkObject.IsSpawned)
        {
            networkObject.Despawn();
        }
    }
}