using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;

[DisallowMultipleComponent]
[AddComponentMenu("UI/Seagull Delivery UI")]
public class SeagullDeliveryUI : MonoBehaviour
{
    [Header("Manager Reference (Auto-detected if unassigned)")]
    [SerializeField] private SeagullDeliveryManager deliveryManager;

    [Header("Dodge Meter UI Elements")]
    [Tooltip("Optional UI Slider displaying dodge meter (0 - 100%).")]
    [SerializeField] private Slider dodgeMeterSlider;

    [Tooltip("Optional UI Image fill displaying dodge meter (0.0 - 1.0).")]
    [SerializeField] private Image dodgeMeterFillImage;

    [Header("Whistle Ready UI")]
    [Tooltip("GameObject (e.g. prompt banner / icon) activated when whistle is ready.")]
    [SerializeField] private GameObject whistleReadyGameObject;

    [Tooltip("Optional clickable button to trigger whistle.")]
    [SerializeField] private Button whistleButton;

    [Header("Status & Hint UI (Optional)")]
    [Tooltip("Optional TMP text displaying delivery status / key prompts.")]
    [SerializeField] private TMP_Text deliveryStatusText;

    [Header("Input Key")]
    [Tooltip("Keyboard key to trigger whistle when ready (default: T).")]
    [SerializeField] private Key whistleKey = Key.T;

    private float cachedMeter = -1f;
    private SeagullDeliveryState cachedState = (SeagullDeliveryState)255;
    private bool isSubscribed = false;

    private void Awake()
    {
        if (deliveryManager == null)
        {
            deliveryManager = FindFirstObjectByType<SeagullDeliveryManager>();
        }

        if (whistleButton != null)
        {
            whistleButton.onClick.AddListener(OnWhistleButtonClicked);
        }
    }

    private void Start()
    {
        TrySubscribe();
        RefreshUI();
    }

    private void OnEnable()
    {
        TrySubscribe();
        RefreshUI();
    }

    private void OnDisable()
    {
        Unsubscribe();
    }

    private void OnDestroy()
    {
        Unsubscribe();

        if (whistleButton != null)
        {
            whistleButton.onClick.RemoveListener(OnWhistleButtonClicked);
        }
    }

    private void TrySubscribe()
    {
        if (isSubscribed) return;

        if (deliveryManager == null)
        {
            deliveryManager = SeagullDeliveryManager.Instance ?? FindFirstObjectByType<SeagullDeliveryManager>();
        }

        if (deliveryManager != null)
        {
            deliveryManager.OnDodgeMeterChanged -= HandleMeterChanged;
            deliveryManager.OnDodgeMeterChanged += HandleMeterChanged;

            deliveryManager.OnDeliveryStateChanged -= HandleStateChanged;
            deliveryManager.OnDeliveryStateChanged += HandleStateChanged;

            isSubscribed = true;
        }
    }

    private void Unsubscribe()
    {
        if (!isSubscribed || deliveryManager == null) return;

        deliveryManager.OnDodgeMeterChanged -= HandleMeterChanged;
        deliveryManager.OnDeliveryStateChanged -= HandleStateChanged;
        isSubscribed = false;
    }

    private void Update()
    {
        if (!isSubscribed)
        {
            TrySubscribe();
        }

        if (deliveryManager != null && deliveryManager.IsWhistleReady)
        {
            if (Keyboard.current != null && Keyboard.current[whistleKey].wasPressedThisFrame)
            {
                OnWhistleTriggered();
            }
        }
    }

    private void HandleMeterChanged(float newMeter)
    {
        UpdateMeterDisplay(newMeter);
    }

    private void HandleStateChanged(SeagullDeliveryState newState)
    {
        UpdateStateDisplay(newState);
    }

    private void RefreshUI()
    {
        if (deliveryManager == null) return;

        UpdateMeterDisplay(deliveryManager.DodgeMeter);
        UpdateStateDisplay(deliveryManager.DeliveryState);
    }

    private void UpdateMeterDisplay(float meter)
    {
        if (Mathf.Approximately(cachedMeter, meter)) return;
        cachedMeter = meter;

        if (dodgeMeterSlider != null)
        {
            dodgeMeterSlider.value = meter;
        }

        if (dodgeMeterFillImage != null)
        {
            dodgeMeterFillImage.fillAmount = Mathf.Clamp01(meter / 100f);
        }

        UpdateStatusText();
    }

    private void UpdateStateDisplay(SeagullDeliveryState state)
    {
        if (cachedState == state) return;
        cachedState = state;

        bool isReady = state == SeagullDeliveryState.Ready;

        if (whistleReadyGameObject != null)
        {
            whistleReadyGameObject.SetActive(isReady);
        }

        if (whistleButton != null)
        {
            whistleButton.interactable = isReady;
        }

        UpdateStatusText();
    }

    private void UpdateStatusText()
    {
        if (deliveryStatusText == null || deliveryManager == null) return;

        SeagullDeliveryState state = deliveryManager.DeliveryState;
        float meter = deliveryManager.DodgeMeter;

        deliveryStatusText.text = state switch
        {
            SeagullDeliveryState.Idle => meter > 0 ? $"DODGE METER: {meter:F0}%" : "",
            SeagullDeliveryState.Ready => $"<color=#00FFAA>WHISTLE READY!</color> Press [{whistleKey}]",
            SeagullDeliveryState.InFlight => "<color=#FFD700>SEAGULL INCOMING...</color>",
            SeagullDeliveryState.SackDropped => "<color=#FFAA00>FOOD SACK DROPPING!</color>",
            SeagullDeliveryState.SackLanded => "<color=#00FF66>COLLECT FOOD SACK TO HEAL!</color>",
            SeagullDeliveryState.Completed => "<color=#00FF00>+HEALED!</color>",
            _ => ""
        };
    }

    private void OnWhistleButtonClicked()
    {
        OnWhistleTriggered();
    }

    private void OnWhistleTriggered()
    {
        if (deliveryManager != null)
        {
            deliveryManager.RequestWhistle();
        }
    }
}
