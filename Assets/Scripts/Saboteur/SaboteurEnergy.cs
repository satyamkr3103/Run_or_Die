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
        }

        currentEnergy.OnValueChanged += HandleNetworkEnergyChanged;
    }

    public override void OnNetworkDespawn()
    {
        currentEnergy.OnValueChanged -= HandleNetworkEnergyChanged;
        base.OnNetworkDespawn();
    }

    private void HandleNetworkEnergyChanged(float prev, float next)
    {
        OnEnergyChanged?.Invoke(next, maxEnergy);
    }

    private void Update()
    {
        if (IsSpawned)
        {
            if (!IsServer)
                return;

            if (currentEnergy.Value < maxEnergy)
            {
                currentEnergy.Value = Mathf.Min(
                    currentEnergy.Value + regenerationRate * Time.deltaTime,
                    maxEnergy
                );
            }
        }
        else
        {
            // Offline / Singleplayer fallback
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

            if (currentEnergy.Value < amount)
                return false;

            currentEnergy.Value -= amount;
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
        return IsSpawned ? currentEnergy.Value : localCurrentEnergy;
    }

    public float GetMaxEnergy()
    {
        return maxEnergy;
    }
}