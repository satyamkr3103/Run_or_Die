using UnityEngine;
using Unity.Netcode;

public class BoulderAbility : MonoBehaviour
{
    [Header("Boulder")]
    [SerializeField] private GameObject boulderPrefab;
    [SerializeField] private float boulderSpeed = 10f;

    [Header("Energy")]
    [SerializeField] private float energyCost = 30f;

    [Header("References")]
    [SerializeField] private SaboteurEnergy energy;

    public void Activate(
        Vector3 position,
        Vector3 direction)
    {
        if (GameManager.Instance != null &&
            !GameManager.Instance.IsPlaying())
        {
            return;
        }

        if (boulderPrefab == null ||
            energy == null)
        {
            return;
        }

        if (!energy.TryUseEnergy(energyCost))
            return;

        GameObject boulder =
            Instantiate(
                boulderPrefab,
                position,
                Quaternion.identity
            );

        NetworkObject networkObject =
            boulder.GetComponent<NetworkObject>();

        if (networkObject == null)
        {
            Destroy(boulder);
            return;
        }

        networkObject.Spawn();

        Rigidbody rb =
            boulder.GetComponent<Rigidbody>();

        if (rb != null)
        {
            rb.linearVelocity =
                direction.normalized *
                boulderSpeed;
        }
    }
}
