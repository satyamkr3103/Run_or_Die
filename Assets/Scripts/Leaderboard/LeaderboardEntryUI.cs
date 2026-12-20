using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class LeaderboardEntryUI : MonoBehaviour
{
    [Header("UI Text Components")]
    [SerializeField] private TMP_Text rankText;
    [SerializeField] private TMP_Text playerNameText;
    [SerializeField] private TMP_Text scoreText;
    [SerializeField] private TMP_Text roleText;
    [SerializeField] private TMP_Text extraInfoText;

    [Header("Optional Highlighting")]
    [SerializeField] private Image backgroundHighlight;
    [SerializeField] private Color localPlayerColor = new Color(0.2f, 0.8f, 0.4f, 0.25f);
    [SerializeField] private Color normalColor = new Color(1f, 1f, 1f, 0.05f);

    public void Bind(LeaderboardEntryData entry, bool isLocalPlayer = false)
    {
        if (entry == null)
            return;

        if (rankText != null)
        {
            rankText.text = $"#{entry.Rank}";
        }

        if (playerNameText != null)
        {
            playerNameText.text = entry.PlayerName;
        }

        if (scoreText != null)
        {
            scoreText.text = entry.FormattedScore;
        }

        if (roleText != null)
        {
            roleText.text = entry.Role switch
            {
                PlayerRole.Runner => "<color=#00D4FF>Runner</color>",
                PlayerRole.Saboteur => "<color=#FF4444>Saboteur</color>",
                _ => ""
            };
        }

        if (extraInfoText != null)
        {
            extraInfoText.text = entry.ExtraInfo ?? "";
            extraInfoText.gameObject.SetActive(!string.IsNullOrEmpty(entry.ExtraInfo));
        }

        if (backgroundHighlight != null)
        {
            backgroundHighlight.color = isLocalPlayer ? localPlayerColor : normalColor;
        }
    }
}
