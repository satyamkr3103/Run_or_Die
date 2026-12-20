using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class LeaderboardUIController : MonoBehaviour
{
    [Header("Leaderboard Main Window")]
    [SerializeField] private GameObject leaderboardMainPanel;

    [Header("Category Panels (Optional per-category views)")]
    [SerializeField] private GameObject overallPanel;
    [SerializeField] private GameObject runnerPanel;
    [SerializeField] private GameObject saboteurPanel;

    [Header("Category Tab Buttons")]
    [SerializeField] private Button overallTabButton;
    [SerializeField] private Button runnerTabButton;
    [SerializeField] private Button saboteurTabButton;
    [SerializeField] private Button refreshButton;
    [SerializeField] private Button closeButton;

    [Header("Content Container (Scroll Content)")]
    [Tooltip("Primary scroll view Content transform where entry prefabs will be instantiated.")]
    [SerializeField] private Transform entryContentContainer;
    [Tooltip("Optional separate Content transform for Overall category.")]
    [SerializeField] private Transform overallContentContainer;
    [Tooltip("Optional separate Content transform for Runner category.")]
    [SerializeField] private Transform runnerContentContainer;
    [Tooltip("Optional separate Content transform for Saboteur category.")]
    [SerializeField] private Transform saboteurContentContainer;

    [Header("Entry Prefab")]
    [SerializeField] private GameObject leaderboardEntryPrefab;

    [Header("Loading / Empty / Error State Panels")]
    [SerializeField] private GameObject loadingPanel;
    [SerializeField] private GameObject emptyPanel;
    [SerializeField] private GameObject errorPanel;
    [SerializeField] private TMP_Text errorText;
    [SerializeField] private TMP_Text emptyText;

    [Header("Local Player Rank & Score Display")]
    [SerializeField] private GameObject localPlayerRow;
    [SerializeField] private TMP_Text localRankText;
    [SerializeField] private TMP_Text localScoreText;
    [SerializeField] private TMP_Text localPlayerNameText;

    [Header("Header / Category Title")]
    [SerializeField] private TMP_Text categoryTitleText;

    [Header("Settings")]
    [SerializeField] private int maxEntriesToDisplay = 20;
    [SerializeField] private LeaderboardCategory defaultCategory = LeaderboardCategory.Overall;

    private LeaderboardCategory currentCategory = LeaderboardCategory.Overall;
    private bool isLoading = false;
    private Action onClosedCallback = null;

    private void Awake()
    {
        BindButtonListeners();
        SetupAllContainers();
    }

    private void Start()
    {
        currentCategory = defaultCategory;
        SetupAllContainers();
    }

    private void BindButtonListeners()
    {
        if (overallTabButton != null)
        {
            overallTabButton.onClick.RemoveListener(SelectOverallCategory);
            overallTabButton.onClick.AddListener(SelectOverallCategory);
        }

        if (runnerTabButton != null)
        {
            runnerTabButton.onClick.RemoveListener(SelectRunnerCategory);
            runnerTabButton.onClick.AddListener(SelectRunnerCategory);
        }

        if (saboteurTabButton != null)
        {
            saboteurTabButton.onClick.RemoveListener(SelectSaboteurCategory);
            saboteurTabButton.onClick.AddListener(SelectSaboteurCategory);
        }

        if (refreshButton != null)
        {
            refreshButton.onClick.RemoveListener(RefreshCurrentLeaderboard);
            refreshButton.onClick.AddListener(RefreshCurrentLeaderboard);
        }

        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(CloseLeaderboard);
            closeButton.onClick.AddListener(CloseLeaderboard);
        }
    }

    public void OpenLeaderboard(Action onClosed = null)
    {
        onClosedCallback = onClosed;
        OpenLeaderboard(defaultCategory, onClosed);
    }

    public void OpenLeaderboard(LeaderboardCategory category, Action onClosed = null)
    {
        onClosedCallback = onClosed;

        if (leaderboardMainPanel != null)
        {
            leaderboardMainPanel.SetActive(true);
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        SelectCategory(category, forceRefresh: false);
    }

    public void CloseLeaderboard()
    {
        if (leaderboardMainPanel != null)
        {
            leaderboardMainPanel.SetActive(false);
        }

        var callback = onClosedCallback;
        onClosedCallback = null;
        callback?.Invoke();
    }

    public void SelectOverallCategory() => SelectCategory(LeaderboardCategory.Overall);
    public void SelectRunnerCategory() => SelectCategory(LeaderboardCategory.TopRunner);
    public void SelectSaboteurCategory() => SelectCategory(LeaderboardCategory.TopSaboteur);

    public void SelectCategory(LeaderboardCategory category, bool forceRefresh = false)
    {
        currentCategory = category;

        UpdateTabVisuals();
        StartCoroutine(LoadLeaderboardRoutine(category, forceRefresh));
    }

    public void RefreshCurrentLeaderboard()
    {
        if (isLoading) return;
        SelectCategory(currentCategory, forceRefresh: true);
    }

    private void UpdateTabVisuals()
    {
        if (overallPanel != null) overallPanel.SetActive(currentCategory == LeaderboardCategory.Overall);
        if (runnerPanel != null) runnerPanel.SetActive(currentCategory == LeaderboardCategory.TopRunner);
        if (saboteurPanel != null) saboteurPanel.SetActive(currentCategory == LeaderboardCategory.TopSaboteur);

        if (overallTabButton != null) overallTabButton.interactable = currentCategory != LeaderboardCategory.Overall;
        if (runnerTabButton != null) runnerTabButton.interactable = currentCategory != LeaderboardCategory.TopRunner;
        if (saboteurTabButton != null) saboteurTabButton.interactable = currentCategory != LeaderboardCategory.TopSaboteur;

        if (categoryTitleText != null)
        {
            categoryTitleText.text = LeaderboardConstants.GetCategoryTitle(currentCategory);
        }
    }

    private Transform GetActiveContentContainer()
    {
        Transform rawContainer = entryContentContainer;

        if (currentCategory == LeaderboardCategory.Overall && overallContentContainer != null)
            rawContainer = overallContentContainer;
        else if (currentCategory == LeaderboardCategory.TopRunner && runnerContentContainer != null)
            rawContainer = runnerContentContainer;
        else if (currentCategory == LeaderboardCategory.TopSaboteur && saboteurContentContainer != null)
            rawContainer = saboteurContentContainer;

        return ResolveContentTransform(rawContainer);
    }

    private Transform ResolveContentTransform(Transform container)
    {
        if (container == null) return null;

        ScrollRect scrollRect = container.GetComponent<ScrollRect>();
        if (scrollRect != null && scrollRect.content != null)
        {
            return scrollRect.content;
        }

        Transform viewport = container.Find("Viewport");
        if (viewport != null)
        {
            Transform content = viewport.Find("Content");
            if (content != null) return content;
            return viewport;
        }

        return container;
    }

    private void SetupAllContainers()
    {
        SetupContainerLayout(ResolveContentTransform(entryContentContainer));
        SetupContainerLayout(ResolveContentTransform(overallContentContainer));
        SetupContainerLayout(ResolveContentTransform(runnerContentContainer));
        SetupContainerLayout(ResolveContentTransform(saboteurContentContainer));
    }

    private void SetupContainerLayout(Transform container)
    {
        if (container == null) return;

        RectTransform rt = container as RectTransform;
        if (rt != null)
        {

            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
        }

        VerticalLayoutGroup layout = container.GetComponent<VerticalLayoutGroup>();
        if (layout == null)
        {
            layout = container.gameObject.AddComponent<VerticalLayoutGroup>();
        }

        layout.padding = new RectOffset(8, 8, 8, 8);
        layout.spacing = 8f;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        ContentSizeFitter fitter = container.GetComponent<ContentSizeFitter>();
        if (fitter == null)
        {
            fitter = container.gameObject.AddComponent<ContentSizeFitter>();
        }
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
    }

    private void ClearEntries(Transform container)
    {
        if (container == null) return;

        var children = new List<GameObject>();
        for (int i = 0; i < container.childCount; i++)
        {
            children.Add(container.GetChild(i).gameObject);
        }

        foreach (var child in children)
        {
            if (child != null)
            {
                child.transform.SetParent(null, false);
                child.SetActive(false);
                Destroy(child);
            }
        }
    }

    private IEnumerator LoadLeaderboardRoutine(LeaderboardCategory category, bool forceRefresh)
    {
        if (isLoading) yield break;
        isLoading = true;

        SetState(loading: true, empty: false, error: false);

        Transform container = GetActiveContentContainer();
        SetupContainerLayout(container);
        ClearEntries(container);

        string leaderboardId = LeaderboardConstants.GetLeaderboardId(category);

        if (LeaderboardService.Instance == null)
        {
            SetState(loading: false, empty: false, error: true, "Leaderboard service not initialized.");
            isLoading = false;
            yield break;
        }

        var scoresTask = LeaderboardService.Instance.GetScoresAsync(leaderboardId, maxEntriesToDisplay, 0, forceRefresh);
        var playerTask = LeaderboardService.Instance.GetPlayerScoreAsync(leaderboardId, forceRefresh);

        while (!scoresTask.IsCompleted || !playerTask.IsCompleted)
        {
            yield return null;
        }

        isLoading = false;

        if (scoresTask.IsFaulted)
        {
            string err = scoresTask.Exception != null ? scoresTask.Exception.InnerException?.Message ?? scoresTask.Exception.Message : "Error";
            SetState(loading: false, empty: false, error: true, $"Failed to load leaderboard: {err}");
            yield break;
        }

        List<LeaderboardEntryData> entries = scoresTask.Result;

        if (entries == null || entries.Count == 0)
        {
            SetState(loading: false, empty: true, error: false);
        }
        else
        {
            SetState(loading: false, empty: false, error: false);
            PopulateEntries(container, entries);
        }

        if (!playerTask.IsFaulted && playerTask.Result != null)
        {
            UpdateLocalPlayerDisplay(playerTask.Result);
        }
        else
        {
            HideLocalPlayerDisplay();
        }
    }

    private void PopulateEntries(Transform container, List<LeaderboardEntryData> entries)
    {
        if (container == null || leaderboardEntryPrefab == null || entries == null || entries.Count == 0)
            return;

        string localPlayerName = PlayerNameManager.Instance != null ? PlayerNameManager.Instance.GetLocalPlayerName() : "";

        foreach (var entry in entries)
        {
            GameObject rowObj = Instantiate(leaderboardEntryPrefab, container);

            RectTransform rowRt = rowObj.GetComponent<RectTransform>();
            if (rowRt != null)
            {
                rowRt.localScale = Vector3.one;
                rowRt.localPosition = Vector3.zero;
                rowRt.anchoredPosition = Vector2.zero;
            }

            LayoutElement le = rowObj.GetComponent<LayoutElement>();
            if (le == null)
            {
                le = rowObj.AddComponent<LayoutElement>();
            }
            le.minHeight = 80f;
            le.preferredHeight = 90f;
            le.flexibleHeight = 0f;
            le.flexibleWidth = 1f;

            LeaderboardEntryUI rowUI = rowObj.GetComponent<LeaderboardEntryUI>();
            if (rowUI != null)
            {
                bool isLocal = !string.IsNullOrEmpty(localPlayerName) && string.Equals(entry.PlayerName, localPlayerName, StringComparison.OrdinalIgnoreCase);
                rowUI.Bind(entry, isLocal);
            }
        }

        if (container is RectTransform rt)
        {
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
        }

        ScrollRect scroll = container.GetComponentInParent<ScrollRect>();
        if (scroll != null)
        {
            scroll.verticalNormalizedPosition = 1f;
        }
    }

    private void UpdateLocalPlayerDisplay(LeaderboardEntryData playerData)
    {
        if (localPlayerRow != null) localPlayerRow.SetActive(true);

        if (localRankText != null)
        {
            localRankText.text = $"#{playerData.Rank}";
        }

        if (localPlayerNameText != null)
        {
            localPlayerNameText.text = playerData.PlayerName;
        }

        if (localScoreText != null)
        {
            localScoreText.text = playerData.FormattedScore;
        }
    }

    private void HideLocalPlayerDisplay()
    {
        if (localPlayerRow != null) localPlayerRow.SetActive(false);
    }

    private void SetState(bool loading, bool empty, bool error, string errorMsg = "")
    {
        if (loadingPanel != null) loadingPanel.SetActive(loading);
        if (emptyPanel != null) emptyPanel.SetActive(empty);
        if (errorPanel != null) errorPanel.SetActive(error);

        if (errorText != null && error)
        {
            errorText.text = errorMsg;
        }

        if (emptyText != null && empty)
        {
            emptyText.text = "No matches recorded yet.\nPlay a match to record your score!";
        }
    }

    [ContextMenu("Clear Local Leaderboard")]
    public void ClearLocalLeaderboard()
    {
        if (LeaderboardService.Instance != null)
        {
            LeaderboardService.Instance.ClearLocalLeaderboard();
        }
        else
        {
            PlayerPrefs.DeleteKey("LocalLeaderboardData_v1");
            PlayerPrefs.DeleteKey("LocalLeaderboardData_v2");
            PlayerPrefs.Save();
        }

        RefreshCurrentLeaderboard();

    }
}
