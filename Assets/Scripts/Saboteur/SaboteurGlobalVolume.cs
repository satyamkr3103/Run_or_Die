using UnityEngine;
using UnityEngine.Rendering;
using Unity.Netcode;

/// <summary>
/// Attach this script to your Global Volume GameObject.
/// It completely disables the Volume on the Runner screen and enables it on the Saboteur screen.
/// </summary>
[RequireComponent(typeof(Volume))]
public class SaboteurGlobalVolume : MonoBehaviour
{
    private Volume volume;

    private void Awake()
    {
        volume = GetComponent<Volume>();
    }

    private void Start()
    {
        ApplyRoleVisibility();
    }

    private void Update()
    {
        ApplyRoleVisibility();
    }

    private void ApplyRoleVisibility()
    {
        if (volume == null) return;

        bool isSaboteur = IsLocalSaboteur();

        // Enable volume only for Saboteur, completely disable for Runner
        volume.enabled = isSaboteur;
        volume.weight = isSaboteur ? 1f : 0f;
    }

    /// <summary>
    /// Checks if the local player is the Saboteur.
    /// </summary>
    private bool IsLocalSaboteur()
    {
        // 1. Check Network Player Role
        if (NetworkManager.Singleton != null &&
            NetworkManager.Singleton.LocalClient != null &&
            NetworkManager.Singleton.LocalClient.PlayerObject != null)
        {
            NetworkPlayerRole role = NetworkManager.Singleton.LocalClient.PlayerObject.GetComponent<NetworkPlayerRole>();
            if (role != null)
            {
                return role.IsSaboteur();
            }
        }

        // 2. Check Role Selection Data
        if (NetworkSessionData.SelectedRole == NetworkRoleChoice.SaboteurClient)
        {
            return true;
        }

        // 3. Fallback: check if Saboteur camera switcher is active
        SaboteurCameraSwitcher switcher = FindFirstObjectByType<SaboteurCameraSwitcher>();
        if (switcher != null && switcher.gameObject.activeInHierarchy)
        {
            return true;
        }

        return false;
    }
}
