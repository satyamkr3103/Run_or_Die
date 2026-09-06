using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;

public class SaboteurHUD : MonoBehaviour
{
    [Header("Energy UI")]
    [SerializeField] private Slider energyBar;
    [SerializeField] private TMP_Text energyText;

    [Header("REC Indicator UI")]
    [SerializeField] private GameObject recIndicator;
    [SerializeField] private TMP_Text recIndicatorText;

    [Header("Find Runner UI")]
    [SerializeField] private TMP_Text findRunnerPrompt;
    [SerializeField] private TMP_Text findRunnerCooldownText;
    [SerializeField] private GameObject searchingStatusBanner;
    [SerializeField] private TMP_Text searchingStatusText;
    [SerializeField] private CanvasGroup transitionFlickerGroup;
    [SerializeField] private Button findRunnerButton;

    [Header("Camera Selector UI")]
    [SerializeField] private GameObject cameraSelectorRoot;
    [SerializeField] private TMP_Text currentCameraText;
    [SerializeField] private Button previousCameraButton;
    [SerializeField] private Button nextCameraButton;
    [SerializeField] private Button[] cameraButtons;

    [Header("Saboteur Ability Bar UI")]
    [SerializeField] private GameObject abilityBarRoot;

    [Header("Explosion Ability UI")]
    [SerializeField] private Button explosionButton;
    [SerializeField] private Image explosionCooldownOverlay;
    [SerializeField] private TMP_Text explosionCooldownText;
    [SerializeField] private TMP_Text explosionCostText;

    [Header("Boulder Ability UI")]
    [SerializeField] private Button boulderButton;
    [SerializeField] private Image boulderCooldownOverlay;
    [SerializeField] private TMP_Text boulderCooldownText;
    [SerializeField] private TMP_Text boulderCostText;

    [Header("Push Blast Ability UI")]
    [SerializeField] private Button pushBlastButton;
    [SerializeField] private Image pushBlastCooldownOverlay;
    [SerializeField] private TMP_Text pushBlastCooldownText;
    [SerializeField] private TMP_Text pushBlastCostText;

    [Header("Trigger Bomb Ability UI")]
    [SerializeField] private Button triggerBombButton;
    [SerializeField] private Image triggerBombCooldownOverlay;
    [SerializeField] private TMP_Text triggerBombCooldownText;
    [SerializeField] private TMP_Text triggerBombCostText;

    [Header("Global Ability Cooldown UI")]
    [SerializeField] private Slider globalCooldownBar;
    [SerializeField] private TMP_Text globalCooldownText;

    private SaboteurEnergy localEnergy;
    private SaboteurController localController;
    private SaboteurCameraSwitcher cameraSwitcher;
    private Coroutine searchStatusCoroutine;
    private Coroutine flickerCoroutine;

    private void Awake()
    {
        FindCameraSwitcher();
        BindButtonListeners();
    }

    private void OnEnable()
    {
        FindCameraSwitcher();
        FindLocalSaboteur();
        SubscribeCameraEvents();
        UpdateUI();
    }

    private void OnDisable()
    {
        UnsubscribeCameraEvents();
    }

    private void Start()
    {
        FindCameraSwitcher();
        FindLocalSaboteur();
        SubscribeCameraEvents();
        UpdateUI();
        UpdateCameraSelectorDisplay();
    }

    private void Update()
    {
        if (localEnergy == null || localController == null)
        {
            FindLocalSaboteur();
        }

        if (cameraSwitcher == null)
        {
            FindCameraSwitcher();
            SubscribeCameraEvents();
        }

        UpdateUI();
        UpdateTacticalHUD();
        UpdateAbilityBarHUD();
    }

