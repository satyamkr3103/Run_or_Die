using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class MatchResultUIController : MonoBehaviour
{
    [Header("Main Result Panel")]
    [SerializeField] private GameObject resultPanel;
    [SerializeField] private TMP_Text matchOutcomeTitleText;
    [SerializeField] private TMP_Text matchDurationText;
    [SerializeField] private TMP_Text matchIdText;

    [Header("Runner Results UI")]
    [SerializeField] private TMP_Text runnerNameText;
    [SerializeField] private TMP_Text runnerScoreText;
    [SerializeField] private TMP_Text runnerWaterFallsText;
    [SerializeField] private TMP_Text runnerRescuesText;
    [SerializeField] private TMP_Text runnerHitsReceivedText;
    [SerializeField] private TMP_Text runnerFinishTimeText;
    [SerializeField] private GameObject runnerWinnerBadge;

    [Header("Saboteur Results UI")]
    [SerializeField] private TMP_Text saboteurNameText;
    [SerializeField] private TMP_Text saboteurScoreText;
    [SerializeField] private TMP_Text saboteurAbilityHitsText;
    [SerializeField] private TMP_Text saboteurTrapsText;
    [SerializeField] private TMP_Text saboteurBoulderHitsText;
    [SerializeField] private TMP_Text saboteurBombHitsText;
    [SerializeField] private TMP_Text saboteurSpikeHitsText;
    [SerializeField] private GameObject saboteurWinnerBadge;

    [Header("Leaderboard Submission Status")]
    [SerializeField] private TMP_Text submissionStatusText;
    [SerializeField] private Button retrySubmissionButton;
    [SerializeField] private Button viewLeaderboardButton;
    [SerializeField] private Button returnToMenuButton;

    [Header("Optional Leaderboard UI Reference")]
    [SerializeField] private LeaderboardUIController leaderboardUIController;

    private bool isSubscribed = false;

    private void Awake()
    {
        if (resultPanel == null)
        {
            resultPanel = gameObject;
        }
        BindButtons();
    }

    private void Start()
    {
        TrySubscribeToScoreManager();
    }

    private void Update()
    {
        if (!isSubscribed)
        {
            TrySubscribeToScoreManager();
        }
    }

    private void TrySubscribeToScoreManager()
    {
        if (isSubscribed) return;

        if (MatchScoreManager.Instance != null)
        {
            MatchScoreManager.Instance.OnMatchResultCalculated -= HandleMatchResult;
            MatchScoreManager.Instance.OnMatchResultCalculated += HandleMatchResult;

            MatchScoreManager.Instance.OnSubmissionStatusChanged -= HandleSubmissionStatus;
            MatchScoreManager.Instance.OnSubmissionStatusChanged += HandleSubmissionStatus;

            isSubscribed = true;

            if (MatchScoreManager.Instance.HasValidMatchResult)
            {
                DisplayResult(MatchScoreManager.Instance.LastMatchResult);
            }
        }
    }

    private void OnDestroy()
    {
        if (MatchScoreManager.Instance != null && isSubscribed)
        {
            MatchScoreManager.Instance.OnMatchResultCalculated -= HandleMatchResult;
            MatchScoreManager.Instance.OnSubmissionStatusChanged -= HandleSubmissionStatus;
        }

        UnbindButtons();
    }

    private void BindButtons()
    {
        if (retrySubmissionButton != null)
        {
            retrySubmissionButton.onClick.RemoveListener(OnRetryClicked);
            retrySubmissionButton.onClick.AddListener(OnRetryClicked);
        }

        if (viewLeaderboardButton != null)
        {
            viewLeaderboardButton.onClick.RemoveListener(OnViewLeaderboardClicked);
            viewLeaderboardButton.onClick.AddListener(OnViewLeaderboardClicked);
        }

        if (returnToMenuButton != null)
        {
            returnToMenuButton.onClick.RemoveListener(OnReturnToMenuClicked);
            returnToMenuButton.onClick.AddListener(OnReturnToMenuClicked);
        }
    }

    private void UnbindButtons()
    {
        if (retrySubmissionButton != null) retrySubmissionButton.onClick.RemoveListener(OnRetryClicked);
        if (viewLeaderboardButton != null) viewLeaderboardButton.onClick.RemoveListener(OnViewLeaderboardClicked);
        if (returnToMenuButton != null) returnToMenuButton.onClick.RemoveListener(OnReturnToMenuClicked);
    }

    private void HandleMatchResult(NetworkMatchResult result)
    {
        DisplayResult(result);
    }

    private void HandleSubmissionStatus(string status)
    {
        if (submissionStatusText != null)
        {
            submissionStatusText.text = status;
        }
    }

    public void DisplayResult(NetworkMatchResult result)
    {
        SaboteurHUD saboteurHUD = FindFirstObjectByType<SaboteurHUD>(FindObjectsInactive.Exclude);
        if (saboteurHUD != null) saboteurHUD.gameObject.SetActive(false);

        RunnerHUD runnerHUD = FindFirstObjectByType<RunnerHUD>(FindObjectsInactive.Exclude);
        if (runnerHUD != null) runnerHUD.gameObject.SetActive(false);

        if (resultPanel != null)
        {
            resultPanel.SetActive(true);
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        bool runnerWon = result.WinnerRole == PlayerRole.Runner;

        if (matchOutcomeTitleText != null)
        {
            matchOutcomeTitleText.text = runnerWon
                ? "<color=#00FF88>RUNNER WIN!</color>"
                : "<color=#FF4444>SABOTEUR WIN!</color>";
        }

        if (matchDurationText != null)
        {
            int mins = Mathf.FloorToInt(result.MatchDuration / 60f);
            int secs = Mathf.FloorToInt(result.MatchDuration % 60f);
            matchDurationText.text = $"{mins:00}:{secs:00}";
        }

        if (matchIdText != null)
        {
            matchIdText.text = $"{result.MatchId}";
        }

        if (runnerNameText != null) runnerNameText.text = result.RunnerStats.PlayerName.ToString();
        if (runnerScoreText != null) runnerScoreText.text = LeaderboardConstants.FormatBerries(result.RunnerStats.FinalScore);
        if (runnerWaterFallsText != null) runnerWaterFallsText.text = $"{result.RunnerStats.WaterFalls}";
        if (runnerRescuesText != null) runnerRescuesText.text = $"{result.RunnerStats.SuccessfulWaterRescues}";
        if (runnerHitsReceivedText != null) runnerHitsReceivedText.text = $"{result.RunnerStats.AbilityHitsReceived}";
        if (runnerFinishTimeText != null) runnerFinishTimeText.text = result.RunnerStats.FinishedLevel ? $"{result.RunnerStats.FinishTime:F1}s" : "Did Not Finish";
        if (runnerWinnerBadge != null) runnerWinnerBadge.SetActive(runnerWon);

        if (saboteurNameText != null) saboteurNameText.text = result.SaboteurStats.PlayerName.ToString();
        if (saboteurScoreText != null) saboteurScoreText.text = LeaderboardConstants.FormatBerries(result.SaboteurStats.FinalScore);
        if (saboteurAbilityHitsText != null) saboteurAbilityHitsText.text = $"{result.SaboteurStats.SuccessfulAbilityHits}";
        if (saboteurTrapsText != null) saboteurTrapsText.text = $"{result.SaboteurStats.TrapsTriggered}";
        if (saboteurBoulderHitsText != null) saboteurBoulderHitsText.text = $"{result.SaboteurStats.BoulderHits}";
        if (saboteurBombHitsText != null) saboteurBombHitsText.text = $"{result.SaboteurStats.BombHits}";
        if (saboteurSpikeHitsText != null) saboteurSpikeHitsText.text = $"{result.SaboteurStats.SpikeHits}";
        if (saboteurWinnerBadge != null) saboteurWinnerBadge.SetActive(!runnerWon);

        if (submissionStatusText != null)
        {
            submissionStatusText.text = "<color=#00FF88>Score saved to local leaderboard!</color>";
        }
    }

    private void OnRetryClicked()
    {
        if (MatchScoreManager.Instance != null)
        {
            MatchScoreManager.Instance.RetryLeaderboardSubmission();
        }
    }

    private void OnViewLeaderboardClicked()
    {
        LeaderboardUIController controller = leaderboardUIController;
        if (controller == null)
        {
            controller = FindFirstObjectByType<LeaderboardUIController>(FindObjectsInactive.Include);
        }

        if (controller != null)
        {

            HideResultPanel();

            controller.OpenLeaderboard(() =>
            {
                if (resultPanel != null)
                {
                    resultPanel.SetActive(true);
                }
            });
        }
        else
        {

        }
    }

    private void OnReturnToMenuClicked()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.ReturnToMainMenu();
        }
    }

    public void HideResultPanel()
    {
        if (resultPanel != null)
        {
            resultPanel.SetActive(false);
        }
    }
}
