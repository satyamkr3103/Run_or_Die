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
    [SerializeField] private Color normalTimerColor = Color.white;
    [SerializeField] private Color warningTimerColor = Color.red;

    [Header("Shield UI (Optional)")]
    [SerializeField] private Slider shieldSlider;
    [SerializeField] private TMP_Text shieldText;

    [Header("Seagull Delivery UI (Optional)")]
    [SerializeField] private SeagullDeliveryUI seagullDeliveryUI;

    public SeagullDeliveryUI DeliveryUI => seagullDeliveryUI;

    private PlayerHealth localPlayerHealth;
    private RunnerShield localPlayerShield;
    private GameTimer gameTimer;
    private int prevTimerSeconds = -999;
    private bool prevTimerWarning = false;

    private float nextPlayerSearchTime = 0f;
    private int prevHealthInt = -999;
    private float prevMaxHealth = -1f;
    private int prevShieldCdInt = -999;
    private bool prevShieldActive = false;

    private void Start()
    {
        gameTimer = FindFirstObjectByType<GameTimer>();
    }

    private void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.IsGameOver())
        {
            gameObject.SetActive(false);
            return;
        }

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
        if (Time.time < nextPlayerSearchTime)
            return;

        nextPlayerSearchTime = Time.time + 0.5f;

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
            return;

        float current = localPlayerHealth.GetCurrentHealth();
        float max = localPlayerHealth.GetMaxHealth();
        int currentInt = Mathf.RoundToInt(current);

        if (healthSlider != null)
        {
            if (Mathf.Abs(healthSlider.maxValue - max) > 0.01f)
            {
                healthSlider.maxValue = max;
            }
            if (Mathf.Abs(healthSlider.value - current) > 0.01f)
            {
                healthSlider.value = current;
            }
        }

        if (healthText != null && (currentInt != prevHealthInt || Mathf.Abs(max - prevMaxHealth) > 0.01f))
        {
            prevHealthInt = currentInt;
            prevMaxHealth = max;
            healthText.text = $"{current:F0}";
        }
    }

    private void UpdateShield()
    {
        if (localPlayerShield == null)
            return;

        bool isActive = localPlayerShield.IsShieldActive();
        float cd = localPlayerShield.GetCooldownRemaining();
        int cdInt = Mathf.CeilToInt(cd * 10f);

        if (shieldSlider != null)
        {
            if (Mathf.Abs(shieldSlider.value - cd) > 0.01f)
            {
                shieldSlider.value = cd;
            }
        }

        if (shieldText != null && (isActive != prevShieldActive || cdInt != prevShieldCdInt))
        {
            prevShieldActive = isActive;
            prevShieldCdInt = cdInt;

            if (isActive)
            {
                shieldText.text = "SHIELD ACTIVE";
            }
            else
            {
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
        int totalSeconds = Mathf.FloorToInt(time);
        bool isWarning = totalSeconds <= 30;

        if (totalSeconds != prevTimerSeconds)
        {
            prevTimerSeconds = totalSeconds;
            int minutes = totalSeconds / 60;
            int seconds = totalSeconds % 60;
            timerText.text = $"{minutes:00}:{seconds:00}";
        }

        if (isWarning != prevTimerWarning)
        {
            prevTimerWarning = isWarning;
            timerText.color = isWarning ? warningTimerColor : normalTimerColor;
        }
    }
}
