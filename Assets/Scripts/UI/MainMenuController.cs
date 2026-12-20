using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using TMPro;

public class MainMenuController : MonoBehaviour
{
    [Header("Scenes")]
    [SerializeField] private string gameplaySceneName = "Prototype";

    [Header("Panels")]
    [SerializeField] private GameObject mainButtonsPanel;
    [SerializeField] private GameObject joinModalPanel;
    [SerializeField] private GameObject settingsPanel;

    [Header("Main Menu Buttons")]
    [SerializeField] private Button runnerButton;
    [SerializeField] private Button saboteurButton;
    [SerializeField] private Button leaderboardButton;
    [SerializeField] private Button settingsButton;
    [SerializeField] private Button quitButton;

    [Header("Optional Leaderboard UI Controller Reference")]
    [SerializeField] private LeaderboardUIController leaderboardUIController;

    [Header("Player Name Modal (Optional / Auto-Triggered)")]
    [SerializeField] private GameObject nameModalPanel;
    [SerializeField] private TMP_InputField playerNameInputField;
    [SerializeField] private Button confirmNameButton;
    [SerializeField] private Button closeNameModalButton;
    [SerializeField] private TMP_Text nameModalTitleText;

    [Header("Join Modal UI")]
    [SerializeField] private TMP_InputField roomCodeInputField;
    [SerializeField] private Button confirmJoinButton;
    [SerializeField] private Button pasteRoomCodeButton;
    [SerializeField] private Button closeJoinModalButton;
    [SerializeField] private TMP_Text joinStatusText;

    [Header("Settings UI")]
    [SerializeField] private Slider masterVolumeSlider;
    [SerializeField] private Slider sfxVolumeSlider;
    [SerializeField] private Slider musicVolumeSlider;
    [SerializeField] private Slider environmentVolumeSlider;
    [SerializeField] private Toggle fullscreenToggle;
    [SerializeField] private TMP_Dropdown qualityDropdown;
    [SerializeField] private Button closeSettingsButton;

    private float masterVol = 1.0f;
    private float sfxVol = 0.9f;
    private float musicVol = 0.75f;
    private float envVol = 0.8f;

    private NetworkRoleChoice pendingRoleChoice = NetworkRoleChoice.RunnerHost;

    private void Awake()
    {
        BindAllListeners();
        LoadSettings();
    }

    private void Start()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (nameModalPanel != null) nameModalPanel.SetActive(false);
        if (joinModalPanel != null) joinModalPanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (mainButtonsPanel != null) mainButtonsPanel.SetActive(true);

