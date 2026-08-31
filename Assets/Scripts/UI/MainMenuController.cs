using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using TMPro;

public class MainMenuController : MonoBehaviour
{
    [Header("Scenes")]
    [SerializeField] private string gameplaySceneName = "Prototype";

    [Header("Menu Buttons (Auto-detected if left empty)")]
    [SerializeField] private Button runnerButton;
    [SerializeField] private Button saboteurButton;
    [SerializeField] private Button settingsButton;
    [SerializeField] private Button quitButton;

    [Header("Optional Canvas Panels")]
    [SerializeField] private GameObject mainButtonsPanel;
    [SerializeField] private GameObject settingsPanel;
    [SerializeField] private GameObject joinModalPanel;
    [SerializeField] private TMP_InputField roomCodeInputField;
    [SerializeField] private TMP_Text joinStatusText;

    [Header("Settings UI Sliders (Optional)")]
    [SerializeField] private Slider masterVolumeSlider;
    [SerializeField] private Slider sfxVolumeSlider;
    [SerializeField] private Slider musicVolumeSlider;
    [SerializeField] private Slider environmentVolumeSlider;

    private string enteredRoomCode = "";
    private bool showBuiltInJoinDialog = false;
    private bool showBuiltInSettingsDialog = false;
    private float masterVol = 1.0f;
    private float sfxVol = 0.9f;
    private float musicVol = 0.75f;
    private float envVol = 0.8f;

    private GUIStyle dialogBoxStyle;
    private GUIStyle dialogHeaderStyle;
    private GUIStyle dialogLabelStyle;
    private GUIStyle dialogInputStyle;
    private GUIStyle dialogButtonStyle;
    private bool stylesInit = false;

    private void Awake()
    {
        AutoBindButtons();
        LoadSettings();
    }

    private void Start()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (joinModalPanel != null) joinModalPanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (mainButtonsPanel != null) mainButtonsPanel.SetActive(true);

