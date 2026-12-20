using UnityEngine;
using Unity.Netcode;

public class PlayerHealth : NetworkBehaviour
{
    [Header("Health")]
    [SerializeField] private float maxHealth = 100f;

    private NetworkVariable<float> currentHealth =
        new NetworkVariable<float>(
            100f,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private bool isDead;

    private Rigidbody rb;
    private RunnerShield shield;

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        rb = GetComponent<Rigidbody>();
        shield = GetComponent<RunnerShield>();

        if (IsServer)
        {
            currentHealth.Value = maxHealth;
        }

        currentHealth.OnValueChanged += OnHealthChanged;
    }

    public override void OnNetworkDespawn()
    {
        currentHealth.OnValueChanged -= OnHealthChanged;

        base.OnNetworkDespawn();
    }

    public event System.Action OnDamaged;
    public event System.Action<float> OnHealed;
    public event System.Action OnDied;

    public bool IsDead => isDead || currentHealth.Value <= 0f;

    private void OnHealthChanged(
        float oldHealth,
        float newHealth)
    {
        if (newHealth < oldHealth && newHealth > 0f)
        {
            GameAudio.PlayDamage(transform.position);
            OnDamaged?.Invoke();
        }
        else if (newHealth > oldHealth && oldHealth > 0f)
        {
            OnHealed?.Invoke(newHealth - oldHealth);
        }

        if (newHealth <= 0f && !isDead)
        {
            GameAudio.PlayDeath(transform.position);
            Die();
        }
    }

    public void TakeDamage(float damage)
    {
        if (isDead || damage <= 0f)
            return;

        if (IsServer)
        {
            ApplyDamage(damage);
        }
        else
        {
            TakeDamageRpc(damage);
        }
    }

    [Rpc(
        SendTo.Server,
        InvokePermission = RpcInvokePermission.Everyone
    )]
    private void TakeDamageRpc(float damage)
    {
        ApplyDamage(damage);
    }

    private void ApplyDamage(float damage)
    {
        if (!IsServer || isDead || damage <= 0f)
            return;

        if (shield != null &&
            shield.IsShieldActive())
        {
            return;
        }

        currentHealth.Value =
            Mathf.Max(
                currentHealth.Value - damage,
                0f
            );
    }

    public void Heal(float amount)
    {
        if (isDead || amount <= 0f)
            return;

        if (IsServer)
        {
            ApplyHeal(amount);
        }
    }

    private void ApplyHeal(float amount)
    {
        if (!IsServer || isDead || amount <= 0f)
            return;

        currentHealth.Value = Mathf.Min(currentHealth.Value + amount, maxHealth);
    }

    private void Die()
    {
        if (isDead)
            return;

        isDead = true;

        if (rb != null)
        {
            if (!rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            rb.isKinematic = true;
        }

        OnDied?.Invoke();

        if (IsServer &&
            GameManager.Instance != null)
        {
            GameManager.Instance.RunnerLoses();
        }
    }

    public void KillRunner()
    {
        if (!IsServer || isDead)
            return;

        currentHealth.Value = 0f;
    }

    public void ResetHealth()
    {
        if (!IsServer)
            return;

        isDead = false;

        currentHealth.Value = maxHealth;

        if (rb != null)
        {
            rb.isKinematic = false;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
    }

    public float GetCurrentHealth()
    {
        return currentHealth.Value;
    }

    public float GetMaxHealth()
    {
        return maxHealth;
    }
}
