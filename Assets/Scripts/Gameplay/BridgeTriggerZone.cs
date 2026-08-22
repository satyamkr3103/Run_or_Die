using UnityEngine;

public class BridgeTriggerZone : MonoBehaviour
{
    private DestroyablePair parentPair;
    private int bridgeIndex;

    public void Initialize(DestroyablePair pair, int index)
    {
        parentPair = pair;
        bridgeIndex = index;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (parentPair == null)
            return;

        if (!other.CompareTag("Player") && !other.GetComponentInParent<NetworkPlayerRole>())
            return;

        NetworkPlayerRole playerRole = other.GetComponentInParent<NetworkPlayerRole>();
        if (playerRole != null && !playerRole.IsRunner())
            return;

        parentPair.OnRunnerEnteredBridge(bridgeIndex);
    }
}
