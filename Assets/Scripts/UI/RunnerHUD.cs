using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class RunnerHUD : MonoBehaviour
{
    [Header("Health UI")]
    [SerializeField] private Slider healthSlider;
    [SerializeField] private TMP_Text healthText;

    [Header("Timer UI")]
    [SerializeField] private TMP_Text timerText;

    [Header("Shield UI (Optional)")]
    [SerializeField] private Slider shieldSlider;
    [SerializeField] private TMP_Text shieldText;

    private PlayerHealth localPlayerHealth;
    private RunnerShield localPlayerShield;
    private GameTimer gameTimer;

    private void Start()
    {
        gameTimer = FindFirstObjectByType<GameTimer>();
    }

    private void Update()
    {
        if (localPlayerHealth == null)
        {
            FindLocalPlayer();
        }

        UpdateHealth();
        UpdateShield();
        UpdateTimer();
    }

    private void FindLocalPlayer()
    {
        PlayerHealth[] players = FindObjectsByType<PlayerHealth>(FindObjectsSortMode.None);

        foreach (PlayerHealth player in players)
        {
            if (!player.IsOwner)
                continue;

            localPlayerHealth = player;
            localPlayerShield = player.GetComponent<RunnerShield>();

            if (healthSlider != null)
            {
                healthSlider.maxValue = player.GetMaxHealth();
            }
            return;
        }
    }

    private void UpdateHealth()
    {
        if (localPlayerHealth == null)
        {
            return;
        }

        float current = localPlayerHealth.GetCurrentHealth();
        float max = localPlayerHealth.GetMaxHealth();

        if (healthSlider != null)
        {
            if (healthSlider.maxValue != max)
            {
                healthSlider.maxValue = max;
            }
            healthSlider.value = current;
        }

        if (healthText != null)
        {
            healthText.text = $"{current:F0}";
        }
    }

    private void UpdateShield()
    {
        if (localPlayerShield == null)
            return;

        if (shieldSlider != null)
        {
            float cd = localPlayerShield.GetCooldownRemaining();
            shieldSlider.value = cd;
        }

        if (shieldText != null)
        {
            if (localPlayerShield.IsShieldActive())
            {
                shieldText.text = "SHIELD ACTIVE";
            }
            else
            {
                float cd = localPlayerShield.GetCooldownRemaining();
                shieldText.text = cd > 0.05f ? $"SHIELD: {cd:F1}s" : "SHIELD READY";
            }
        }
    }

    private void UpdateTimer()
    {
        if (gameTimer == null || timerText == null)
        {
            return;
        }

        float time = Mathf.Max(gameTimer.GetRemainingTime(), 0f);

        int minutes = Mathf.FloorToInt(time / 60f);
        int seconds = Mathf.FloorToInt(time % 60f);

        timerText.text = $"{minutes:00}:{seconds:00}";
    }
}
