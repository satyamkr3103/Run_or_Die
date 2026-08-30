using UnityEngine;
using TMPro;

public class RunnerHUD : MonoBehaviour
{
    [Header("UI")]
    [SerializeField] private TMP_Text healthText;
    [SerializeField] private TMP_Text timerText;

    private PlayerHealth localPlayerHealth;
    private GameTimer gameTimer;

    private void Start()
    {
        gameTimer =
            FindFirstObjectByType<GameTimer>();
    }

    private void Update()
    {
        if (localPlayerHealth == null)
        {
            FindLocalPlayer();
        }

        UpdateHealth();
        UpdateTimer();
    }

    private void FindLocalPlayer()
    {
        PlayerHealth[] players =
            FindObjectsByType<PlayerHealth>(
                FindObjectsSortMode.None
            );

        foreach (PlayerHealth player in players)
        {
            if (!player.IsOwner)
                continue;

            localPlayerHealth = player;
            return;
        }
    }

    private void UpdateHealth()
    {
        if (localPlayerHealth == null ||
            healthText == null)
        {
            return;
        }

        healthText.text =
            $"{localPlayerHealth.GetCurrentHealth():F0}";
    }

    private void UpdateTimer()
    {
        if (gameTimer == null ||
            timerText == null)
        {
            return;
        }

        float time =
            Mathf.Max(
                gameTimer.GetRemainingTime(),
                0f
            );

        int minutes =
            Mathf.FloorToInt(time / 60f);

        int seconds =
            Mathf.FloorToInt(time % 60f);

        timerText.text =
            $"{minutes:00}:{seconds:00}";
    }
}