    private void BindButtonListeners()
    {
        if (findRunnerButton != null)
        {
            findRunnerButton.onClick.RemoveListener(OnFindRunnerClicked);
            findRunnerButton.onClick.AddListener(OnFindRunnerClicked);
        }

        if (previousCameraButton != null)
        {
            previousCameraButton.onClick.RemoveListener(OnPreviousCameraClicked);
            previousCameraButton.onClick.AddListener(OnPreviousCameraClicked);
        }

        if (nextCameraButton != null)
        {
            nextCameraButton.onClick.RemoveListener(OnNextCameraClicked);
            nextCameraButton.onClick.AddListener(OnNextCameraClicked);
        }

        if (cameraButtons != null)
        {
            for (int i = 0; i < cameraButtons.Length; i++)
            {
                if (cameraButtons[i] != null)
                {
                    int index = i;
                    cameraButtons[i].onClick.RemoveListener(() => OnCameraSelectClicked(index));
                    cameraButtons[i].onClick.AddListener(() => OnCameraSelectClicked(index));
                }
            }
        }

        if (explosionButton != null)
        {
            explosionButton.onClick.RemoveListener(OnExplosionClicked);
            explosionButton.onClick.AddListener(OnExplosionClicked);
        }

        if (boulderButton != null)
        {
            boulderButton.onClick.RemoveListener(OnBoulderClicked);
            boulderButton.onClick.AddListener(OnBoulderClicked);
        }

        if (pushBlastButton != null)
        {
            pushBlastButton.onClick.RemoveListener(OnPushBlastClicked);
            pushBlastButton.onClick.AddListener(OnPushBlastClicked);
        }

        if (triggerBombButton != null)
        {
            triggerBombButton.onClick.RemoveListener(OnTriggerBombClicked);
            triggerBombButton.onClick.AddListener(OnTriggerBombClicked);
        }
    }

    private void FindCameraSwitcher()
    {
        if (cameraSwitcher != null) return;
        cameraSwitcher = FindFirstObjectByType<SaboteurCameraSwitcher>(FindObjectsInactive.Include);
    }

    private void SubscribeCameraEvents()
    {
        if (cameraSwitcher == null) return;
        cameraSwitcher.OnCameraChanged -= HandleCameraChanged;
        cameraSwitcher.OnCameraChanged += HandleCameraChanged;
        cameraSwitcher.OnStateChanged -= HandleStateChanged;
        cameraSwitcher.OnStateChanged += HandleStateChanged;
        cameraSwitcher.OnSearchingStatusChanged -= HandleSearchingStatusChanged;
        cameraSwitcher.OnSearchingStatusChanged += HandleSearchingStatusChanged;
    }

    private void UnsubscribeCameraEvents()
    {
        if (cameraSwitcher == null) return;
        cameraSwitcher.OnCameraChanged -= HandleCameraChanged;
        cameraSwitcher.OnStateChanged -= HandleStateChanged;
        cameraSwitcher.OnSearchingStatusChanged -= HandleSearchingStatusChanged;
    }

    private void HandleCameraChanged(int newIndex)
    {
        TriggerTransitionFlicker();
        UpdateCameraSelectorDisplay();
    }

    private void HandleStateChanged(CameraSwitcherState state)
    {
        if (state == CameraSwitcherState.Transitioning)
        {
            TriggerTransitionFlicker();
        }
    }

    private void HandleSearchingStatusChanged(bool isSearching)
    {
        if (isSearching)
        {
            if (searchStatusCoroutine != null) StopCoroutine(searchStatusCoroutine);
            searchStatusCoroutine = StartCoroutine(ShowSearchingBannerRoutine());
        }
        else
        {
            if (searchStatusCoroutine != null)
            {
                StopCoroutine(searchStatusCoroutine);
                searchStatusCoroutine = null;
            }

            if (searchingStatusBanner != null)
            {
                searchingStatusBanner.SetActive(false);
            }
            if (searchingStatusText != null)
            {
                searchingStatusText.gameObject.SetActive(false);
            }
        }
    }

    private IEnumerator ShowSearchingBannerRoutine()
    {
        if (searchingStatusBanner != null)
        {
            searchingStatusBanner.SetActive(true);
        }

        if (searchingStatusText != null)
        {
            searchingStatusText.gameObject.SetActive(true);
            searchingStatusText.text = "[ SEARCHING FOR TARGET... ]";
            searchingStatusText.color = new Color(1f, 0.75f, 0.2f, 1f);

            float duration = 2.0f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float alpha = 0.6f + Mathf.Sin(elapsed * 12f) * 0.4f;
                searchingStatusText.color = new Color(1f, 0.75f, 0.2f, alpha);
                yield return null;
            }

            searchingStatusText.gameObject.SetActive(false);
        }

        if (searchingStatusBanner != null)
        {
            searchingStatusBanner.SetActive(false);
        }

