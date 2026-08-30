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
        PlayerHealth health = obj.GetComponentInParent<PlayerHealth>();

        if (health == null)
        {
            health = GetComponentInParent<PlayerHealth>();
        }

        if (health != null)
        {
            health.TakeDamage(9999f);
        }
        else
        {
            NetworkPlayerRole role = obj.GetComponentInParent<NetworkPlayerRole>();
            if (role != null && role.IsRunner() && GameManager.Instance != null)
            {
                GameManager.Instance.RunnerLoses();
            }
        }
    }
}
