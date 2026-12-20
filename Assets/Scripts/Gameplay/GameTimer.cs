using UnityEngine;
using Unity.Netcode;

public class GameTimer : NetworkBehaviour
{
    [Header("Timer")]
    [SerializeField] private float startingTime = 180f;

    private readonly NetworkVariable<float> currentTime =
        new NetworkVariable<float>(
            180f,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private bool timerRunning;
    private float localRemainingTime = 180f;
    private float lastNetworkSyncValue = 180f;

    private void Awake()
    {
        localRemainingTime = startingTime;
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        currentTime.OnValueChanged += HandleNetworkTimeChanged;

        if (IsServer)
        {
            currentTime.Value = startingTime;
            lastNetworkSyncValue = startingTime;
            localRemainingTime = startingTime;
            timerRunning = GameManager.Instance != null && GameManager.Instance.IsPlaying();
        }
        else
        {
            localRemainingTime = currentTime.Value;
        }
    }

    public override void OnNetworkDespawn()
    {
        currentTime.OnValueChanged -= HandleNetworkTimeChanged;
        base.OnNetworkDespawn();
    }

    private void HandleNetworkTimeChanged(float oldVal, float newVal)
    {
        if (Mathf.Abs(localRemainingTime - newVal) > 0.75f || newVal <= 0f)
        {
            localRemainingTime = newVal;
        }
    }

    private void Update()
    {
        if (GameManager.Instance != null && !GameManager.Instance.IsPlaying())
        {
            timerRunning = false;
            return;
        }

        if (!timerRunning)
            return;

        localRemainingTime = Mathf.Max(localRemainingTime - Time.deltaTime, 0f);

        if (IsServer)
        {
            bool shouldSync = (Mathf.Abs(lastNetworkSyncValue - localRemainingTime) >= 1.0f) || (localRemainingTime <= 0f && currentTime.Value > 0f);
            if (shouldSync)
            {
                currentTime.Value = localRemainingTime;
                lastNetworkSyncValue = localRemainingTime;
            }

            if (localRemainingTime <= 0f)
            {
                TimeExpired();
            }
        }
    }

    private void TimeExpired()
    {
        if (!IsServer || !timerRunning)
            return;

        timerRunning = false;
        currentTime.Value = 0f;

        if (GameManager.Instance != null)
        {
            GameManager.Instance.RunnerLoses();
        }
    }

    public float GetRemainingTime()
    {
        return localRemainingTime;
    }

    public void StopTimer()
    {
        timerRunning = false;
        if (IsServer && IsSpawned)
        {
            currentTime.Value = localRemainingTime;
            lastNetworkSyncValue = localRemainingTime;
        }
    }

    public void StartTimer()
    {
        if (GameManager.Instance != null && !GameManager.Instance.IsPlaying())
        {
            return;
        }

        timerRunning = true;
        if (IsServer && IsSpawned)
        {
            currentTime.Value = localRemainingTime;
            lastNetworkSyncValue = localRemainingTime;
        }
    }

    public void ResetTimer()
    {
        localRemainingTime = startingTime;
        lastNetworkSyncValue = startingTime;
        timerRunning = true;

        if (IsServer && IsSpawned)
        {
            currentTime.Value = startingTime;
        }
    }
}