        searchStatusCoroutine = null;
    }

    private void TriggerTransitionFlicker()
    {
        if (transitionFlickerGroup == null) return;

        if (flickerCoroutine != null) StopCoroutine(flickerCoroutine);
        flickerCoroutine = StartCoroutine(FlickerRoutine());
    }

    private IEnumerator FlickerRoutine()
    {
        transitionFlickerGroup.alpha = 0.25f;
        yield return new WaitForSecondsRealtime(0.05f);
        transitionFlickerGroup.alpha = 0.10f;
        yield return new WaitForSecondsRealtime(0.05f);
        transitionFlickerGroup.alpha = 0f;
        flickerCoroutine = null;
    }

    private void FindLocalSaboteur()
    {
        NetworkPlayerRole[] players = FindObjectsByType<NetworkPlayerRole>(FindObjectsSortMode.None);
        foreach (NetworkPlayerRole player in players)
        {
            if (!player.IsOwner || !player.IsSaboteur())
            {
                continue;
            }

            localEnergy = player.GetComponent<SaboteurEnergy>();
            localController = player.GetComponent<SaboteurController>();

            if (localEnergy != null && energyBar != null)
            {
                energyBar.maxValue = localEnergy.GetMaxEnergy();
            }
            return;
        }

        if (localEnergy == null)
        {
            SaboteurEnergy[] energies = FindObjectsByType<SaboteurEnergy>(FindObjectsSortMode.None);
            foreach (SaboteurEnergy energy in energies)
            {
                if (!energy.IsSpawned || energy.IsOwner)
                {
                    localEnergy = energy;
                    localController = energy.GetComponent<SaboteurController>();
                    if (energyBar != null)
                    {
                        energyBar.maxValue = localEnergy.GetMaxEnergy();
                    }
                    return;
                }
            }
        }
    }

    private void UpdateUI()
    {
        if (localEnergy == null)
            return;

        float current = localEnergy.GetCurrentEnergy();
        float max = localEnergy.GetMaxEnergy();

        if (energyBar != null)
        {
            if (energyBar.maxValue != max)
            {
                energyBar.maxValue = max;
            }
            energyBar.value = current;
        }

        if (energyText != null)
        {
            energyText.text = $"{Mathf.FloorToInt(current)} / {Mathf.FloorToInt(max)}";
        }
    }

    private void UpdateTacticalHUD()
    {
        // Update Find Runner Prompt & Cooldown
        if (cameraSwitcher != null)
        {
            float cd = cameraSwitcher.FindCooldownRemaining;
            bool onCooldown = cd > 0.05f;

            if (findRunnerPrompt != null)
            {
                if (onCooldown)
                {
                    findRunnerPrompt.text = $"[F] FIND RUNNER ({cd:F1}s)";
                    findRunnerPrompt.color = new Color(0.6f, 0.6f, 0.6f, 0.7f);
                }
                else
                {
                    findRunnerPrompt.text = "[F] FIND RUNNER";
                    findRunnerPrompt.color = new Color(0.2f, 1f, 0.6f, 1f);
                }
            }

            if (findRunnerCooldownText != null)
            {
                findRunnerCooldownText.text = onCooldown ? $"{cd:F1}s" : "";
            }

            if (findRunnerButton != null)
            {
                findRunnerButton.interactable = !onCooldown;
            }
        }

        // Blinking REC Indicator
        float blinkAlpha = (Time.time % 1.2f) < 0.8f ? 1f : 0.15f;

        if (recIndicatorText != null)
        {
            recIndicatorText.color = new Color(1f, 0.2f, 0.2f, blinkAlpha);
        }

        if (recIndicator != null && recIndicatorText == null)
        {
            recIndicator.SetActive((Time.time % 1.2f) < 0.8f);
        }
    }

    private void UpdateCameraSelectorDisplay()
    {
        if (cameraSwitcher == null) return;

        int currentCam = cameraSwitcher.CurrentCameraIndex + 1;
        int totalCams = cameraSwitcher.TotalCameras;

        if (currentCameraText != null)
        {
            currentCameraText.text = totalCams > 0 ? $"CAM {currentCam:D2} / {totalCams:D2}" : $"CAM {currentCam:D2}";
        }

        if (cameraButtons != null)
        {
            for (int i = 0; i < cameraButtons.Length; i++)
            {
                if (cameraButtons[i] != null)
                {
                    // Highlight active camera button if desired
                    cameraButtons[i].interactable = (i != cameraSwitcher.CurrentCameraIndex);
                }
            }
        }
    }

    private void UpdateAbilityBarHUD()
    {
        if (localController == null)
            return;

        SaboteurAbilityManager abilityMgr = localController.AbilityManager;
        float remainingCooldown = abilityMgr != null ? abilityMgr.GetCooldownRemaining() : 0f;
        bool globalReady = abilityMgr != null && abilityMgr.CanUseAbility();
        float currentEnergy = localEnergy != null ? localEnergy.GetCurrentEnergy() : 100f;

        // Global Cooldown
        if (globalCooldownBar != null)
        {
            globalCooldownBar.value = remainingCooldown;
        }

        if (globalCooldownText != null)
        {
            globalCooldownText.text = remainingCooldown > 0.05f ? $"{remainingCooldown:F1}s" : "READY";
        }

        // 1. Explosion Ability
        float explosionCost = 25f;
        bool canExplosion = globalReady && currentEnergy >= explosionCost;
        if (explosionButton != null) explosionButton.interactable = canExplosion;
        if (explosionCostText != null) explosionCostText.text = $"{explosionCost:F0}";
        if (explosionCooldownOverlay != null) explosionCooldownOverlay.fillAmount = globalReady ? 0f : (remainingCooldown / 1f);
        if (explosionCooldownText != null) explosionCooldownText.text = remainingCooldown > 0.05f ? $"{remainingCooldown:F1}s" : "";

        // 2. Boulder Ability
        float boulderCost = 30f;
        bool canBoulder = globalReady && currentEnergy >= boulderCost;
        if (boulderButton != null) boulderButton.interactable = canBoulder;
        if (boulderCostText != null) boulderCostText.text = $"{boulderCost:F0}";
        if (boulderCooldownOverlay != null) boulderCooldownOverlay.fillAmount = globalReady ? 0f : (remainingCooldown / 1f);
        if (boulderCooldownText != null) boulderCooldownText.text = remainingCooldown > 0.05f ? $"{remainingCooldown:F1}s" : "";

        // 3. Push Blast Ability
        float pushCost = 20f;
        bool canPush = globalReady && currentEnergy >= pushCost;
        if (pushBlastButton != null) pushBlastButton.interactable = canPush;
        if (pushBlastCostText != null) pushBlastCostText.text = $"{pushCost:F0}";
        if (pushBlastCooldownOverlay != null) pushBlastCooldownOverlay.fillAmount = globalReady ? 0f : (remainingCooldown / 1f);
        if (pushBlastCooldownText != null) pushBlastCooldownText.text = remainingCooldown > 0.05f ? $"{remainingCooldown:F1}s" : "";

        // 4. Trigger Bomb Ability
        float bombCost = 35f;
        bool canBomb = globalReady && currentEnergy >= bombCost;
        if (triggerBombButton != null) triggerBombButton.interactable = canBomb;
        if (triggerBombCostText != null) triggerBombCostText.text = $"{bombCost:F0}";
        if (triggerBombCooldownOverlay != null) triggerBombCooldownOverlay.fillAmount = globalReady ? 0f : (remainingCooldown / 1f);
        if (triggerBombCooldownText != null) triggerBombCooldownText.text = remainingCooldown > 0.05f ? $"{remainingCooldown:F1}s" : "";
    }

    public void OnFindRunnerClicked()
    {
        if (cameraSwitcher != null)
        {
            cameraSwitcher.FindRunner();
        }
    }

    public void OnPreviousCameraClicked()
    {
        if (cameraSwitcher != null)
        {
            cameraSwitcher.SwitchCamera(-1);
        }
    }

    public void OnNextCameraClicked()
    {
        if (cameraSwitcher != null)
        {
            cameraSwitcher.SwitchCamera(1);
        }
    }

    public void OnCameraSelectClicked(int cameraIndex)
    {
        if (cameraSwitcher != null)
        {
            cameraSwitcher.SwitchToCamera(cameraIndex);
        }
    }

    public void OnExplosionClicked()
    {
        if (localController != null)
        {
            localController.TriggerExplosion();
        }
    }

    public void OnBoulderClicked()
    {
        if (localController != null)
        {
            localController.TriggerBoulder();
        }
    }

    public void OnPushBlastClicked()
    {
        if (localController != null)
        {
            localController.TriggerPushBlast();
        }
    }

    public void OnTriggerBombClicked()
    {
        if (localController != null)
        {
            localController.OnTriggerBombAbility();
        }
    }
}
