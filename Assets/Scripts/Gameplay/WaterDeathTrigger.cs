using UnityEngine;
using Unity.Netcode;

[RequireComponent(typeof(Collider))]
[AddComponentMenu("Gameplay/Water Death Trigger")]
public class WaterDeathTrigger : MonoBehaviour
{
    [Header("Detection Settings")]
    [Tooltip("Optional tag filter. Leave empty or Untagged to check purely via NetworkPlayerRole.")]
    [SerializeField] private string targetTag = "";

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
}
