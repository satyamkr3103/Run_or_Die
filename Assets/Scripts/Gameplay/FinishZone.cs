using UnityEngine;
using Unity.Netcode;

public class FinishZone : NetworkBehaviour
{
    private bool finishTriggered;

    private void OnTriggerEnter(Collider other)
    {
        if (!IsServer || finishTriggered)
            return;

        if (!other.CompareTag("Player"))
            return;

        NetworkPlayerRole playerRole =
            other.GetComponentInParent<NetworkPlayerRole>();

        if (playerRole == null ||
            !playerRole.IsRunner())
        {
            return;
        }

        finishTriggered = true;

        if (MatchScoreManager.Instance != null)
        {
            GameTimer timer = FindFirstObjectByType<GameTimer>();
            float finishTime = timer != null ? 180f - timer.GetRemainingTime() : 0f;
            MatchScoreManager.Instance.RegisterRunnerFinished(finishTime);
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.RunnerWins();
        }
    }

    public void ResetFinish()
    {
        if (!IsServer)
            return;

        finishTriggered = false;
    }
}