        ApplyVolumesToAudioManager();
        InitSettingsUIValues();
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (nameModalPanel != null && nameModalPanel.activeSelf)
            {
                CloseNameModal();
            }
            else if (joinModalPanel != null && joinModalPanel.activeSelf)
            {
                CloseJoinModal();
            }
            else if (settingsPanel != null && settingsPanel.activeSelf)
            {
                CloseSettings();
            }
        }
    }

    private void BindAllListeners()
    {

        if (runnerButton != null)
        {
            runnerButton.onClick.RemoveListener(PlayAsRunner);
            runnerButton.onClick.AddListener(PlayAsRunner);
        }

        if (saboteurButton != null)
        {
            saboteurButton.onClick.RemoveListener(PlayAsSaboteur);
            saboteurButton.onClick.AddListener(PlayAsSaboteur);
        }

        if (leaderboardButton != null)
        {
            leaderboardButton.onClick.RemoveListener(OpenLeaderboard);
            leaderboardButton.onClick.AddListener(OpenLeaderboard);
        }

        if (settingsButton != null)
        {
            settingsButton.onClick.RemoveListener(OpenSettings);
            settingsButton.onClick.AddListener(OpenSettings);
        }

        if (quitButton != null)
        {
            quitButton.onClick.RemoveListener(QuitGame);
            quitButton.onClick.AddListener(QuitGame);
        }

        if (confirmNameButton != null)
        {
            confirmNameButton.onClick.RemoveListener(ConfirmNameFromModal);
            confirmNameButton.onClick.AddListener(ConfirmNameFromModal);
        }

        if (closeNameModalButton != null)
        {
            closeNameModalButton.onClick.RemoveListener(CloseNameModal);
            closeNameModalButton.onClick.AddListener(CloseNameModal);
        }

        if (playerNameInputField != null)
        {
            playerNameInputField.onSubmit.RemoveListener(OnPlayerNameSubmitted);
            playerNameInputField.onSubmit.AddListener(OnPlayerNameSubmitted);
        }

        if (confirmJoinButton != null)
        {
            confirmJoinButton.onClick.RemoveListener(ConfirmJoinFromInput);
            confirmJoinButton.onClick.AddListener(ConfirmJoinFromInput);
        }

        if (pasteRoomCodeButton != null)
        {
            pasteRoomCodeButton.onClick.RemoveListener(PasteClipboardToJoinInput);
            pasteRoomCodeButton.onClick.AddListener(PasteClipboardToJoinInput);
        }

        if (closeJoinModalButton != null)
        {
            closeJoinModalButton.onClick.RemoveListener(CloseJoinModal);
            closeJoinModalButton.onClick.AddListener(CloseJoinModal);
        }

        if (roomCodeInputField != null)
        {
            roomCodeInputField.onValueChanged.RemoveListener(OnRoomCodeInputChanged);
            roomCodeInputField.onValueChanged.AddListener(OnRoomCodeInputChanged);
        }

        if (closeSettingsButton != null)
        {
            closeSettingsButton.onClick.RemoveListener(CloseSettings);
            closeSettingsButton.onClick.AddListener(CloseSettings);
        }

        if (masterVolumeSlider != null)
        {
            masterVolumeSlider.onValueChanged.RemoveListener(SetMasterVolume);
            masterVolumeSlider.onValueChanged.AddListener(SetMasterVolume);
        }

        if (sfxVolumeSlider != null)
        {
            sfxVolumeSlider.onValueChanged.RemoveListener(SetSFXVolume);
            sfxVolumeSlider.onValueChanged.AddListener(SetSFXVolume);
        }

        if (musicVolumeSlider != null)
        {
            musicVolumeSlider.onValueChanged.RemoveListener(SetMusicVolume);
            musicVolumeSlider.onValueChanged.AddListener(SetMusicVolume);
        }

        if (environmentVolumeSlider != null)
        {
            environmentVolumeSlider.onValueChanged.RemoveListener(SetEnvironmentVolume);
            environmentVolumeSlider.onValueChanged.AddListener(SetEnvironmentVolume);
        }

        if (fullscreenToggle != null)
        {
            fullscreenToggle.onValueChanged.RemoveListener(SetFullscreen);
            fullscreenToggle.onValueChanged.AddListener(SetFullscreen);
        }

        if (qualityDropdown != null)
        {
            qualityDropdown.onValueChanged.RemoveListener(SetQualityLevel);
            qualityDropdown.onValueChanged.AddListener(SetQualityLevel);
        }
    }

    public void PlayAsRunner()
    {
        if (nameModalPanel != null)
        {
            pendingRoleChoice = NetworkRoleChoice.RunnerHost;
            OpenNameModal("Enter Runner Name");
        }
        else
        {
            ExecutePlayAsRunner();
        }
    }

    public void PlayAsSaboteurSolo()
    {

        NetworkSessionData.SelectedRole = NetworkRoleChoice.SaboteurClient;
        NetworkSessionData.ConnectionMode = NetworkConnectionMode.Host;
        NetworkSessionData.TargetRoomCode = "";
        NetworkSessionData.TargetIp = "";

        SceneManager.LoadScene(gameplaySceneName);
    }

    public void PlayAsSaboteur()
    {
        if (nameModalPanel != null)
        {
            pendingRoleChoice = NetworkRoleChoice.SaboteurClient;
            OpenNameModal("Enter Saboteur Name");
        }
        else
        {
            OpenJoinModal();
        }
    }

    private void OpenNameModal(string title)
    {
        SetMainButtonsInteractable(false);
        if (nameModalTitleText != null) nameModalTitleText.text = title;
        nameModalPanel.SetActive(true);

        bool isRunner = pendingRoleChoice == NetworkRoleChoice.RunnerHost;
        string roleKey = isRunner ? PlayerNameManager.PLAYER_PREFS_RUNNER_NAME_KEY : PlayerNameManager.PLAYER_PREFS_SABOTEUR_NAME_KEY;
        string defaultRoleName = isRunner ? PlayerNameManager.DEFAULT_RUNNER_NAME : PlayerNameManager.DEFAULT_SABOTEUR_NAME;

        string savedName = PlayerPrefs.GetString(roleKey, "");
        if (string.IsNullOrWhiteSpace(savedName) || savedName == defaultRoleName)
        {
            savedName = PlayerPrefs.GetString(PlayerNameManager.PLAYER_PREFS_NAME_KEY, "");
        }

        if (string.IsNullOrWhiteSpace(savedName))
        {
            savedName = defaultRoleName;
        }

        if (playerNameInputField != null)
        {
            playerNameInputField.text = savedName;
            playerNameInputField.Select();
            playerNameInputField.ActivateInputField();
        }
    }

    private void OnPlayerNameSubmitted(string input)
    {
        ConfirmNameFromModal();
    }

    public void ConfirmNameFromModal()
    {
        string chosenName = "";
        if (playerNameInputField != null)
        {
            chosenName = playerNameInputField.text.Trim();
        }

        bool isRunner = pendingRoleChoice == NetworkRoleChoice.RunnerHost;
        if (string.IsNullOrWhiteSpace(chosenName))
        {
            chosenName = isRunner ? PlayerNameManager.DEFAULT_RUNNER_NAME : PlayerNameManager.DEFAULT_SABOTEUR_NAME;
        }

        string roleKey = isRunner ? PlayerNameManager.PLAYER_PREFS_RUNNER_NAME_KEY : PlayerNameManager.PLAYER_PREFS_SABOTEUR_NAME_KEY;
        PlayerPrefs.SetString(roleKey, chosenName);
        PlayerPrefs.SetString(PlayerNameManager.PLAYER_PREFS_NAME_KEY, chosenName);
        PlayerPrefs.Save();

        if (PlayerNameManager.Instance != null)
        {
            if (isRunner)
            {
                PlayerNameManager.Instance.SetRunnerName(chosenName);
            }
            else
            {
                PlayerNameManager.Instance.SetSaboteurName(chosenName);
            }
            PlayerNameManager.Instance.SetLocalPlayerName(chosenName);
        }

        CloseNameModal();

        if (isRunner)
        {
            ExecutePlayAsRunner();
        }
        else
        {
            OpenJoinModal();
        }
    }

    public void CloseNameModal()
    {
        if (nameModalPanel != null) nameModalPanel.SetActive(false);
        SetMainButtonsInteractable(true);
    }

    private void ExecutePlayAsRunner()
    {

        NetworkSessionData.SelectedRole = NetworkRoleChoice.RunnerHost;
        NetworkSessionData.ConnectionMode = NetworkConnectionMode.Host;
        NetworkSessionData.TargetRoomCode = "";
        NetworkSessionData.TargetIp = "";

        SceneManager.LoadScene(gameplaySceneName);
    }

    private void OpenJoinModal()
    {
        if (joinModalPanel != null)
        {
            SetMainButtonsInteractable(false);
            joinModalPanel.SetActive(true);
            if (roomCodeInputField != null)
            {
                roomCodeInputField.text = PlayerPrefs.GetString("LastRoomCode", "");
                roomCodeInputField.Select();
                roomCodeInputField.ActivateInputField();
            }
        }
        else
        {

        }
    }

    public void ConfirmJoinFromInput()
    {
        string code = "";
        if (roomCodeInputField != null)
        {
            code = roomCodeInputField.text.Trim().ToUpperInvariant();
        }

        if (string.IsNullOrEmpty(code))
        {
            if (joinStatusText != null) joinStatusText.text = "Please enter a Join Code!";
            return;
        }

        PlayerPrefs.SetString("LastRoomCode", code);
        PlayerPrefs.Save();

        NetworkSessionData.SelectedRole = NetworkRoleChoice.SaboteurClient;
        NetworkSessionData.ConnectionMode = NetworkConnectionMode.Client;
        NetworkSessionData.TargetRoomCode = code;
        NetworkSessionData.TargetIp = "";

        SceneManager.LoadScene(gameplaySceneName);
    }

    public void PasteClipboardToJoinInput()
    {
        string clip = GUIUtility.systemCopyBuffer;
        if (!string.IsNullOrEmpty(clip))
        {
            string clean = clip.Trim().ToUpperInvariant();
            if (roomCodeInputField != null)
            {
                roomCodeInputField.text = clean;
            }
        }
    }

    private void OnRoomCodeInputChanged(string input)
    {
        if (roomCodeInputField == null || string.IsNullOrEmpty(input))
            return;

        string upper = input.ToUpperInvariant();
        if (roomCodeInputField.text != upper)
        {
            int caret = roomCodeInputField.caretPosition;
            roomCodeInputField.text = upper;
            roomCodeInputField.caretPosition = Mathf.Min(caret, upper.Length);
        }
    }

    public void CloseJoinModal()
    {
        if (joinModalPanel != null) joinModalPanel.SetActive(false);
        SetMainButtonsInteractable(true);
    }

    public void OpenLeaderboard()
    {
        if (leaderboardUIController != null)
        {
            leaderboardUIController.OpenLeaderboard();
        }
        else
        {
            LeaderboardUIController found = FindFirstObjectByType<LeaderboardUIController>();
            if (found != null)
            {
                found.OpenLeaderboard();
            }
            else
            {

            }
        }
    }

    public void OpenSettings()
    {
        if (settingsPanel != null)
        {
            SetMainButtonsInteractable(false);
            settingsPanel.SetActive(true);
            InitSettingsUIValues();
        }
        else
        {

        }
    }

    public void CloseSettings()
    {
        SaveSettings();
        if (settingsPanel != null) settingsPanel.SetActive(false);
        SetMainButtonsInteractable(true);
    }

    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    public void SetMasterVolume(float val)
    {
        masterVol = Mathf.Clamp01(val);
        PlayerPrefs.SetFloat("MasterVolume", masterVol);
        ApplyVolumesToAudioManager();
    }

    public void SetSFXVolume(float val)
    {
        sfxVol = Mathf.Clamp01(val);
        PlayerPrefs.SetFloat("SFXVolume", sfxVol);
        ApplyVolumesToAudioManager();
    }

    public void SetMusicVolume(float val)
    {
        musicVol = Mathf.Clamp01(val);
        PlayerPrefs.SetFloat("MusicVolume", musicVol);
        ApplyVolumesToAudioManager();
    }

    public void SetEnvironmentVolume(float val)
    {
        envVol = Mathf.Clamp01(val);
        PlayerPrefs.SetFloat("EnvironmentVolume", envVol);
        ApplyVolumesToAudioManager();
    }

    public void SetFullscreen(bool isFullscreen)
    {
        Screen.fullScreen = isFullscreen;
        PlayerPrefs.SetInt("Fullscreen", isFullscreen ? 1 : 0);
    }

    public void SetQualityLevel(int index)
    {
        QualitySettings.SetQualityLevel(index);
        PlayerPrefs.SetInt("QualityLevel", index);
    }

    private void InitSettingsUIValues()
    {
        if (masterVolumeSlider != null) masterVolumeSlider.value = masterVol;
        if (sfxVolumeSlider != null) sfxVolumeSlider.value = sfxVol;
        if (musicVolumeSlider != null) musicVolumeSlider.value = musicVol;
        if (environmentVolumeSlider != null) environmentVolumeSlider.value = envVol;
        if (fullscreenToggle != null) fullscreenToggle.isOn = Screen.fullScreen;
        if (qualityDropdown != null) qualityDropdown.value = QualitySettings.GetQualityLevel();
    }

    private void SetMainButtonsInteractable(bool interactable)
    {
        if (runnerButton != null) runnerButton.interactable = interactable;
        if (saboteurButton != null) saboteurButton.interactable = interactable;
        if (settingsButton != null) settingsButton.interactable = interactable;
        if (quitButton != null) quitButton.interactable = interactable;

        if (mainButtonsPanel != null)
        {
            CanvasGroup group = mainButtonsPanel.GetComponent<CanvasGroup>();
            if (group != null)
            {
                group.interactable = interactable;
                group.blocksRaycasts = interactable;
            }
        }
    }

    private void LoadSettings()
    {
        masterVol = PlayerPrefs.GetFloat("MasterVolume", 1.0f);
        sfxVol = PlayerPrefs.GetFloat("SFXVolume", 0.9f);
        musicVol = PlayerPrefs.GetFloat("MusicVolume", 0.75f);
        envVol = PlayerPrefs.GetFloat("EnvironmentVolume", 0.8f);

        if (PlayerPrefs.HasKey("QualityLevel"))
        {
            QualitySettings.SetQualityLevel(PlayerPrefs.GetInt("QualityLevel"));
        }
    }

    private void SaveSettings()
    {
        PlayerPrefs.SetFloat("MasterVolume", masterVol);
        PlayerPrefs.SetFloat("SFXVolume", sfxVol);
        PlayerPrefs.SetFloat("MusicVolume", musicVol);
        PlayerPrefs.SetFloat("EnvironmentVolume", envVol);
        PlayerPrefs.Save();
    }

    private void ApplyVolumesToAudioManager()
    {
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.MasterVolume = masterVol;
            AudioManager.Instance.SFXVolume = sfxVol;
            AudioManager.Instance.MusicVolume = musicVol;
            AudioManager.Instance.EnvironmentVolume = envVol;
        }
    }
}
