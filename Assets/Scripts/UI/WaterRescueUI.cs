using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

[DisallowMultipleComponent]
[AddComponentMenu("UI/Water Rescue UI")]
public class WaterRescueUI : MonoBehaviour
{
    [Header("Root UI Container")]
    [SerializeField] private GameObject uiRoot;
    [SerializeField] private CanvasGroup canvasGroup;

    [Header("Red Vignette Settings")]
    [SerializeField] private Image vignetteImage;
    [SerializeField] private Material vignetteMaterial;
    [SerializeField] private Color vignetteColor = new Color(0.8f, 0.05f, 0.05f, 0.95f);
    [Range(0f, 1f)]
    [SerializeField] private float drowningTargetCoverage = 0.75f;
    [Range(0f, 1f)]
    [SerializeField] private float failureTargetCoverage = 1.0f;

    [Header("Text Instructions")]
    [SerializeField] private TMP_Text instructionText;
    [SerializeField] private TMP_Text pressCountText;
    [SerializeField] private Slider contestProgressBar;

    [Header("Laboon Icons")]
    [Tooltip("Images representing Laboon rescue tokens. Will be toggled active/inactive based on remaining uses.")]
    [SerializeField] private GameObject[] laboonIconObjects;
    [Tooltip("Optional text fallback displaying whale icons like 🐋 🐋 🐋")]
    [SerializeField] private TMP_Text laboonIconsText;

    [Header("UI Intro Animation")]
    [Tooltip("Animator for the water rescue UI (e.g. TextUI Animator). Plays automatically when entering water rescue.")]
    [SerializeField] private Animator uiAnimator;
    [Tooltip("Name of the intro animation state in the Animator Controller.")]
    [SerializeField] private string introAnimationStateName = "UIAnimator";

    private Material runtimeVignetteMat;
    private static readonly int CoverageProperty = Shader.PropertyToID("_Coverage");
    private static readonly int VignetteColorProperty = Shader.PropertyToID("_VignetteColor");
    private Coroutine vignetteCoverageCoroutine;
    private Coroutine textPulseCoroutine;
    private float currentCoverage = 0f;
    private int localPressCount = 0;

    private void Awake()
    {
        if (uiRoot == null)
        {
            uiRoot = gameObject;
        }

        SetupVignetteMaterial();
    }

    private void Start()
    {
        SetVignetteCoverage(0f);
        SetUIVisible(false);

        if (WaterRescueManager.Instance != null)
        {
            WaterRescueManager.Instance.OnRescueStateChanged += HandleRescueStateChanged;
            WaterRescueManager.Instance.OnLaboonRescuesChanged += HandleLaboonRescuesChanged;
            WaterRescueManager.Instance.OnRescueEnded += HandleRescueEnded;
            WaterRescueManager.Instance.OnContestResult += HandleContestResult;

            UpdateLaboonIcons(WaterRescueManager.Instance.RemainingLaboonRescues);
        }
    }

    private void OnDestroy()
    {
        if (WaterRescueManager.Instance != null)
        {
            WaterRescueManager.Instance.OnRescueStateChanged -= HandleRescueStateChanged;
            WaterRescueManager.Instance.OnLaboonRescuesChanged -= HandleLaboonRescuesChanged;
            WaterRescueManager.Instance.OnRescueEnded -= HandleRescueEnded;
            WaterRescueManager.Instance.OnContestResult -= HandleContestResult;
        }

        if (runtimeVignetteMat != null)
        {
            Destroy(runtimeVignetteMat);
        }
    }

    private void SetupVignetteMaterial()
    {
        if (vignetteImage == null)
            return;

        Shader shader = Shader.Find("UI/DrowningVignette");
        if (shader != null)
        {
            runtimeVignetteMat = new Material(shader);
            runtimeVignetteMat.SetColor(VignetteColorProperty, vignetteColor);
            vignetteImage.material = runtimeVignetteMat;
        }
        else if (vignetteMaterial != null)
        {
            runtimeVignetteMat = new Material(vignetteMaterial);
            vignetteImage.material = runtimeVignetteMat;
        }
    }

