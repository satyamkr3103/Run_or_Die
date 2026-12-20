using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;
using Unity.Netcode;

public enum UIAlertTargetRole
{
    Everyone,
    SaboteurOnly,
    RunnerOnly,
    LocalPlayerOnly
}

[DisallowMultipleComponent]
[AddComponentMenu("UI/UI Text Alert Display")]
public class UITextAlertDisplay : NetworkBehaviour
{
    private static readonly List<UITextAlertDisplay> activeDisplays = new List<UITextAlertDisplay>();

    [Header("UI References (Assign Your Own Elements)")]
    [Tooltip("Optional TextMeshPro component to update the message text.")]
    [SerializeField] private TMP_Text alertText;

    [Tooltip("Optional Animator to trigger animation states.")]
    [SerializeField] private Animator animator;

    [Tooltip("Animator trigger parameter name to fire on alert.")]
    [SerializeField] private string animTriggerName = "Show";

    [Header("Target & Timing")]
    [Tooltip("Which player role this UI display belongs to.")]
    [SerializeField] private UIAlertTargetRole targetRole = UIAlertTargetRole.SaboteurOnly;

    [Tooltip("Seconds to show before auto-hiding (0 = do not auto-hide).")]
    [SerializeField] private float autoHideDuration = 3.0f;

    private Coroutine hideCoroutine;

    private void OnEnable()
    {
        if (!activeDisplays.Contains(this))
            activeDisplays.Add(this);
    }

    private void OnDisable()
    {
        activeDisplays.Remove(this);
    }

    public static void Trigger(string message, UIAlertTargetRole target = UIAlertTargetRole.Everyone)
    {
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
        {

            for (int i = 0; i < activeDisplays.Count; i++)
            {
                if (activeDisplays[i] != null && activeDisplays[i].IsSpawned)
                {
                    activeDisplays[i].BroadcastAlertRpc(message, (int)target);
                    return;
                }
            }
        }

        DispatchLocal(message, target);
    }

    [Rpc(SendTo.Everyone)]
    private void BroadcastAlertRpc(string message, int targetInt)
    {
        DispatchLocal(message, (int)targetInt);
    }

    private static void DispatchLocal(string message, int targetInt)
    {
        DispatchLocal(message, (UIAlertTargetRole)targetInt);
    }

    private static void DispatchLocal(string message, UIAlertTargetRole target)
    {
        bool isSaboteur = IsLocalPlayerSaboteur();

        for (int i = 0; i < activeDisplays.Count; i++)
        {
            UITextAlertDisplay disp = activeDisplays[i];
            if (disp == null) continue;

            if (MatchesRole(disp.targetRole, target, isSaboteur))
            {
                disp.Show(message);
            }
        }
    }

    private static bool MatchesRole(UIAlertTargetRole displayRole, UIAlertTargetRole broadcastTarget, bool isSaboteur)
    {
        if (broadcastTarget == UIAlertTargetRole.SaboteurOnly && !isSaboteur) return false;
        if (broadcastTarget == UIAlertTargetRole.RunnerOnly && isSaboteur) return false;

        if (displayRole == UIAlertTargetRole.SaboteurOnly && !isSaboteur) return false;
        if (displayRole == UIAlertTargetRole.RunnerOnly && isSaboteur) return false;

        return true;
    }

    private static bool IsLocalPlayerSaboteur()
    {
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening)
            return false;

        foreach (var client in NetworkManager.Singleton.ConnectedClientsList)
        {
            if (client.PlayerObject != null && client.PlayerObject.IsOwner)
            {
                NetworkPlayerRole role = client.PlayerObject.GetComponent<NetworkPlayerRole>();
                if (role != null)
                    return role.IsSaboteur();
            }
        }
        return false;
    }

    public void Show(string message = null)
    {
        gameObject.SetActive(true);

        if (alertText != null && !string.IsNullOrEmpty(message))
        {
            alertText.text = message;
        }

        if (animator != null && !string.IsNullOrEmpty(animTriggerName))
        {
            animator.SetTrigger(animTriggerName);
        }

        if (autoHideDuration > 0.05f)
        {
            if (hideCoroutine != null) StopCoroutine(hideCoroutine);
            hideCoroutine = StartCoroutine(AutoHideRoutine(autoHideDuration));
        }
    }

    public void Hide()
    {
        gameObject.SetActive(false);
    }

    private IEnumerator AutoHideRoutine(float duration)
    {
        yield return new WaitForSeconds(duration);
        gameObject.SetActive(false);
    }
}
