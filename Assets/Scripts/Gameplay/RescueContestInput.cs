using UnityEngine;
using UnityEngine.InputSystem;

[AddComponentMenu("Gameplay/Rescue Contest Input")]
public class RescueContestInput : MonoBehaviour
{
    [Header("UI Reference (Auto-found if null)")]
    [SerializeField] private WaterRescueUI rescueUI;

    [Header("Audio Feedback")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip tapSound;

    private void Awake()
    {
        if (rescueUI == null)
        {
            rescueUI = GetComponent<WaterRescueUI>() ?? FindFirstObjectByType<WaterRescueUI>();
        }

        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
        }
    }

    private void Update()
    {
        if (WaterRescueManager.Instance == null)
            return;

        if (WaterRescueManager.Instance.CurrentState != WaterRescueState.Contest)
            return;

        bool tapped = false;

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.xKey.wasPressedThisFrame)
        {
            tapped = true;
        }

        Gamepad gamepad = Gamepad.current;
        if (!tapped && gamepad != null && gamepad.buttonWest.wasPressedThisFrame)
        {
            tapped = true;
        }

        if (tapped)
        {
            RegisterTap();
        }
    }

    private void RegisterTap()
    {
        if (rescueUI != null)
        {
            rescueUI.OnLocalPlayerPressedX();
        }

        if (audioSource != null && tapSound != null)
        {
            audioSource.PlayOneShot(tapSound, 0.6f);
        }

        if (UnderwaterVisualController.Instance != null)
        {
            UnderwaterVisualController.Instance.TriggerStruggleBurst(transform.position);
        }

        if (WaterRescueManager.Instance != null)
        {
            WaterRescueManager.Instance.SubmitContestTapServerRpc();
        }
    }
}
