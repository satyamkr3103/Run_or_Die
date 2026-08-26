using UnityEngine;

public class DieOnTrigger : MonoBehaviour
{
    [Tooltip("If true, also triggers death on solid physics collisions in addition to triggers.")]
    [SerializeField] private bool includeCollisions = false;

    private void OnTriggerEnter(Collider other)
    {
        KillPlayer(other.gameObject);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (includeCollisions)
        {
            KillPlayer(collision.gameObject);
        }
    }

    private void KillPlayer(GameObject obj)
    {
        // 1. Check if the object entering is the player (has PlayerHealth)
        PlayerHealth health = obj.GetComponentInParent<PlayerHealth>();

        // 2. If this script is attached to the player, check own PlayerHealth
        if (health == null)
        {
            health = GetComponentInParent<PlayerHealth>();
        }

        // Apply lethal damage to trigger death sequence and game over
        if (health != null)
        {
            health.TakeDamage(9999f);
        }
        else
        {
            // Fallback: If no PlayerHealth found, notify GameManager directly
            NetworkPlayerRole role = obj.GetComponentInParent<NetworkPlayerRole>();
            if (role != null && role.IsRunner() && GameManager.Instance != null)
            {
                GameManager.Instance.RunnerLoses();
            }
        }
    }
}
