using UnityEngine;
using Unity.Netcode;

public class SaboteurEnergy : NetworkBehaviour
{
    [Header("Energy")]
    [SerializeField] private float maxEnergy = 100f;
    [SerializeField] private float regenerationRate = 5f;

    private NetworkVariable<float> currentEnergy =
        new NetworkVariable<float>(
            100f,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (IsServer)
        {
            currentEnergy.Value = maxEnergy;
        }
    }

    private void Update()
    {
        if (!IsServer)
            return;

        if (currentEnergy.Value >= maxEnergy)
            return;

        currentEnergy.Value = Mathf.Min(
            currentEnergy.Value +
            regenerationRate * Time.deltaTime,
            maxEnergy
        );
    }

    public bool TryUseEnergy(float amount)
    {
        if (!IsServer)
            return false;

        if (amount <= 0f)
            return true;

        if (currentEnergy.Value < amount)
            return false;

        currentEnergy.Value -= amount;

        return true;
    }

    public void ResetEnergy()
    {
        if (!IsServer)
            return;

        currentEnergy.Value = maxEnergy;
    }

    public float GetCurrentEnergy()
    {
        return currentEnergy.Value;
    }

    public float GetMaxEnergy()
    {
        return maxEnergy;
    }
}