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

    [Header("Saboteur Ability Buttons")]
    [SerializeField] private Button explosionButton;
    [SerializeField] private Button boulderButton;
    [SerializeField] private Button pushBlastButton;
    [SerializeField] private Button triggerBombButton;

    [Header("Ability Cooldown Panels")]
    [Tooltip("Cooldown panel enabled while global cooldown is active and disabled when ready.")]
    [SerializeField] private GameObject explosionCooldownPanel;
    [Tooltip("Cooldown panel enabled while global cooldown is active and disabled when ready.")]
    [SerializeField] private GameObject boulderCooldownPanel;
    [Tooltip("Cooldown panel enabled while global cooldown is active and disabled when ready.")]
    [SerializeField] private GameObject pushBlastCooldownPanel;
    [Tooltip("Cooldown panel enabled while global cooldown is active and disabled when ready.")]
    [SerializeField] private GameObject triggerBombCooldownPanel;

    [Header("Ability Cooldown Countdown Texts")]
    [Tooltip("Text on the cooldown panel showing remaining cooldown countdown in numbers.")]
    [SerializeField] private TMP_Text explosionCooldownText;
    [Tooltip("Text on the cooldown panel showing remaining cooldown countdown in numbers.")]
    [SerializeField] private TMP_Text boulderCooldownText;
    [Tooltip("Text on the cooldown panel showing remaining cooldown countdown in numbers.")]
    [SerializeField] private TMP_Text pushBlastCooldownText;
    [Tooltip("Text on the cooldown panel showing remaining cooldown countdown in numbers.")]
    [SerializeField] private TMP_Text triggerBombCooldownText;

    [Header("Timer UI")]
    [Tooltip("TMP_Text component to display the match timer on the Saboteur HUD.")]
    [SerializeField] private TMP_Text timerText;

    [Tooltip("Optional direct reference to GameTimer (auto-finds if unassigned).")]
    [SerializeField] private GameTimer gameTimer;

    [Tooltip("Default text color when timer > 30 seconds.")]
    [SerializeField] private Color normalTimerColor = Color.white;

    [Tooltip("Warning text color when timer <= 30 seconds.")]
    [SerializeField] private Color warningTimerColor = Color.red;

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
        UpdateCameraSelectorDisplay();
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

        if (gameTimer == null)
        {
            gameTimer = FindFirstObjectByType<GameTimer>();
        }
    }

    private void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.IsGameOver())
        {
            gameObject.SetActive(false);
            return;
        }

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
        UpdateTimer();
    }

    private void BindButtonListeners()
    {
        if (findRunnerButton != null)
        {
            findRunnerButton.onClick.RemoveAllListeners();
            findRunnerButton.onClick.AddListener(OnFindRunnerClicked);
        }

        if (previousCameraButton != null)
        {
            previousCameraButton.onClick.RemoveAllListeners();
            previousCameraButton.onClick.AddListener(OnPreviousCameraClicked);
        }

        if (nextCameraButton != null)
        {
            nextCameraButton.onClick.RemoveAllListeners();
            nextCameraButton.onClick.AddListener(OnNextCameraClicked);
        }

        if (cameraButtons != null)
        {
            for (int i = 0; i < cameraButtons.Length; i++)
            {
                if (cameraButtons[i] != null)
                {
                    int index = i;
                    cameraButtons[i].onClick.RemoveAllListeners();
                    cameraButtons[i].onClick.AddListener(() => OnCameraSelectClicked(index));
                }
            }
        }

        if (explosionButton != null)
        {
            explosionButton.onClick.RemoveAllListeners();
            explosionButton.onClick.AddListener(OnExplosionClicked);
        }

        if (boulderButton != null)
        {
            boulderButton.onClick.RemoveAllListeners();
            boulderButton.onClick.AddListener(OnBoulderClicked);
        }

        if (pushBlastButton != null)
        {
            pushBlastButton.onClick.RemoveAllListeners();
            pushBlastButton.onClick.AddListener(OnPushBlastClicked);
        }

        if (triggerBombButton != null)
        {
            triggerBombButton.onClick.RemoveAllListeners();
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

    private float nextSaboteurSearchTime = 0f;

    private int prevEnergyInt = -1;
    private float prevMaxEnergy = -1f;

    private int prevFindCdInt = -999;
    private bool prevFindOnCooldown = false;
    private int prevRecBlinkState = -1;

    private int prevCamIndex = -1;
    private int prevTotalCams = -1;

    private bool prevCooldownActive = false;
    private int prevCooldownCount = -999;
    private bool prevBombUsed = false;

    private bool prevCanExplosion = false;
    private bool prevCanBoulder = false;
    private bool prevCanPush = false;
    private bool prevCanBomb = false;

    private void FindLocalSaboteur()
    {
        if (Time.time < nextSaboteurSearchTime)
            return;

        nextSaboteurSearchTime = Time.time + 0.5f;

        if (Unity.Netcode.NetworkManager.Singleton != null &&
            Unity.Netcode.NetworkManager.Singleton.LocalClient != null &&
            Unity.Netcode.NetworkManager.Singleton.LocalClient.PlayerObject != null)
        {
            NetworkPlayerRole role = Unity.Netcode.NetworkManager.Singleton.LocalClient.PlayerObject.GetComponent<NetworkPlayerRole>();
            if (role != null && role.IsSaboteur())
            {
                localEnergy = role.GetComponent<SaboteurEnergy>();
                localController = role.GetComponent<SaboteurController>();

                if (localEnergy != null && energyBar != null)
                {
                    energyBar.maxValue = localEnergy.GetMaxEnergy();
                    prevMaxEnergy = energyBar.maxValue;
                }
                return;
            }
        }

        NetworkPlayerRole[] players = FindObjectsByType<NetworkPlayerRole>(FindObjectsSortMode.None);
        foreach (NetworkPlayerRole player in players)
        {
            if (player == null || !player.IsOwner || !player.IsSaboteur())
            {
                continue;
            }

            localEnergy = player.GetComponent<SaboteurEnergy>();
            localController = player.GetComponent<SaboteurController>();

            if (localEnergy != null && energyBar != null)
            {
                energyBar.maxValue = localEnergy.GetMaxEnergy();
                prevMaxEnergy = energyBar.maxValue;
            }
            return;
        }

        if (localEnergy == null)
        {
            SaboteurEnergy[] energies = FindObjectsByType<SaboteurEnergy>(FindObjectsSortMode.None);
            foreach (SaboteurEnergy energy in energies)
            {
                if (energy != null && (!energy.IsSpawned || energy.IsOwner))
                {
                    localEnergy = energy;
                    localController = energy.GetComponent<SaboteurController>();
                    if (energyBar != null)
                    {
                        energyBar.maxValue = localEnergy.GetMaxEnergy();
                        prevMaxEnergy = energyBar.maxValue;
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
        int currentInt = Mathf.FloorToInt(current);

        if (energyBar != null)
        {
            if (Mathf.Abs(prevMaxEnergy - max) > 0.01f)
            {
                prevMaxEnergy = max;
                energyBar.maxValue = max;
            }
            energyBar.value = current;
        }

        if (energyText != null && currentInt != prevEnergyInt)
        {
            prevEnergyInt = currentInt;
            energyText.text = currentInt.ToString();
        }
    }

    private void UpdateTacticalHUD()
    {

        if (cameraSwitcher != null)
        {
            float cd = cameraSwitcher.FindCooldownRemaining;
            bool onCooldown = cd > 0.05f;
            int cdTenths = Mathf.CeilToInt(cd * 10f);

            if (onCooldown != prevFindOnCooldown || (onCooldown && cdTenths != prevFindCdInt))
            {
                prevFindOnCooldown = onCooldown;
                prevFindCdInt = cdTenths;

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
        }

        int blinkState = (Time.time % 1.2f) < 0.8f ? 1 : 0;
        if (blinkState != prevRecBlinkState)
        {
            prevRecBlinkState = blinkState;
            float blinkAlpha = blinkState == 1 ? 1f : 0.15f;

            if (recIndicatorText != null)
            {
                recIndicatorText.color = new Color(1f, 0.2f, 0.2f, blinkAlpha);
            }

            if (recIndicator != null && recIndicatorText == null)
            {
                recIndicator.SetActive(blinkState == 1);
            }
        }
    }

    private void UpdateCameraSelectorDisplay()
    {
        if (cameraSwitcher == null) return;

        int currentCam = cameraSwitcher.CurrentCameraIndex + 1;
        int totalCams = cameraSwitcher.TotalCameras;

        if (currentCam != prevCamIndex || totalCams != prevTotalCams)
        {
            prevCamIndex = currentCam;
            prevTotalCams = totalCams;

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
                        cameraButtons[i].interactable = (i != cameraSwitcher.CurrentCameraIndex);
                    }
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
        bool cooldownActive = remainingCooldown > 0.05f;
        bool globalReady = abilityMgr != null && abilityMgr.CanUseAbility() && !cooldownActive;
        float currentEnergy = localEnergy != null ? localEnergy.GetCurrentEnergy() : 100f;

        int cooldownCount = Mathf.CeilToInt(remainingCooldown);
        bool bombUsed = localController.TriggerBombAbility != null && localController.TriggerBombAbility.HasUsedThisRound;

        if (cooldownActive != prevCooldownActive || cooldownCount != prevCooldownCount || bombUsed != prevBombUsed)
        {
            prevCooldownActive = cooldownActive;
            prevCooldownCount = cooldownCount;
            prevBombUsed = bombUsed;

            string countdownStr = cooldownActive ? cooldownCount.ToString() : "";

            if (explosionCooldownPanel != null)
            {
                explosionCooldownPanel.SetActive(cooldownActive);
            }
            if (explosionCooldownText != null)
            {
                explosionCooldownText.text = countdownStr;
            }

            if (boulderCooldownPanel != null)
            {
                boulderCooldownPanel.SetActive(cooldownActive);
            }
            if (boulderCooldownText != null)
            {
                boulderCooldownText.text = countdownStr;
            }

            if (pushBlastCooldownPanel != null)
            {
                pushBlastCooldownPanel.SetActive(false);
            }
            if (pushBlastCooldownText != null)
            {
                pushBlastCooldownText.text = "";
            }

            if (triggerBombCooldownPanel != null)
            {
                triggerBombCooldownPanel.SetActive(cooldownActive || bombUsed);
            }
            if (triggerBombCooldownText != null)
            {
                if (bombUsed)
                {
                    triggerBombCooldownText.text = "USED";
                }
                else
                {
                    triggerBombCooldownText.text = countdownStr;
                }
            }
        }

        float explosionCost = localController.ExplosionAbility != null ? localController.ExplosionAbility.EnergyCost : 25f;
        float boulderCost = localController.BoulderAbility != null ? localController.BoulderAbility.EnergyCost : 30f;
        float pushCost = localController.PushBlastAbility != null ? localController.PushBlastAbility.EnergyCost : 20f;
        float bombCost = localController.TriggerBombAbility != null ? localController.TriggerBombAbility.EnergyCost : 20f;

        bool canExplosion = globalReady && currentEnergy >= explosionCost;
        if (canExplosion != prevCanExplosion)
        {
            prevCanExplosion = canExplosion;
            if (explosionButton != null) explosionButton.interactable = canExplosion;
        }

        bool canBoulder = globalReady && currentEnergy >= boulderCost;
        if (canBoulder != prevCanBoulder)
        {
            prevCanBoulder = canBoulder;
            if (boulderButton != null) boulderButton.interactable = canBoulder;
        }

        bool pushEnabled = localController.PushBlastAbility != null && localController.PushBlastAbility.IsAbilityEnabled;
        bool canPush = pushEnabled && globalReady && currentEnergy >= pushCost;
        if (canPush != prevCanPush)
        {
            prevCanPush = canPush;
            if (pushBlastButton != null) pushBlastButton.interactable = canPush;
        }

        bool canBomb = globalReady && currentEnergy >= bombCost && !bombUsed;
        if (canBomb != prevCanBomb)
        {
            prevCanBomb = canBomb;
            if (triggerBombButton != null) triggerBombButton.interactable = canBomb;
        }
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

    }

    public void OnTriggerBombClicked()
    {
        if (localController != null)
        {
            localController.OnTriggerBombAbility();
        }
    }

    private int prevTimerSeconds = -999;
    private bool prevTimerWarning = false;

    private void UpdateTimer()
    {
        if (timerText == null)
            return;

        if (gameTimer == null)
        {
            gameTimer = FindFirstObjectByType<GameTimer>();
            if (gameTimer == null)
                return;
        }

        float time = Mathf.Max(gameTimer.GetRemainingTime(), 0f);
        int totalSeconds = Mathf.FloorToInt(time);
        bool isWarning = totalSeconds <= 30;

        if (totalSeconds != prevTimerSeconds)
        {
            prevTimerSeconds = totalSeconds;
            int minutes = totalSeconds / 60;
            int seconds = totalSeconds % 60;
            timerText.text = $"{minutes:00}:{seconds:00}";
        }

        if (isWarning != prevTimerWarning)
        {
            prevTimerWarning = isWarning;
            timerText.color = isWarning ? warningTimerColor : normalTimerColor;
        }
    }
}
