using UnityEngine;
using Unity.Netcode;

public class SaboteurEnergy : NetworkBehaviour
{
    [Header("Energy")]
    [SerializeField] private float maxEnergy = 100f;
    [SerializeField] private float regenerationRate = 6f;

    private float localCurrentEnergy = 100f;

    private NetworkVariable<float> currentEnergy =
        new NetworkVariable<float>(
            100f,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    public event System.Action<float, float> OnEnergyChanged;

    public float RegenerationRate => regenerationRate;

    private void Awake()
    {
        localCurrentEnergy = maxEnergy;
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (IsServer)
        {
            currentEnergy.Value = maxEnergy;
            localCurrentEnergy = maxEnergy;
        }
        else
        {
            localCurrentEnergy = currentEnergy.Value;
        }

        currentEnergy.OnValueChanged += HandleNetworkEnergyChanged;
        OnEnergyChanged?.Invoke(localCurrentEnergy, maxEnergy);
    }

    public override void OnNetworkDespawn()
    {
        currentEnergy.OnValueChanged -= HandleNetworkEnergyChanged;
        base.OnNetworkDespawn();
    }

    private void HandleNetworkEnergyChanged(float prev, float next)
    {
        localCurrentEnergy = next;
        OnEnergyChanged?.Invoke(next, maxEnergy);
    }

    private float lastEnergySyncTime = 0f;
    private const float ENERGY_SYNC_INTERVAL = 0.15f;

    private void Update()
    {
        if (IsSpawned && IsServer)
        {
            if (localCurrentEnergy < maxEnergy)
            {
                localCurrentEnergy = Mathf.Min(
                    localCurrentEnergy + regenerationRate * Time.deltaTime,
                    maxEnergy
                );

                bool timeToSync = Time.time - lastEnergySyncTime >= ENERGY_SYNC_INTERVAL;
                bool fullRegen = Mathf.Approximately(localCurrentEnergy, maxEnergy);

                if (timeToSync || fullRegen)
                {
                    currentEnergy.Value = localCurrentEnergy;
                    lastEnergySyncTime = Time.time;
                }

                OnEnergyChanged?.Invoke(localCurrentEnergy, maxEnergy);
            }
        }
        else
        {

            if (localCurrentEnergy < maxEnergy)
            {
                localCurrentEnergy = Mathf.Min(
                    localCurrentEnergy + regenerationRate * Time.deltaTime,
                    maxEnergy
                );
                OnEnergyChanged?.Invoke(localCurrentEnergy, maxEnergy);
            }
        }
    }

    public bool TryUseEnergy(float amount)
    {
        if (amount <= 0f)
            return true;

        if (IsSpawned)
        {
            if (!IsServer)
                return false;

            if (localCurrentEnergy < amount)
                return false;

            localCurrentEnergy -= amount;
            currentEnergy.Value = localCurrentEnergy;
            lastEnergySyncTime = Time.time;

            OnEnergyChanged?.Invoke(localCurrentEnergy, maxEnergy);
            return true;
        }
        else
        {
            if (localCurrentEnergy < amount)
                return false;

            localCurrentEnergy -= amount;
            OnEnergyChanged?.Invoke(localCurrentEnergy, maxEnergy);
            return true;
        }
    }

    public void ResetEnergy()
    {
        localCurrentEnergy = maxEnergy;
        if (IsSpawned && IsServer)
        {
            currentEnergy.Value = maxEnergy;
        }
        OnEnergyChanged?.Invoke(maxEnergy, maxEnergy);
    }

    public float GetCurrentEnergy()
    {
        if (!IsSpawned)
            return localCurrentEnergy;

        if (IsServer)
            return currentEnergy.Value;

        return localCurrentEnergy;
    }

    public float GetMaxEnergy()
    {
        return maxEnergy;
    }
}
