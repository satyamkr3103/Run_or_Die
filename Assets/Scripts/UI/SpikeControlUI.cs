using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;
using UnityEngine.UI;

[DisallowMultipleComponent]
[AddComponentMenu("UI/Spike Control UI")]
public class SpikeControlUI : MonoBehaviour
{
    [Header("Station Reference")]
    [SerializeField] private SpikeControlStation controlStation;

    [Header("Optional Canvas UI References")]
    [SerializeField] private GameObject panelContainer;
    [SerializeField] private TMP_Text statusText;
    [SerializeField] private TMP_Text intervalText;
    [SerializeField] private Button startSequenceButton;
    [SerializeField] private Button stopSequenceButton;
    [SerializeField] private Button toggleStationButton;

    [Header("GUI Configuration")]
    [SerializeField] private bool enableOnScreenGUI = true;
    [SerializeField] private Vector2 guiPosition = new Vector2(20, 160);
    [SerializeField] private Vector2 guiSize = new Vector2(320, 480);

    private bool isExpanded = true;
    private GUIStyle headerStyle;
    private GUIStyle buttonStyle;
    private GUIStyle labelStyle;
    private GUIStyle cardStyle;
    private bool stylesInitialized;
    private Vector2 spikeScrollPos;

    private void Start()
    {
        FindControlStation();
    }

    private void Update()
    {
        if (controlStation == null)
        {
            FindControlStation();
        }

        // Toggle UI panel with 'T' or 'M'
        Keyboard kb = Keyboard.current;
        if (kb != null && (kb.tKey.wasPressedThisFrame || kb.mKey.wasPressedThisFrame))
        {
            isExpanded = !isExpanded;
        }

        UpdateCanvasUI();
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

    private void UpdateCanvasUI()
    {
        if (!IsLocalPlayerSaboteur())
        {
            if (panelContainer != null && panelContainer.activeSelf)
            {
                panelContainer.SetActive(false);
            }
            return;
        }

        if (panelContainer != null && !panelContainer.activeSelf)
        {
            panelContainer.SetActive(true);
        }

        if (controlStation == null)
            return;

        if (statusText != null)
        {
            statusText.text = controlStation.IsSequenceRunning
                ? "<color=#00FF66>SEQUENCE RUNNING</color>"
                : (controlStation.IsStationActive ? "<color=#00CCFF>STATION READY</color>" : "<color=#888888>OFFLINE</color>");
        }

        if (intervalText != null)
        {
            intervalText.text = $"{controlStation.SpikeInterval:F1}s";
        }
    }

    private void InitStyles()
    {
        if (stylesInitialized) return;

        headerStyle = new GUIStyle(GUI.skin.box)
        {
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };

        buttonStyle = new GUIStyle(GUI.skin.button)
        {
            fontSize = 12,
            fontStyle = FontStyle.Bold
        };

        labelStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 11,
            alignment = TextAnchor.MiddleLeft
        };

        cardStyle = new GUIStyle(GUI.skin.box)
        {
            padding = new RectOffset(8, 8, 8, 8)
        };

        stylesInitialized = true;
    }

