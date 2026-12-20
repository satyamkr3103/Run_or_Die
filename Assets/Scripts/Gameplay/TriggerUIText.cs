using System.Collections;
using UnityEngine;
using Unity.Netcode;

[DisallowMultipleComponent]
[RequireComponent(typeof(Collider))]
[AddComponentMenu("Gameplay/Trigger UI Text")]
public class TriggerUIText : MonoBehaviour
{
    [Header("On Enter UI")]
    [Tooltip("GameObject to enable for the Runner on trigger enter.")]
    [SerializeField] private GameObject runnerOnEnter;

    [Tooltip("GameObject to enable for the Saboteur on trigger enter.")]
    [SerializeField] private GameObject saboteurOnEnter;

    [Header("On Exit UI")]
    [Tooltip("GameObject to enable for the Runner on trigger exit.")]
    [SerializeField] private GameObject runnerOnExit;

    [Tooltip("GameObject to enable for the Saboteur on trigger exit.")]
    [SerializeField] private GameObject saboteurOnExit;

    [Header("Auto Disable")]
    [Tooltip("Time in seconds before automatically disabling the GameObject (0 = do not auto-disable).")]
    [SerializeField] private float durationSeconds = 3.0f;

    private Coroutine runnerEnterRoutine;
    private Coroutine saboteurEnterRoutine;
    private Coroutine runnerExitRoutine;
    private Coroutine saboteurExitRoutine;

    private void Reset()
    {
        Collider col = GetComponent<Collider>();
        if (col != null)
        {
            col.isTrigger = true;
        }
    }

    private void Awake()
    {
        Collider col = GetComponent<Collider>();
        if (col != null)
        {
            col.isTrigger = true;
        }
    }

    private void Start()
    {

        if (runnerOnEnter != null) runnerOnEnter.SetActive(false);
        if (saboteurOnEnter != null) saboteurOnEnter.SetActive(false);
        if (runnerOnExit != null) runnerOnExit.SetActive(false);
        if (saboteurOnExit != null) saboteurOnExit.SetActive(false);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (Time.timeSinceLevelLoad < 0.5f) return;
        if (!IsPlayer(other)) return;

        bool isSaboteur = IsLocalPlayerSaboteur();
        if (isSaboteur)
        {
            ShowObject(saboteurOnEnter, ref saboteurEnterRoutine);
        }
        else
        {
            ShowObject(runnerOnEnter, ref runnerEnterRoutine);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (Time.timeSinceLevelLoad < 0.5f) return;
        if (!IsPlayer(other)) return;

        bool isSaboteur = IsLocalPlayerSaboteur();
        if (isSaboteur)
        {
            ShowObject(saboteurOnExit, ref saboteurExitRoutine);
        }
        else
        {
            ShowObject(runnerOnExit, ref runnerExitRoutine);
        }
    }

    private void ShowObject(GameObject target, ref Coroutine routine)
    {
        if (target == null) return;

        target.SetActive(true);

        if (routine != null)
        {
            StopCoroutine(routine);
            routine = null;
        }

        if (durationSeconds > 0f)
        {
            routine = StartCoroutine(DisableAfterTime(target));
        }
    }

    private IEnumerator DisableAfterTime(GameObject target)
    {
        yield return new WaitForSeconds(durationSeconds);
        if (target != null)
        {
            target.SetActive(false);
        }
    }

    private bool IsPlayer(Collider other)
    {
        if (other == null) return false;
        if (other.isTrigger) return false;

        return other.CompareTag("Player") ||
               other.GetComponentInParent<NetworkPlayerRole>() != null ||
               other.GetComponentInParent<RunnerMovement>() != null;
    }

    private static bool IsLocalPlayerSaboteur()
    {
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
        {
            if (NetworkManager.Singleton.LocalClient != null && NetworkManager.Singleton.LocalClient.PlayerObject != null)
            {
                NetworkPlayerRole role = NetworkManager.Singleton.LocalClient.PlayerObject.GetComponent<NetworkPlayerRole>();
                if (role != null && role.Role.Value != PlayerRole.Unknown)
                {
                    return role.IsSaboteur();
                }
            }

            foreach (var client in NetworkManager.Singleton.ConnectedClientsList)
            {
                if (client.PlayerObject != null && client.PlayerObject.IsOwner)
                {
                    NetworkPlayerRole role = client.PlayerObject.GetComponent<NetworkPlayerRole>();
                    if (role != null)
                        return role.IsSaboteur();
                }
            }
        }

        if (NetworkSessionData.SelectedRole == NetworkRoleChoice.SaboteurClient)
        {
            return true;
        }

        if (GameManager.Instance != null && GameManager.Instance.GetSoloTestMode() == GameManager.SoloTestMode.SoloSaboteur)
        {
            return true;
        }

        return false;
    }
}
