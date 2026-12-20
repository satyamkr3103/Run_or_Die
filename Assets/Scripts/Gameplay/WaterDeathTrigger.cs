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

            return;
        }

        if (GameManager.Instance != null && !GameManager.Instance.IsPlaying())
        {
            if (GameManager.Instance.GetGameState() == GameManager.GameState.WaitingForPlayers ||
                GameManager.Instance.GetGameState() == GameManager.GameState.ReadyToStart)
            {
                Transform spawn = GameManager.Instance.GetRunnerSpawnPoint();
                if (spawn != null && netObj.IsOwner)
                {
                    netObj.transform.position = spawn.position + Vector3.up * 0.15f;
                    Rigidbody rb = netObj.GetComponent<Rigidbody>();
                    if (rb != null)
                    {
                        rb.linearVelocity = Vector3.zero;
                        rb.angularVelocity = Vector3.zero;
                    }
                }
                return;
            }
        }

        if (WaterRescueManager.Instance.IsRescueActive)
            return;

        GameAudio.PlayWaterSplash(netObj.transform.position);

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer)
        {
            if (MatchScoreManager.Instance != null)
            {
                MatchScoreManager.Instance.RegisterRunnerWaterFall();
            }
            WaterRescueManager.Instance.StartRescueServer(netObj.transform.position, netObj.NetworkObjectId);
        }
        else if (netObj.IsOwner)
        {
            WaterRescueManager.Instance.RequestRescueServerRpc(netObj.transform.position, netObj.NetworkObjectId);
        }
    }
}
