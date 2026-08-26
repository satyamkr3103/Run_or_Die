using UnityEngine;

public class DieOnLayerTouch : MonoBehaviour
{
    [Tooltip("Layer mask that causes death when touched (Default is Everything).")]
    [SerializeField] private LayerMask deathLayerMask = ~0;

    private void OnTriggerEnter(Collider other)
    {
        CheckAndKill(other.gameObject);
    }

    private void OnCollisionEnter(Collision collision)
    {
        CheckAndKill(collision.gameObject);
    }

    private void CheckAndKill(GameObject hitObject)
    {
        // Check if the touched object matches the death layer
        if ((deathLayerMask.value & (1 << hitObject.layer)) == 0)
            return;

        // Find PlayerHealth on either object
        PlayerHealth health = hitObject.GetComponentInParent<PlayerHealth>() ?? GetComponentInParent<PlayerHealth>();
        if (health != null)
        {
            health.TakeDamage(9999f);
        }
    }
}