        ApplyVolumesToAudioManager();
    }

    private void AutoBindButtons()
    {
        Button[] buttons = GetComponentsInChildren<Button>(true);

        foreach (Button btn in buttons)
        {
            TMP_Text tmp = btn.GetComponentInChildren<TMP_Text>();
            Text legacyText = btn.GetComponentInChildren<Text>();
            string label = "";

            if (tmp != null) label = tmp.text.ToLowerInvariant();
            else if (legacyText != null) label = legacyText.text.ToLowerInvariant();
            else label = btn.gameObject.name.ToLowerInvariant();

            if (runnerButton == null && label.Contains("runner"))
            {
                runnerButton = btn;
            }
            else if (saboteurButton == null && label.Contains("saboteur"))
            {
                saboteurButton = btn;
            }
            else if (settingsButton == null && label.Contains("setting"))
            {
                settingsButton = btn;
            }
            else if (quitButton == null && label.Contains("quit"))
            {
                quitButton = btn;
            }
        }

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
    }

    public void PlayAsRunner()
    {
        NetworkSessionData.SelectedRole = NetworkRoleChoice.RunnerHost;
        NetworkSessionData.ConnectionMode = NetworkConnectionMode.Host;
        NetworkSessionData.TargetRoomCode = NetworkTestUI.IpToRoomCode(NetworkTestUI.DetectLocalIPv4());
        NetworkSessionData.TargetIp = "127.0.0.1";

        SceneManager.LoadScene(gameplaySceneName);
    }

    public void PlayAsSaboteurSolo()
    {
        NetworkSessionData.SelectedRole = NetworkRoleChoice.SaboteurClient;
        NetworkSessionData.ConnectionMode = NetworkConnectionMode.Host;
        NetworkSessionData.TargetRoomCode = NetworkTestUI.IpToRoomCode(NetworkTestUI.DetectLocalIPv4());
        NetworkSessionData.TargetIp = "127.0.0.1";

        SceneManager.LoadScene(gameplaySceneName);
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (showBuiltInJoinDialog || (joinModalPanel != null && joinModalPanel.activeSelf))
            {
                CloseJoinModal();
            }
            else if (showBuiltInSettingsDialog || (settingsPanel != null && settingsPanel.activeSelf))
            {
                CloseSettings();
            }
        }
    }

    private void SetMainButtonsInteractable(bool interactable)
    {
        if (runnerButton != null) runnerButton.interactable = interactable;
        if (saboteurButton != null) saboteurButton.interactable = interactable;
        if (settingsButton != null) settingsButton.interactable = interactable;
        if (quitButton != null) quitButton.interactable = interactable;

        GraphicRaycaster raycaster = GetComponent<GraphicRaycaster>();
        if (raycaster != null)
        {
            if (joinModalPanel == null && settingsPanel == null)
            {
                raycaster.enabled = interactable;
            }
            else
            {
                raycaster.enabled = true;
            }
        }

        if (mainButtonsPanel != null)
        {
            mainButtonsPanel.SetActive(interactable);
        }
    }

    public void PlayAsSaboteur()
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
            enteredRoomCode = PlayerPrefs.GetString("LastRoomCode", "");
            showBuiltInJoinDialog = true;
            showBuiltInSettingsDialog = false;
            SetMainButtonsInteractable(false);
        }
    }

    public void ConfirmJoinFromInput()
    {
        string code = "";
        if (roomCodeInputField != null)
        {
            code = roomCodeInputField.text.Trim().ToUpperInvariant();
        }
        else
        {
            code = enteredRoomCode.Trim().ToUpperInvariant();
        }

        if (string.IsNullOrEmpty(code))
        {
            if (joinStatusText != null) joinStatusText.text = "Please enter a Room Code or IP!";
            return;
        }

        string targetIp = NetworkTestUI.RoomCodeToIp(code);
        if (string.IsNullOrEmpty(targetIp))
        {
            if (joinStatusText != null) joinStatusText.text = "Invalid Room Code format!";
            return;
        }

        PlayerPrefs.SetString("LastRoomCode", code);
        PlayerPrefs.Save();

        NetworkSessionData.SelectedRole = NetworkRoleChoice.SaboteurClient;
        NetworkSessionData.ConnectionMode = NetworkConnectionMode.Client;
        NetworkSessionData.TargetRoomCode = code;
        NetworkSessionData.TargetIp = targetIp;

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
            enteredRoomCode = clean;
        }
    }

    public void CloseJoinModal()
    {
        if (joinModalPanel != null) joinModalPanel.SetActive(false);
        showBuiltInJoinDialog = false;
        SetMainButtonsInteractable(true);
    }

    public void OpenSettings()
    {
        if (settingsPanel != null)
        {
            SetMainButtonsInteractable(false);
            settingsPanel.SetActive(true);

            if (masterVolumeSlider != null) masterVolumeSlider.value = masterVol;
            if (sfxVolumeSlider != null) sfxVolumeSlider.value = sfxVol;
            if (musicVolumeSlider != null) musicVolumeSlider.value = musicVol;
            if (environmentVolumeSlider != null) environmentVolumeSlider.value = envVol;
        }
        else
        {
            showBuiltInSettingsDialog = true;
            showBuiltInJoinDialog = false;
            SetMainButtonsInteractable(false);
        }
    }

    public void CloseSettings()
    {
        SaveSettings();
        if (settingsPanel != null) settingsPanel.SetActive(false);
        showBuiltInSettingsDialog = false;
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

    private void InitGUIStyles()
    {
        if (stylesInit) return;

        dialogBoxStyle = new GUIStyle(GUI.skin.box)
        {
            padding = new RectOffset(20, 20, 18, 18)
        };

        dialogHeaderStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        dialogHeaderStyle.normal.textColor = new Color(1f, 0.85f, 0.3f);

        dialogLabelStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 12,
            wordWrap = true
        };
        dialogLabelStyle.normal.textColor = Color.white;

        dialogInputStyle = new GUIStyle(GUI.skin.textField)
        {
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            fixedHeight = 34
        };
        dialogInputStyle.normal.textColor = new Color(1f, 0.95f, 0.5f);

        dialogButtonStyle = new GUIStyle(GUI.skin.button)
        {
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            fixedHeight = 32
        };

        stylesInit = true;
    }

    private void OnGUI()
    {
        if (!showBuiltInJoinDialog && !showBuiltInSettingsDialog)
            return;

        InitGUIStyles();

        if (showBuiltInJoinDialog)
        {
            DrawBuiltInJoinDialog();
        }
        else if (showBuiltInSettingsDialog)
        {
            DrawBuiltInSettingsDialog();
        }
    }

    private void DrawBuiltInJoinDialog()
    {
        float width = 420f;
        float height = 250f;
        float x = (Screen.width - width) * 0.5f;
        float y = (Screen.height - height) * 0.5f;

        GUILayout.BeginArea(new Rect(x, y, width, height), dialogBoxStyle);

        GUILayout.Label("JOIN GAME AS SABOTEUR", dialogHeaderStyle);
        GUILayout.Space(10);
        GUILayout.Label("Enter Room Code (from Luffy / Host laptop):", dialogLabelStyle);
        GUILayout.Space(4);

        GUILayout.BeginHorizontal();
        enteredRoomCode = GUILayout.TextField(enteredRoomCode.ToUpperInvariant(), dialogInputStyle);
        if (GUILayout.Button("Paste", GUILayout.Width(70), GUILayout.Height(34)))
        {
            PasteClipboardToJoinInput();
        }
        GUILayout.EndHorizontal();

        GUILayout.Space(12);

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("JOIN HOST", dialogButtonStyle))
        {
            ConfirmJoinFromInput();
        }
        if (GUILayout.Button("PLAY SOLO (TEST)", dialogButtonStyle))
        {
            PlayAsSaboteurSolo();
        }
        if (GUILayout.Button("CANCEL", dialogButtonStyle, GUILayout.Width(80)))
        {
            CloseJoinModal();
        }
        GUILayout.EndHorizontal();

        GUILayout.Space(10);
        GUILayout.Label("<color=#AAAAAA>Tip: Type 'LOCAL01' or leave blank to test on the same PC.</color>", dialogLabelStyle);

        GUILayout.EndArea();
    }

    private void DrawBuiltInSettingsDialog()
    {
        float width = 460f;
        float height = 360f;
        float x = (Screen.width - width) * 0.5f;
        float y = (Screen.height - height) * 0.5f;

        GUILayout.BeginArea(new Rect(x, y, width, height), dialogBoxStyle);

        GUILayout.Label("AUDIO & GAME SETTINGS", dialogHeaderStyle);
        GUILayout.Space(10);

        GUILayout.Label($"Master Volume: {Mathf.RoundToInt(masterVol * 100)}%", dialogLabelStyle);
        float newMaster = GUILayout.HorizontalSlider(masterVol, 0f, 1f);
        if (Mathf.Abs(newMaster - masterVol) > 0.001f) SetMasterVolume(newMaster);

        GUILayout.Space(6);
        GUILayout.Label($"SFX Volume: {Mathf.RoundToInt(sfxVol * 100)}%", dialogLabelStyle);
        float newSfx = GUILayout.HorizontalSlider(sfxVol, 0f, 1f);
        if (Mathf.Abs(newSfx - sfxVol) > 0.001f) SetSFXVolume(newSfx);

        GUILayout.Space(6);
        GUILayout.Label($"Music Volume: {Mathf.RoundToInt(musicVol * 100)}%", dialogLabelStyle);
        float newMusic = GUILayout.HorizontalSlider(musicVol, 0f, 1f);
        if (Mathf.Abs(newMusic - musicVol) > 0.001f) SetMusicVolume(newMusic);

        GUILayout.Space(6);
        GUILayout.Label($"Environment Volume: {Mathf.RoundToInt(envVol * 100)}%", dialogLabelStyle);
        float newEnv = GUILayout.HorizontalSlider(envVol, 0f, 1f);
        if (Mathf.Abs(newEnv - envVol) > 0.001f) SetEnvironmentVolume(newEnv);

        GUILayout.Space(12);

        GUILayout.BeginHorizontal();
        bool isFull = Screen.fullScreen;
        bool newFull = GUILayout.Toggle(isFull, " Fullscreen Mode");
        if (newFull != isFull) SetFullscreen(newFull);
        GUILayout.EndHorizontal();

        GUILayout.Space(16);

        if (GUILayout.Button("BACK TO MENU", dialogButtonStyle))
        {
            CloseSettings();
        }

        GUILayout.EndArea();
    }
}
