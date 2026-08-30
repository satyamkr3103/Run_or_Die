using UnityEngine;

public class SaboteurAbilityManager : MonoBehaviour
{
    [Header("Global Cooldown")]
    [SerializeField] private float abilityCooldown = 1f;

    private float cooldownTimer;

    private void Update()
    {
        if (cooldownTimer <= 0f)
            return;

        cooldownTimer -= Time.deltaTime;

        if (cooldownTimer < 0f)
        {
            cooldownTimer = 0f;
        }
    }

    public bool CanUseAbility()
    {
        return cooldownTimer <= 0f;
    }

    public void StartCooldown()
    {
        cooldownTimer = abilityCooldown;
    }

    public void ResetCooldown()
    {
        cooldownTimer = 0f;
    }

    public float GetCooldownRemaining()
    {
        return cooldownTimer;
    }
}
