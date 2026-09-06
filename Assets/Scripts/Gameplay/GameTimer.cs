using UnityEngine;
using Unity.Netcode;

public class GameTimer : NetworkBehaviour
{
    [Header("Timer")]
    [SerializeField] private float startingTime = 180f;

    private NetworkVariable<float> currentTime =
        new NetworkVariable<float>(
            180f,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private bool timerRunning;

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (!IsServer)
            return;

        currentTime.Value = startingTime;
        timerRunning = GameManager.Instance != null && GameManager.Instance.IsPlaying();
    }

    private void Update()
    {
        if (!IsServer || !timerRunning)
            return;

        if (GameManager.Instance != null &&
            !GameManager.Instance.IsPlaying())
        {
            timerRunning = false;
            return;
        }

        currentTime.Value -= Time.deltaTime;

        if (currentTime.Value <= 0f)
        {
            currentTime.Value = 0f;
            TimeExpired();
        }
    }

    private void TimeExpired()
    {
        if (!IsServer || !timerRunning)
            return;

        timerRunning = false;

        if (GameManager.Instance != null)
        {
            GameManager.Instance.RunnerLoses();
        }
    }

    public float GetRemainingTime()
    {
        return currentTime.Value;
    }

    public void StopTimer()
    {
        if (!IsServer)
            return;

        timerRunning = false;
    }

    public void StartTimer()
    {
        if (!IsServer)
            return;

        if (GameManager.Instance != null &&
            !GameManager.Instance.IsPlaying())
        {
            return;
        }

        timerRunning = true;
    }

    public void ResetTimer()
    {
        if (!IsServer)
            return;

        currentTime.Value = startingTime;
        timerRunning = true;
    }
}