    private void HandleRescueStateChanged(WaterRescueState state)
    {
        switch (state)
        {
            case WaterRescueState.None:
                SetUIVisible(false);
                SetVignetteCoverage(0f);
                StopTextPulse();
                break;

            case WaterRescueState.Falling:
                SetUIVisible(true);
                PlayIntroAnimation();
                localPressCount = 0;
                UpdatePressCountDisplay(0);
                SetInstruction("FALLING INTO OCEAN...");
                SetVignetteCoverage(0f);
                AnimateVignetteCoverage(0.25f, 1.2f);
                break;

            case WaterRescueState.Drowning:
                SetUIVisible(true);
                SetInstruction("VISION FADING...");
                SetInstruction("PREPARE TO CALL LABOON!");
                AnimateVignetteCoverage(drowningTargetCoverage, 1.2f);
                break;

            case WaterRescueState.Contest:
                SetUIVisible(true);
                bool isSab = IsLocalPlayerSaboteur();
                if (isSab)
                {
                    SetInstruction("PRESS [X] RAPIDLY TO DROWN THE RUNNER!");
                }
                else
                {
                    SetInstruction("PRESS [X] RAPIDLY TO RESCUE!");
                }
                StartTextPulse();
                float contestDuration = WaterRescueManager.Instance != null ? WaterRescueManager.Instance.ContestDuration : 5.0f;
                StartCoroutine(RunContestProgressBar(contestDuration));
                currentCoverage = 0.50f;
                SetVignetteCoverage(0.50f);
                break;

            case WaterRescueState.RunnerWinning:
                StopTextPulse();
                AnimateVignetteCoverage(0.0f, 1.2f);
                break;

            case WaterRescueState.SaboteurWinning:
                StopTextPulse();
                AnimateVignetteCoverage(failureTargetCoverage, 0.8f);
                break;

            case WaterRescueState.LaboonRescue:
                SetInstruction("LABOON IS DIVING WITH YOU...");
                AnimateVignetteCoverage(0.0f, 1.2f);
                break;

            case WaterRescueState.ReturningToGame:
                SetInstruction("RETURNING TO ISLAND...");
                AnimateVignetteCoverage(0.0f, 0.6f);
                break;

            case WaterRescueState.Complete:
                SetInstruction("");
                SetVignetteCoverage(0f);
                SetUIVisible(false);
                break;
        }
    }

    private void HandleLaboonRescuesChanged(int remaining)
    {
        UpdateLaboonIcons(remaining);
    }

    private void HandleRescueEnded()
    {
        SetUIVisible(false);
        SetVignetteCoverage(0f);
        StopTextPulse();
    }

    private void HandleContestResult(int runnerCount, int saboteurCount, bool runnerWon)
    {
        bool isSaboteur = IsLocalPlayerSaboteur();
        if (runnerWon)
        {
            string msg = isSaboteur
                ? $"RUNNER ESCAPED DROWNING!\nRunner: {runnerCount} | Saboteur: {saboteurCount}"
                : $"LABOON RESCUE SUCCEEDED! 🐋\nRunner: {runnerCount} | Saboteur: {saboteurCount}";
            SetInstruction(msg);
            AnimateVignetteCoverage(0.0f, 1.2f);
        }
        else
        {
            string msg = isSaboteur
                ? $"DROWNING SUCCESSFUL! 💀\nSaboteur: {saboteurCount} | Runner: {runnerCount}"
                : $"RESCUE COUNTERED! 💀\nSaboteur: {saboteurCount} | Runner: {runnerCount}";
            SetInstruction(msg);
            AnimateVignetteCoverage(1.0f, 0.8f);
        }
    }

    private void Update()
    {
        if (WaterRescueManager.Instance != null && WaterRescueManager.Instance.CurrentState == WaterRescueState.Contest)
        {
            float target = WaterRescueManager.Instance.DrowningVignetteProgress;
            currentCoverage = Mathf.Lerp(currentCoverage, target, Time.deltaTime * 10f);
            SetVignetteCoverage(currentCoverage);
        }
    }

    public void OnLocalPlayerPressedX()
    {
        localPressCount++;
        UpdatePressCountDisplay(localPressCount);

        bool isSaboteur = IsLocalPlayerSaboteur();
        if (isSaboteur)
        {
            currentCoverage = Mathf.Min(currentCoverage + 0.045f, 0.98f);
        }
        else
        {
            currentCoverage = Mathf.Max(currentCoverage - 0.045f, 0.04f);
        }

        SetVignetteCoverage(currentCoverage);
        GameAudio.PlayDrowningStruggle(!isSaboteur);
        GameAudio.UpdateHeartbeatTension(currentCoverage);
        StartCoroutine(SingleHeartbeatVignettePulse(isSaboteur));
    }

    private void UpdatePressCountDisplay(int count)
    {
        if (pressCountText != null)
        {
            pressCountText.text = count > 0 ? $"Presses: {count}" : "";
        }
    }

    private void SetInstruction(string text)
    {
        if (instructionText != null)
        {
            instructionText.text = text;
        }
    }

    private void SetUIVisible(bool visible)
    {
        if (uiRoot != null)
        {
            uiRoot.SetActive(visible);
        }

        if (canvasGroup != null)
        {
            canvasGroup.alpha = visible ? 1f : 0f;
            canvasGroup.blocksRaycasts = visible;
        }
    }

    public void PlayIntroAnimation()
    {
        if (uiAnimator == null)
        {
            uiAnimator = GetComponentInChildren<Animator>(true);
        }

        if (uiAnimator != null)
        {
            uiAnimator.gameObject.SetActive(true);
            uiAnimator.enabled = true;
            uiAnimator.Rebind();
            if (!string.IsNullOrEmpty(introAnimationStateName))
            {
                uiAnimator.Play(introAnimationStateName, 0, 0f);
            }
        }
    }