    private void OnGUI()
    {
        if (!enableOnScreenGUI || !IsLocalPlayerSaboteur())
            return;

        InitStyles();

        // Responsive position: Top-Left under Saboteur Camera info
        Rect windowRect = new Rect(guiPosition.x, guiPosition.y, guiSize.x, isExpanded ? guiSize.y : 40);

        Color originalBg = GUI.backgroundColor;
        Color originalColor = GUI.color;

        GUI.backgroundColor = new Color(0.1f, 0.12f, 0.16f, 0.95f);
        GUILayout.BeginArea(windowRect, cardStyle);

        // Header Title Bar with Expand/Collapse
        GUILayout.BeginHorizontal();
        GUI.color = new Color(1.0f, 0.4f, 0.2f);
        GUILayout.Label("<b>▲ MOUNTAIN SPIKE CONTROL</b>", headerStyle, GUILayout.Height(28));
        GUI.color = Color.white;

        if (GUILayout.Button(isExpanded ? "▲" : "▼", GUILayout.Width(28), GUILayout.Height(28)))
        {
            isExpanded = !isExpanded;
        }
        GUILayout.EndHorizontal();

        if (isExpanded)
        {
            if (controlStation == null)
            {
                GUILayout.Space(10);
                GUILayout.Label("<color=#FF6666>Searching for Spike Control Station...</color>", labelStyle);
                GUILayout.EndArea();
                GUI.backgroundColor = originalBg;
                GUI.color = originalColor;
                return;
            }

            GUILayout.Space(6);

            // Status Row
            GUILayout.BeginHorizontal();
            GUILayout.Label("<b>Station Status:</b>", labelStyle, GUILayout.Width(100));
            if (!controlStation.IsStationActive)
            {
                GUI.color = new Color(0.6f, 0.6f, 0.6f);
                GUILayout.Label("OFFLINE", labelStyle);
            }
            else if (controlStation.IsSequenceRunning)
            {
                GUI.color = new Color(0.2f, 1.0f, 0.4f);
                GUILayout.Label("● ACTIVE SEQUENCE", labelStyle);
            }
            else
            {
                GUI.color = new Color(0.2f, 0.8f, 1.0f);
                GUILayout.Label("● READY", labelStyle);
            }
            GUI.color = Color.white;
            GUILayout.EndHorizontal();

            GUILayout.Space(6);

            // Interval Controls
            GUILayout.BeginVertical(cardStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label($"<b>Timing Interval:</b> <color=#00FFAA>{controlStation.SpikeInterval:F1}s</color>", labelStyle);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("2.0s", buttonStyle)) controlStation.RequestSetIntervalRpc(2.0f);
            if (GUILayout.Button("3.0s", buttonStyle)) controlStation.RequestSetIntervalRpc(3.0f);
            if (GUILayout.Button("4.0s", buttonStyle)) controlStation.RequestSetIntervalRpc(4.0f);
            if (GUILayout.Button("5.0s", buttonStyle)) controlStation.RequestSetIntervalRpc(5.0f);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("- 0.5s", buttonStyle)) controlStation.RequestSetIntervalRpc(controlStation.SpikeInterval - 0.5f);
            if (GUILayout.Button("+ 0.5s", buttonStyle)) controlStation.RequestSetIntervalRpc(controlStation.SpikeInterval + 0.5f);
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();

            GUILayout.Space(6);

            // Master Sequence Start / Stop Trigger
            if (!controlStation.IsSequenceRunning)
            {
                GUI.backgroundColor = new Color(0.1f, 0.75f, 0.3f);
                if (GUILayout.Button("▶ START SEQUENCE", buttonStyle, GUILayout.Height(34)))
                {
                    controlStation.RequestStartSequenceRpc();
                }
            }
            else
            {
                GUI.backgroundColor = new Color(0.85f, 0.2f, 0.2f);
                if (GUILayout.Button("■ STOP SEQUENCE", buttonStyle, GUILayout.Height(34)))
                {
                    controlStation.RequestStopSequenceRpc();
                }
            }
            GUI.backgroundColor = new Color(0.1f, 0.12f, 0.16f, 0.95f);

            GUILayout.Space(8);

            // Spikes List & Manual Triggers
            GUILayout.Label("<b>Underground Spikes:</b>", labelStyle);
            spikeScrollPos = GUILayout.BeginScrollView(spikeScrollPos, GUILayout.Height(180));

            var spikes = controlStation.Spikes;
            if (spikes != null && spikes.Count > 0)
            {
                for (int i = 0; i < spikes.Count; i++)
                {
                    MountainSpike spike = spikes[i];
                    if (spike == null) continue;

                    GUILayout.BeginHorizontal(cardStyle);

                    // Spike Number & State Badge
                    string stateBadge = spike.CurrentState switch
                    {
                        SpikeState.Underground => "<color=#00EEFF>READY</color>",
                        SpikeState.Warning => "<color=#FFAA00>RUMBLE</color>",
                        SpikeState.Emerging => "<color=#FF3300>EMERGE</color>",
                        SpikeState.Active => "<color=#FF0000>ACTIVE</color>",
                        SpikeState.Retracting => "<color=#888888>RETRACT</color>",
                        _ => "READY"
                    };

                    GUILayout.Label($"<b>#{spike.SpikeNumber}</b> {stateBadge}", labelStyle, GUILayout.Width(130));

                    // Manual Trigger Button
                    bool canTrigger = controlStation.IsStationActive && spike.CurrentState == SpikeState.Underground;
                    GUI.enabled = canTrigger;
                    if (GUILayout.Button("TRIGGER", buttonStyle, GUILayout.Width(80), GUILayout.Height(22)))
                    {
                        controlStation.RequestTriggerSpikeRpc(i);
                    }
                    GUI.enabled = true;

                    GUILayout.EndHorizontal();
                }
            }
            else
            {
                GUILayout.Label("<color=#888888>No spikes connected to station.</color>", labelStyle);
            }

            GUILayout.EndScrollView();

            GUILayout.Space(4);
            GUILayout.Label("<size=9><color=#8899AA>Tip: Runner only hears 3D rumble. Predict their climb & trap!</color></size>", labelStyle);
        }

        GUILayout.EndArea();

        GUI.backgroundColor = originalBg;
        GUI.color = originalColor;
    }
}
