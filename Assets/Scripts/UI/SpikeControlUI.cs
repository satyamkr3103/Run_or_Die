using System.Collections.Generic;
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

    [Header("Initial State")]
    [Tooltip("Whether the panel starts open or closed at scene start.")]
    [SerializeField] private bool startsOpen = false;

    [Header("Header & General Controls")]
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private Button toggleButton;
    [SerializeField] private Button closeButton;

    [Header("Panel Animation")]
    [Tooltip("Animator attached to the panel to trigger open and close animations.")]
    [SerializeField] private Animator panelAnimator;

    [Tooltip("Name of the state or trigger in Animator to play when opening the panel.")]
    [SerializeField] private string openAnimationName = "OpeningAnim";

    [Tooltip("Name of the state or trigger in Animator to play when closing the panel.")]
    [SerializeField] private string closeAnimationName = "ClosingAnim";

    [Tooltip("Optional Animator bool parameter (e.g. 'IsOpen'). Leave empty if using direct clip or trigger names.")]
    [SerializeField] private string isOpenBoolParameter = "IsOpen";

    [Tooltip("Optional legacy Animation component.")]
    [SerializeField] private Animation panelLegacyAnimation;

    [Tooltip("Optional AnimationClip to play when opening.")]
    [SerializeField] private AnimationClip openAnimationClip;

    [Tooltip("Optional AnimationClip to play when closing.")]
    [SerializeField] private AnimationClip closeAnimationClip;

    [Header("Spike Buttons Container & Prefab")]
    [Tooltip("Parent transform where individual spike buttons/rows are placed or instantiated.")]
    [SerializeField] private Transform spikeButtonsContainer;

    [Tooltip("Prefab for a single spike row containing a Button and text labels. If null, pre-existing children in spikeButtonsContainer are used, or a fallback UI is created.")]
    [SerializeField] private GameObject spikeButtonPrefab;

    private class SpikeButtonEntry
    {
        public int spikeIndex;
        public GameObject rootObject;
        public Button triggerButton;
        public TMP_Text labelText;
        public TMP_Text buttonText;
        public bool? lastCanTrigger;
        public string lastButtonText;
    }

    private readonly List<SpikeButtonEntry> spikeButtons = new List<SpikeButtonEntry>();
    private bool isPanelOpen = false;
    private int lastBoundSpikeCount = -1;
    private float nextStationSearchTime = 0f;
    public static SpikeControlUI Instance { get; private set; }

    private float nextRoleCheckTime = 0f;
    private bool cachedIsSaboteur = false;

    private void Awake()
    {
        Instance = this;
        isPanelOpen = startsOpen;
        FindControlStation();
        FindAnimatorComponents();
        BindGeneralButtons();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void OnEnable()
    {
        BindGeneralButtons();
    }

    private void Start()
    {
        FindControlStation();
        FindAnimatorComponents();
        BindGeneralButtons();
        BuildOrBindSpikeButtons();

        PlayPanelAnimation(isPanelOpen);
        UpdateUI(force: true);
    }

    private void Update()
    {
        if (controlStation == null && Time.time >= nextStationSearchTime)
        {
            nextStationSearchTime = Time.time + 1.0f;
            FindControlStation();
            if (controlStation != null)
            {
                BuildOrBindSpikeButtons();
                UpdateUI(force: true);
            }
        }

        Keyboard kb = Keyboard.current;
        if (kb != null && (kb.tKey.wasPressedThisFrame || kb.mKey.wasPressedThisFrame))
        {
            TogglePanel();
        }

        UpdateUI(force: false);
    }

    private void FindAnimatorComponents()
    {
        if (panelAnimator == null)
        {
            if (rootPanel != null)
            {
                panelAnimator = rootPanel.GetComponent<Animator>();
            }
            if (panelAnimator == null)
            {
                panelAnimator = GetComponentInChildren<Animator>(true);
            }
            if (panelAnimator == null)
            {
                panelAnimator = GetComponentInParent<Animator>();
            }
        }

        if (panelLegacyAnimation == null && rootPanel != null)
        {
            panelLegacyAnimation = rootPanel.GetComponent<Animation>();
        }
    }

    private void BindGeneralButtons()
    {
        if (toggleButton != null)
        {
            toggleButton.onClick.RemoveListener(OnToggleButtonClicked);
            toggleButton.onClick.AddListener(OnToggleButtonClicked);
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
        if (Time.time >= nextRoleCheckTime)
        {
            nextRoleCheckTime = Time.time + 0.5f;
            cachedIsSaboteur = MountainSpike.CheckIsLocalSaboteur();
        }
        return cachedIsSaboteur;
    }

    private Transform GetEffectiveContainer()
    {
        if (spikeButtonsContainer == null)
            return null;

        ScrollRect scrollRect = spikeButtonsContainer.GetComponent<ScrollRect>();
        if (scrollRect != null && scrollRect.content != null)
        {
            return scrollRect.content;
        }

        Transform viewport = spikeButtonsContainer.Find("Viewport");
        if (viewport != null)
        {
            Transform content = viewport.Find("Content");
            if (content != null)
                return content;
            return viewport;
        }

        Transform directContent = spikeButtonsContainer.Find("Content");
        if (directContent != null)
            return directContent;

        return spikeButtonsContainer;
    }

    private void EnsureContainerLayout(Transform container)
    {
        if (container == null)
            return;

        if (container.GetComponent<LayoutGroup>() == null)
        {
            VerticalLayoutGroup vlg = container.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 6f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            vlg.padding = new RectOffset(4, 4, 4, 4);
        }

        if (container.GetComponent<ContentSizeFitter>() == null)
        {
            ContentSizeFitter csf = container.gameObject.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }
    }

    private void BuildOrBindSpikeButtons()
    {
        if (controlStation == null)
            return;

        IReadOnlyList<MountainSpike> spikes = controlStation.Spikes;
        if (spikes == null || spikes.Count == 0)
            return;

        if (lastBoundSpikeCount == spikes.Count && spikeButtons.Count == spikes.Count)
            return;

        Transform targetContainer = GetEffectiveContainer();

        foreach (var entry in spikeButtons)
        {
            if (entry.rootObject != null && entry.rootObject.transform.parent == targetContainer && spikeButtonPrefab != null)
            {
                Destroy(entry.rootObject);
            }
        }
        spikeButtons.Clear();

        if (spikeButtonPrefab != null && targetContainer != null)
        {
            EnsureContainerLayout(targetContainer);

            for (int i = 0; i < spikes.Count; i++)
            {
                int index = i;
                GameObject row = Instantiate(spikeButtonPrefab, targetContainer);
                row.name = $"SpikeRow_{index + 1}";
                row.SetActive(true);

                RectTransform rowRt = row.GetComponent<RectTransform>();
                if (rowRt != null)
                {
                    rowRt.localScale = Vector3.one;
                    rowRt.localPosition = Vector3.zero;
                    rowRt.localRotation = Quaternion.identity;
                    rowRt.anchorMin = new Vector2(0f, 1f);
                    rowRt.anchorMax = new Vector2(1f, 1f);
                    rowRt.pivot = new Vector2(0.5f, 1f);
                    rowRt.anchoredPosition = Vector2.zero;
                    rowRt.sizeDelta = new Vector2(0f, rowRt.sizeDelta.y > 10f ? rowRt.sizeDelta.y : 38f);
                }

                Button btn = row.GetComponentInChildren<Button>(true);
                TMP_Text[] texts = row.GetComponentsInChildren<TMP_Text>(true);

                TMP_Text label = null;
                TMP_Text btnText = null;

                if (btn != null)
                {
                    btnText = btn.GetComponentInChildren<TMP_Text>(true);
                }

                foreach (TMP_Text t in texts)
                {
                    if (t != btnText)
                    {
                        label = t;
                        break;
                    }
                }

                if (label != null)
                {
                    label.text = $"Spike #{index + 1}";
                }

                if (btn != null)
                {
                    btn.onClick.RemoveAllListeners();
                    btn.onClick.AddListener(() => OnSpikeTriggerClicked(index));
                }

                spikeButtons.Add(new SpikeButtonEntry
                {
                    spikeIndex = index,
                    rootObject = row,
                    triggerButton = btn,
                    labelText = label,
                    buttonText = btnText
                });
            }

            lastBoundSpikeCount = spikes.Count;
            return;
        }

        if (targetContainer != null && targetContainer.childCount > 0)
        {
            Button[] childButtons = targetContainer.GetComponentsInChildren<Button>(true);
            if (childButtons != null && childButtons.Length > 0)
            {
                for (int i = 0; i < childButtons.Length && i < spikes.Count; i++)
                {
                    int index = i;
                    Button btn = childButtons[i];
                    TMP_Text btnText = btn.GetComponentInChildren<TMP_Text>(true);
                    TMP_Text label = null;

                    TMP_Text[] rowTexts = btn.transform.parent != null
                        ? btn.transform.parent.GetComponentsInChildren<TMP_Text>(true)
                        : btn.GetComponentsInChildren<TMP_Text>(true);

                    foreach (TMP_Text t in rowTexts)
                    {
                        if (t != btnText)
                        {
                            label = t;
                            break;
                        }
                    }

                    if (label != null)
                    {
                        label.text = $"Spike #{index + 1}";
                    }

                    btn.onClick.RemoveAllListeners();
                    btn.onClick.AddListener(() => OnSpikeTriggerClicked(index));

                    spikeButtons.Add(new SpikeButtonEntry
                    {
                        spikeIndex = index,
                        rootObject = btn.gameObject,
                        triggerButton = btn,
                        labelText = label,
                        buttonText = btnText
                    });
                }

                lastBoundSpikeCount = spikes.Count;
                return;
            }
        }

        BuildFallbackUI(spikes);
        lastBoundSpikeCount = spikes.Count;
    }

    private void BuildFallbackUI(IReadOnlyList<MountainSpike> spikes)
    {
        Transform parentContainer = spikeButtonsContainer;

        if (parentContainer == null)
        {
            GameObject containerObj = new GameObject("SpikeButtons_AutoContainer");
            containerObj.transform.SetParent(rootPanel != null ? rootPanel.transform : transform, false);

            RectTransform rt = containerObj.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.1f, 0.1f);
            rt.anchorMax = new Vector2(0.9f, 0.85f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            VerticalLayoutGroup vlg = containerObj.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 6f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter csf = containerObj.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            parentContainer = containerObj.transform;
            spikeButtonsContainer = parentContainer;
        }

        for (int i = 0; i < spikes.Count; i++)
        {
            int index = i;
            GameObject rowObj = new GameObject($"SpikeRow_{index + 1}");
            rowObj.transform.SetParent(parentContainer, false);

            RectTransform rowRt = rowObj.AddComponent<RectTransform>();
            rowRt.sizeDelta = new Vector2(0, 36f);

            HorizontalLayoutGroup hlg = rowObj.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;

            GameObject labelObj = new GameObject("Label");
            labelObj.transform.SetParent(rowObj.transform, false);
            TMP_Text label = labelObj.AddComponent<TextMeshProUGUI>();
            label.text = $"Spike #{index + 1}";
            label.fontSize = 16;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.color = Color.white;
            RectTransform labelRt = labelObj.GetComponent<RectTransform>();
            labelRt.sizeDelta = new Vector2(120f, 0);

            GameObject btnObj = new GameObject("TriggerButton");
            btnObj.transform.SetParent(rowObj.transform, false);
            Image btnImg = btnObj.AddComponent<Image>();
            btnImg.color = new Color(0.2f, 0.4f, 0.8f, 0.9f);
            Button btn = btnObj.AddComponent<Button>();
            btn.targetGraphic = btnImg;
            RectTransform btnRt = btnObj.GetComponent<RectTransform>();
            btnRt.sizeDelta = new Vector2(100f, 0);

            GameObject btnTextObj = new GameObject("BtnText");
            btnTextObj.transform.SetParent(btnObj.transform, false);
            TMP_Text btnText = btnTextObj.AddComponent<TextMeshProUGUI>();
            btnText.text = "TRIGGER";
            btnText.fontSize = 14;
            btnText.alignment = TextAlignmentOptions.Center;
            btnText.color = Color.white;
            RectTransform btnTextRt = btnTextObj.GetComponent<RectTransform>();
            btnTextRt.anchorMin = Vector2.zero;
            btnTextRt.anchorMax = Vector2.one;
            btnTextRt.offsetMin = Vector2.zero;
            btnTextRt.offsetMax = Vector2.zero;

            btn.onClick.AddListener(() => OnSpikeTriggerClicked(index));

            spikeButtons.Add(new SpikeButtonEntry
            {
                spikeIndex = index,
                rootObject = rowObj,
                triggerButton = btn,
                labelText = label,
                buttonText = btnText
            });
        }
    }

    private void UpdateUI(bool force = false)
    {
        bool isSaboteur = IsLocalPlayerSaboteur();

        if (rootPanel != null && panelAnimator == null && panelLegacyAnimation == null)
        {
            bool shouldShow = isSaboteur && isPanelOpen;
            if (rootPanel.activeSelf != shouldShow)
            {
                rootPanel.SetActive(shouldShow);
            }
        }

        if (!isSaboteur || controlStation == null)
            return;

        if (!isPanelOpen && !force)
            return;

        IReadOnlyList<MountainSpike> spikes = controlStation.Spikes;
        if (spikes == null)
            return;

        if (spikeButtons.Count != spikes.Count)
        {
            BuildOrBindSpikeButtons();
        }

        bool isStationActive = controlStation.IsStationActive;

        if (toggleButton != null && !toggleButton.interactable)
        {
            toggleButton.interactable = true;
        }

        for (int i = 0; i < spikeButtons.Count; i++)
        {
            SpikeButtonEntry entry = spikeButtons[i];
            if (entry.spikeIndex < 0 || entry.spikeIndex >= spikes.Count)
                continue;

            MountainSpike spike = spikes[entry.spikeIndex];
            if (spike == null)
                continue;

            bool isUnderground = spike.CurrentState == SpikeState.Underground;
            bool canTrigger = isStationActive && isUnderground;

            if (force || !entry.lastCanTrigger.HasValue || entry.lastCanTrigger.Value != canTrigger)
            {
                entry.lastCanTrigger = canTrigger;
                if (entry.triggerButton != null)
                {
                    entry.triggerButton.interactable = canTrigger;
                }
            }

            if (entry.buttonText != null)
            {
                string targetText;
                if (!isStationActive)
                {
                    targetText = "OFFLINE";
                }
                else if (isUnderground)
                {
                    targetText = "TRIGGER";
                }
                else
                {
                    targetText = spike.CurrentState switch
                    {
                        SpikeState.Warning => "WARNING",
                        SpikeState.Emerging => "EMERGING",
                        SpikeState.Active => "ACTIVE",
                        SpikeState.Retracting => "RETRACTING",
                        _ => "BUSY"
                    };
                }

                if (force || entry.lastButtonText != targetText)
                {
                    entry.lastButtonText = targetText;
                    entry.buttonText.text = targetText;
                }
            }
        }
    }

    public void TogglePanel()
    {
        SetPanelVisible(!isPanelOpen);
    }

    public void SetPanelVisible(bool visible)
    {
        isPanelOpen = visible;

        bool isSaboteur = IsLocalPlayerSaboteur();
        if (!isSaboteur)
        {
            if (rootPanel != null && rootPanel.activeSelf)
            {
                rootPanel.SetActive(false);
            }
            return;
        }

        if (rootPanel != null && !rootPanel.activeSelf)
        {
            rootPanel.SetActive(true);
        }

        PlayPanelAnimation(visible);
        if (visible)
        {
            UpdateUI(force: true);
        }
    }

    private void PlayPanelAnimation(bool open)
    {
        FindAnimatorComponents();

        string targetAnim = open ? openAnimationName : closeAnimationName;

        if (panelAnimator != null)
        {
            if (!panelAnimator.gameObject.activeInHierarchy)
            {
                panelAnimator.gameObject.SetActive(true);
            }
            panelAnimator.enabled = true;

            if (!string.IsNullOrEmpty(isOpenBoolParameter) && HasAnimatorParameter(panelAnimator, isOpenBoolParameter, AnimatorControllerParameterType.Bool))
            {
                panelAnimator.SetBool(isOpenBoolParameter, open);
            }

            if (!string.IsNullOrEmpty(targetAnim))
            {
                if (HasAnimatorParameter(panelAnimator, targetAnim, AnimatorControllerParameterType.Trigger))
                {
                    panelAnimator.SetTrigger(targetAnim);
                }
                else
                {
                    panelAnimator.Play(targetAnim, 0, 0f);
                    panelAnimator.Update(0f);
                }
            }
        }

        if (panelLegacyAnimation != null)
        {
            AnimationClip targetClip = open ? openAnimationClip : closeAnimationClip;
            if (targetClip != null)
            {
                if (panelLegacyAnimation.GetClip(targetClip.name) == null)
                {
                    panelLegacyAnimation.AddClip(targetClip, targetClip.name);
                }
                panelLegacyAnimation.Play(targetClip.name);
            }
            else
            {
                if (!string.IsNullOrEmpty(targetAnim) && panelLegacyAnimation[targetAnim] != null)
                {
                    panelLegacyAnimation.Play(targetAnim);
                }
            }
        }
    }

    private bool HasAnimatorParameter(Animator animator, string paramName, AnimatorControllerParameterType type)
    {
        if (animator == null || string.IsNullOrEmpty(paramName))
            return false;

        foreach (var param in animator.parameters)
        {
            if (param.name == paramName && param.type == type)
                return true;
        }
        return false;
    }

    public void OnSpikeTriggerClicked(int spikeIndex)
    {
        if (controlStation == null)
        {
            FindControlStation();
        }

        if (controlStation != null)
        {
            controlStation.RequestTriggerSpikeRpc(spikeIndex);
        }
    }

    public void OnToggleButtonClicked()
    {
        TogglePanel();
    }

    public void OnCloseClicked()
    {
        SetPanelVisible(false);
    }
}
