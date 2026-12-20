using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class PlayerNameUI : MonoBehaviour
{
    [Header("Name Input & Confirm")]
    [Tooltip("General input field for entering local player name.")]
    [SerializeField] private TMP_InputField nameInputField;

    [Tooltip("Optional role-specific input field for Runner.")]
    [SerializeField] private TMP_InputField runnerNameInputField;

    [Tooltip("Optional role-specific input field for Saboteur.")]
    [SerializeField] private TMP_InputField saboteurNameInputField;

    [Tooltip("Button to confirm and save the name.")]
    [SerializeField] private Button confirmNameButton;

    [Tooltip("Panel containing name input controls.")]
    [SerializeField] private GameObject namePanel;

    [Header("Name Displays")]
    [SerializeField] private TMP_Text localNameDisplayText;
    [SerializeField] private TMP_Text runnerNameDisplayText;
    [SerializeField] private TMP_Text saboteurNameDisplayText;

    private void Awake()
    {
        if (confirmNameButton != null)
        {
            confirmNameButton.onClick.RemoveListener(OnConfirmNameClicked);
            confirmNameButton.onClick.AddListener(OnConfirmNameClicked);
        }

        if (nameInputField != null)
        {
            nameInputField.onSubmit.RemoveListener(OnNameInputSubmitted);
            nameInputField.onSubmit.AddListener(OnNameInputSubmitted);
        }
    }

    private void Start()
    {
        if (PlayerNameManager.Instance != null)
        {
            if (nameInputField != null) nameInputField.text = PlayerNameManager.Instance.GetLocalPlayerName();
            if (runnerNameInputField != null) runnerNameInputField.text = PlayerNameManager.Instance.GetRunnerName();
            if (saboteurNameInputField != null) saboteurNameInputField.text = PlayerNameManager.Instance.GetSaboteurName();

            PlayerNameManager.Instance.OnNamesChanged -= UpdateNameDisplays;
            PlayerNameManager.Instance.OnNamesChanged += UpdateNameDisplays;

            UpdateNameDisplays(PlayerNameManager.Instance.GetRunnerName(), PlayerNameManager.Instance.GetSaboteurName());
        }
    }

    private void OnDestroy()
    {
        if (confirmNameButton != null)
        {
            confirmNameButton.onClick.RemoveListener(OnConfirmNameClicked);
        }

        if (nameInputField != null)
        {
            nameInputField.onSubmit.RemoveListener(OnNameInputSubmitted);
        }

        if (PlayerNameManager.Instance != null)
        {
            PlayerNameManager.Instance.OnNamesChanged -= UpdateNameDisplays;
        }
    }

    private void OnNameInputSubmitted(string text)
    {
        OnConfirmNameClicked();
    }

    public void OnConfirmNameClicked()
    {
        if (PlayerNameManager.Instance != null)
        {
            if (runnerNameInputField != null && !string.IsNullOrWhiteSpace(runnerNameInputField.text))
            {
                string rName = runnerNameInputField.text.Trim();
                PlayerNameManager.Instance.SetRunnerName(rName);

            }

            if (saboteurNameInputField != null && !string.IsNullOrWhiteSpace(saboteurNameInputField.text))
            {
                string sName = saboteurNameInputField.text.Trim();
                PlayerNameManager.Instance.SetSaboteurName(sName);

            }

            if (nameInputField != null && !string.IsNullOrWhiteSpace(nameInputField.text))
            {
                string chosenName = nameInputField.text.Trim();
                PlayerNameManager.Instance.SetLocalPlayerName(chosenName);

            }
        }

        if (namePanel != null && namePanel.activeSelf)
        {
            namePanel.SetActive(false);
        }
    }

    private void UpdateNameDisplays(string runnerName, string saboteurName)
    {
        if (runnerNameDisplayText != null)
        {
            runnerNameDisplayText.text = runnerName;
        }

        if (saboteurNameDisplayText != null)
        {
            saboteurNameDisplayText.text = saboteurName;
        }

        if (localNameDisplayText != null && PlayerNameManager.Instance != null)
        {
            localNameDisplayText.text = PlayerNameManager.Instance.GetLocalPlayerName();
        }
    }

    public void ShowNamePanel(bool show)
    {
        if (namePanel != null)
        {
            namePanel.SetActive(show);
        }
    }
}