    public void UpdateLaboonIcons(int remaining)
    {
        if (laboonIconObjects != null && laboonIconObjects.Length > 0)
        {
            for (int i = 0; i < laboonIconObjects.Length; i++)
            {
                if (laboonIconObjects[i] != null)
                {
                    laboonIconObjects[i].SetActive(i < remaining);
                }
            }
        }

        if (laboonIconsText != null)
        {
            string icons = "";
            for (int i = 0; i < remaining; i++)
            {
                icons += "🐋 ";
            }
            laboonIconsText.text = icons.TrimEnd();
        }
    }

    private void SetVignetteCoverage(float coverage)
    {
        currentCoverage = Mathf.Clamp01(coverage);

        if (runtimeVignetteMat != null)
        {
            runtimeVignetteMat.SetFloat(CoverageProperty, currentCoverage);
        }
        else if (vignetteImage != null)
        {
            Color c = vignetteColor;
            c.a = currentCoverage;
            vignetteImage.color = c;
        }
    }

    private void AnimateVignetteCoverage(float targetCoverage, float duration)
    {
        if (vignetteCoverageCoroutine != null)
        {
            StopCoroutine(vignetteCoverageCoroutine);
        }

        vignetteCoverageCoroutine = StartCoroutine(VignetteCoverageRoutine(targetCoverage, duration));
    }

    private void AnimateContestVignetteCoverage(float targetCoverage, float duration)
    {
        if (vignetteCoverageCoroutine != null)
        {
            StopCoroutine(vignetteCoverageCoroutine);
        }

        vignetteCoverageCoroutine = StartCoroutine(ContestVignetteRoutine(targetCoverage, duration));
    }

    private IEnumerator ContestVignetteRoutine(float target, float duration)
    {
        float speed = Mathf.Abs(target - currentCoverage) / Mathf.Max(duration, 0.1f);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            currentCoverage = Mathf.MoveTowards(currentCoverage, target, speed * Time.deltaTime);
            SetVignetteCoverage(currentCoverage);
            yield return null;
        }

        SetVignetteCoverage(target);
        vignetteCoverageCoroutine = null;
    }

    private IEnumerator VignetteCoverageRoutine(float target, float duration)
    {
        float start = currentCoverage;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            float smoothT = Mathf.SmoothStep(0f, 1f, t);
            SetVignetteCoverage(Mathf.Lerp(start, target, smoothT));
            yield return null;
        }

        SetVignetteCoverage(target);
        vignetteCoverageCoroutine = null;
    }

    private IEnumerator SingleHeartbeatVignettePulse(bool isSaboteur = false)
    {
        float original = currentCoverage;
        float bumped = isSaboteur
            ? Mathf.Min(original + 0.035f, 0.98f)
            : Mathf.Max(original - 0.035f, 0.04f);

        SetVignetteCoverage(bumped);
        yield return new WaitForSeconds(0.05f);
        SetVignetteCoverage(original);
    }

    private bool IsLocalPlayerSaboteur()
    {
        if (Unity.Netcode.NetworkManager.Singleton != null &&
            Unity.Netcode.NetworkManager.Singleton.LocalClient != null &&
            Unity.Netcode.NetworkManager.Singleton.LocalClient.PlayerObject != null)
        {
            NetworkPlayerRole role = Unity.Netcode.NetworkManager.Singleton.LocalClient.PlayerObject.GetComponent<NetworkPlayerRole>();
            if (role != null)
            {
                return role.IsSaboteur();
            }
        }
        return false;
    }

    private IEnumerator RunContestProgressBar(float duration)
    {
        if (contestProgressBar == null)
            yield break;

        contestProgressBar.gameObject.SetActive(true);
        contestProgressBar.value = 1f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            contestProgressBar.value = 1f - (elapsed / duration);
            yield return null;
        }

        contestProgressBar.value = 0f;
        contestProgressBar.gameObject.SetActive(false);
    }

    private void StartTextPulse()
    {
        StopTextPulse();
        textPulseCoroutine = StartCoroutine(TextPulseRoutine());
    }

    private void StopTextPulse()
    {
        if (textPulseCoroutine != null)
        {
            StopCoroutine(textPulseCoroutine);
            textPulseCoroutine = null;
        }

        if (instructionText != null)
        {
            instructionText.transform.localScale = Vector3.one;
        }
    }

    private IEnumerator TextPulseRoutine()
    {
        if (instructionText == null)
            yield break;

        while (true)
        {
            float elapsed = 0f;
            while (elapsed < 0.25f)
            {
                elapsed += Time.deltaTime;
                float scale = Mathf.Lerp(1f, 1.2f, elapsed / 0.25f);
                instructionText.transform.localScale = Vector3.one * scale;
                yield return null;
            }

            elapsed = 0f;
            while (elapsed < 0.25f)
            {
                elapsed += Time.deltaTime;
                float scale = Mathf.Lerp(1.2f, 1f, elapsed / 0.25f);
                instructionText.transform.localScale = Vector3.one * scale;
                yield return null;
            }
        }
    }
}
