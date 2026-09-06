using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;

[DisallowMultipleComponent]
[AddComponentMenu("UI/Spike Control UI")]
public class SpikeControlUI : MonoBehaviour
{
    [Header("Station Reference")]
    [SerializeField] private SpikeControlStation controlStation;

    [Header("Root Panel")]
    [SerializeField] private GameObject rootPanel;

    [Header("Text Displays")]
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text stationStatusText;
    [SerializeField] private TMP_Text timerStatusText;
    [SerializeField] private TMP_Text intervalText;
    [SerializeField] private TMP_Text activeSpikeText;

    [Header("Control Buttons")]
    [SerializeField] private Button triggerButton;
    [SerializeField] private Button startSequenceButton;
    [SerializeField] private Button stopSequenceButton;
    [SerializeField] private Button toggleStationButton;
    [SerializeField] private Button closeButton;

    private bool isPanelOpen = true;

    private void Awake()
    {
        FindControlStation();
        BindButtonListeners();
    }

    private void Start()
    {
        FindControlStation();
        UpdateUI();
    }

    private void Update()
    {
        if (controlStation == null)
        {
            FindControlStation();
        }

        Keyboard kb = Keyboard.current;
        if (kb != null && (kb.tKey.wasPressedThisFrame || kb.mKey.wasPressedThisFrame))
        {
            TogglePanel();
        }

        UpdateUI();
    }

    private void BindButtonListeners()
    {
        if (triggerButton != null)
        {
            triggerButton.onClick.RemoveListener(OnTriggerClicked);
            triggerButton.onClick.AddListener(OnTriggerClicked);
        }

        if (startSequenceButton != null)
        {
            startSequenceButton.onClick.RemoveListener(OnStartSequenceClicked);
            startSequenceButton.onClick.AddListener(OnStartSequenceClicked);
        }

        if (stopSequenceButton != null)
        {
            stopSequenceButton.onClick.RemoveListener(OnStopSequenceClicked);
            stopSequenceButton.onClick.AddListener(OnStopSequenceClicked);
        }

        if (toggleStationButton != null)
        {
            toggleStationButton.onClick.RemoveListener(OnToggleStationClicked);
            toggleStationButton.onClick.AddListener(OnToggleStationClicked);
        }

        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(OnCloseClicked);
            closeButton.onClick.AddListener(OnCloseClicked);
        }
    }

    private void FindControlStation()
    {
        if (controlStation == null)
        {
            controlStation = FindFirstObjectByType<SpikeControlStation>();
        }
    }

    private bool IsLocalPlayerSaboteur()
    {
        NetworkPlayerRole[] players = FindObjectsByType<NetworkPlayerRole>(FindObjectsSortMode.None);
        foreach (NetworkPlayerRole player in players)
        {
            if (player.IsOwner && player.IsSaboteur())
                return true;
        }
        return false;
    }

    private void UpdateUI()
    {
        bool isSaboteur = IsLocalPlayerSaboteur();

        if (rootPanel != null)
        {
            bool shouldShow = isSaboteur && isPanelOpen;
            if (rootPanel.activeSelf != shouldShow)
            {
                rootPanel.SetActive(shouldShow);
            }
        }

        if (!isSaboteur || controlStation == null)
            return;

        bool isRunning = controlStation.IsSequenceRunning;
        bool isActive = controlStation.IsStationActive;

        if (stationStatusText != null)
        {
            stationStatusText.text = isRunning
                ? "<color=#00FF66>SEQUENCE RUNNING</color>"
                : (isActive ? "<color=#00CCFF>STATION READY</color>" : "<color=#888888>OFFLINE</color>");
        }

        if (timerStatusText != null)
        {
            timerStatusText.text = isRunning ? $"Interval: {controlStation.SpikeInterval:F1}s" : "Idle";
        }

        if (intervalText != null)
        {
            intervalText.text = $"{controlStation.SpikeInterval:F1}s";
        }

        if (activeSpikeText != null)
        {
            int activeIdx = controlStation.ActiveSpikeIndex;
            activeSpikeText.text = activeIdx >= 0 ? $"Spike #{activeIdx + 1}" : "None";
        }

        // Button interactability
        if (triggerButton != null)
        {
            triggerButton.interactable = isActive && !isRunning;
        }

        if (startSequenceButton != null)
        {
            startSequenceButton.interactable = isActive && !isRunning;
        }

        if (stopSequenceButton != null)
        {
            stopSequenceButton.interactable = isRunning;
        }

        if (toggleStationButton != null)
        {
            toggleStationButton.interactable = true;
        }
    }

    public void TogglePanel()
    {
        isPanelOpen = !isPanelOpen;
        if (rootPanel != null)
        {
            rootPanel.SetActive(isPanelOpen && IsLocalPlayerSaboteur());
        }
    }

    public void SetPanelVisible(bool visible)
    {
        isPanelOpen = visible;
        if (rootPanel != null)
        {
            rootPanel.SetActive(isPanelOpen && IsLocalPlayerSaboteur());
        }
    }

    public void OnTriggerClicked()
    {
        if (controlStation != null)
        {
            if (controlStation.IsSequenceRunning)
            {
                controlStation.RequestStopSequenceRpc();
            }
            else
            {
                controlStation.RequestStartSequenceRpc();
            }
        }
    }

    public void OnStartSequenceClicked()
    {
        if (controlStation != null)
        {
            controlStation.RequestStartSequenceRpc();
        }
    }

    public void OnStopSequenceClicked()
    {
        if (controlStation != null)
        {
            controlStation.RequestStopSequenceRpc();
        }
    }

    public void OnToggleStationClicked()
    {
        if (controlStation != null)
        {
            controlStation.RequestToggleStationRpc();
        }
    }

    public void OnCloseClicked()
    {
        SetPanelVisible(false);
    }
}
