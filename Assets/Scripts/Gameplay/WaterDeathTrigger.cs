using UnityEngine;
using Unity.Netcode;

[RequireComponent(typeof(Collider))]
[AddComponentMenu("Gameplay/Water Death Trigger")]
public class WaterDeathTrigger : MonoBehaviour
{
    [Header("Detection Settings")]
    [Tooltip("Optional tag filter. Leave empty or Untagged to check purely via NetworkPlayerRole.")]
    [SerializeField] private string targetTag = "";

    [Header("Gizmo Visualizer")]
    [SerializeField] private bool showGizmos = true;
    [SerializeField] private Color gizmoColor = new Color(0.1f, 0.6f, 1f, 0.35f);

    private void Awake()
    {
        Collider col = GetComponent<Collider>();
        if (col != null)
        {
            if (col is MeshCollider mc && !mc.convex)
            {
                mc.convex = true;
            }
            col.isTrigger = true;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!string.IsNullOrEmpty(targetTag) && !other.CompareTag(targetTag))
            return;

        NetworkPlayerRole role = other.GetComponentInParent<NetworkPlayerRole>();
        if (role == null || !role.IsRunner())
            return;

        NetworkObject netObj = other.GetComponentInParent<NetworkObject>();
        if (netObj == null)
            return;

        if (WaterRescueManager.Instance == null)
        {
            Debug.LogWarning("[WaterDeathTrigger] Runner entered water, but WaterRescueManager was not found in the scene.");
            return;
        }

        if (WaterRescueManager.Instance.IsRescueActive)
            return;

        GameAudio.PlayWaterSplash(netObj.transform.position);

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer)
        {
            WaterRescueManager.Instance.StartRescueServer(netObj.transform.position, netObj.NetworkObjectId);
        }
        else if (netObj.IsOwner)
        {
            WaterRescueManager.Instance.RequestRescueServerRpc(netObj.transform.position, netObj.NetworkObjectId);
        }
    }

    private void OnDrawGizmos()
    {
        if (!showGizmos)
            return;

        Collider col = GetComponent<Collider>();
        if (col == null)
            return;

        Gizmos.color = gizmoColor;
        Gizmos.matrix = transform.localToWorldMatrix;

        if (col is BoxCollider box)
        {
            Gizmos.DrawCube(box.center, box.size);
            Gizmos.color = new Color(gizmoColor.r, gizmoColor.g, gizmoColor.b, 0.8f);
            Gizmos.DrawWireCube(box.center, box.size);
        }
        else if (col is SphereCollider sphere)
        {
            Gizmos.DrawSphere(sphere.center, sphere.radius);
            Gizmos.color = new Color(gizmoColor.r, gizmoColor.g, gizmoColor.b, 0.8f);
            Gizmos.DrawWireSphere(sphere.center, sphere.radius);
        }
    }
}
