using UnityEngine;
using UnityEngine.Rendering;
using Unity.Netcode;

[RequireComponent(typeof(Volume))]
public class SaboteurGlobalVolume : MonoBehaviour
{
    private Volume volume;

    private void Awake()
    {
        volume = GetComponent<Volume>();
    }

    private bool? cachedIsSaboteur = null;
    private float nextRoleCheckTime = 0f;

    private void Start()
    {
        ApplyRoleVisibility();
    }

    private void Update()
    {
        if (!cachedIsSaboteur.HasValue && Time.time >= nextRoleCheckTime)
        {
            nextRoleCheckTime = Time.time + 0.5f;
            ApplyRoleVisibility();
        }
    }

    private void ApplyRoleVisibility()
    {
        if (volume == null) return;

        bool isSaboteur = IsLocalSaboteur();

        volume.enabled = isSaboteur;
        volume.weight = isSaboteur ? 1f : 0f;
    }

    private bool IsLocalSaboteur()
    {
        if (cachedIsSaboteur.HasValue)
        {
            return cachedIsSaboteur.Value;
        }

        if (NetworkManager.Singleton != null &&
            NetworkManager.Singleton.LocalClient != null &&
            NetworkManager.Singleton.LocalClient.PlayerObject != null)
        {
            NetworkPlayerRole role = NetworkManager.Singleton.LocalClient.PlayerObject.GetComponent<NetworkPlayerRole>();
            if (role != null && role.Role.Value != PlayerRole.Unknown)
            {
                cachedIsSaboteur = role.IsSaboteur();
                return cachedIsSaboteur.Value;
            }
        }

        if (NetworkSessionData.SelectedRole == NetworkRoleChoice.SaboteurClient)
        {
            cachedIsSaboteur = true;
            return true;
        }

        if (NetworkSessionData.SelectedRole == NetworkRoleChoice.RunnerHost)
        {
            cachedIsSaboteur = false;
            return false;
        }

        return MountainSpike.CheckIsLocalSaboteur();
    }
}
