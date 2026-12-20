using UnityEngine;
using TMPro;

[RequireComponent(typeof(TMP_Text))]
public class CCTVCamNumber : MonoBehaviour
{
    [Header("Format Settings")]
    [Tooltip("Prefix text before the number.")]
    [SerializeField] private string prefix = "CAM ";

    [Tooltip("Number of digits to pad (e.g., 2 = 'CAM 01', 1 = 'CAM 1').")]
    [SerializeField] private int minDigits = 2;

    private TMP_Text textComponent;
    private SaboteurCameraSwitcher cameraSwitcher;
    private int currentDisplayNumber = 1;

    private void Awake()
    {
        textComponent = GetComponent<TMP_Text>();
    }

    private void OnEnable()
    {
        FindCameraSwitcher();
        UpdateDisplay();
    }

    private void Start()
    {
        FindCameraSwitcher();
        UpdateDisplay();
    }

    private float nextSearchTime = 0f;

    private void Update()
    {
        if (cameraSwitcher == null && Time.time >= nextSearchTime)
        {
            nextSearchTime = Time.time + 1.0f;
            FindCameraSwitcher();
        }

        if (cameraSwitcher != null)
        {
            int activeIndex = cameraSwitcher.CurrentCameraIndex + 1;
            if (activeIndex != currentDisplayNumber)
            {
                currentDisplayNumber = activeIndex;
                UpdateDisplay();
            }
        }
    }

    private void FindCameraSwitcher()
    {
        if (cameraSwitcher != null) return;

        cameraSwitcher = FindFirstObjectByType<SaboteurCameraSwitcher>(FindObjectsInactive.Include);
        if (cameraSwitcher != null)
        {
            cameraSwitcher.OnCameraChanged -= HandleCameraChanged;
            cameraSwitcher.OnCameraChanged += HandleCameraChanged;
            currentDisplayNumber = cameraSwitcher.CurrentCameraIndex + 1;
            UpdateDisplay();
        }
    }

    private void OnDestroy()
    {
        if (cameraSwitcher != null)
        {
            cameraSwitcher.OnCameraChanged -= HandleCameraChanged;
        }
    }

    private void HandleCameraChanged(int newIndex)
    {
        currentDisplayNumber = newIndex + 1;
        UpdateDisplay();
    }

    private void UpdateDisplay()
    {
        if (textComponent == null) return;

        string formattedNumber = currentDisplayNumber.ToString(new string('0', minDigits));
        textComponent.text = $"{prefix}{formattedNumber}";
    }
}
