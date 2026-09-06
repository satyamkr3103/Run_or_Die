using UnityEngine;

/// <summary>
/// Marks a fixed respawn location on the map for the Runner to spawn at after water rescue.
/// The closest fixed point to where the player fell into the water will be chosen.
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("Gameplay/Fixed Respawn Point")]
public class FixedRespawnPoint : MonoBehaviour
{
    [Tooltip("Optional name or description for this respawn point (e.g. 'Beach Platform', 'Mountain Summit').")]
    public string pointName = "Respawn Point";

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.1f, 0.85f, 0.95f, 0.85f);
        Gizmos.DrawWireSphere(transform.position, 1.0f);
        Gizmos.DrawRay(transform.position, transform.forward * 2.0f);
        Gizmos.DrawRay(transform.position, Vector3.up * 4.0f);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawSphere(transform.position, 0.5f);
        Gizmos.DrawWireSphere(transform.position, 1.5f);
    }
}
