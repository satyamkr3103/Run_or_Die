using System;
using System.Threading.Tasks;
using UnityEngine;
using Unity.Services.Core;
using Unity.Services.Authentication;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;

public class RelayManager : MonoBehaviour
{
    public static RelayManager Instance { get; private set; }

    public string JoinCode { get; private set; } = "";
    public bool IsRelayReady { get; private set; } = false;

    public event Action<string> OnJoinCodeGenerated;
    public event Action<string> OnRelayError;

    private bool servicesInitialized = false;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    public async Task InitializeServicesAsync()
    {
        if (servicesInitialized) return;

        try
        {
            await UnityServices.InitializeAsync();

            if (!AuthenticationService.Instance.IsSignedIn)
            {
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
            }

            servicesInitialized = true;
            Debug.Log("[RelayManager] Unity Services initialized and signed in anonymously.");
        }
        catch (Exception e)
        {
            Debug.LogError($"[RelayManager] Failed to initialize Unity Services: {e.Message}");
            OnRelayError?.Invoke($"Failed to initialize services: {e.Message}");
        }
    }

    /// <summary>
    /// Host creates a relay allocation, gets a join code, configures transport, and starts host.
    /// </summary>
    public async Task<bool> StartHostWithRelay(int maxConnections = 1)
    {
        try
        {
            await InitializeServicesAsync();

            if (!servicesInitialized)
            {
                Debug.LogError("[RelayManager] Services not initialized, cannot start host.");
                OnRelayError?.Invoke("Unity Services not initialized.");
                return false;
            }

            Debug.Log("[RelayManager] Creating relay allocation...");
            Allocation allocation = await RelayService.Instance.CreateAllocationAsync(maxConnections);

            JoinCode = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);
            Debug.Log($"[RelayManager] Relay allocation created. Join Code: {JoinCode}");

            var transport = NetworkManager.Singleton.GetComponent<UnityTransport>();
            if (transport == null)
            {
                Debug.LogError("[RelayManager] UnityTransport component not found on NetworkManager!");
                OnRelayError?.Invoke("UnityTransport component missing.");
                return false;
            }

            var relayServerData = AllocationUtils.ToRelayServerData(allocation, "dtls");
            transport.SetRelayServerData(relayServerData);

            bool success = NetworkManager.Singleton.StartHost();
            if (success)
            {
                IsRelayReady = true;
                OnJoinCodeGenerated?.Invoke(JoinCode);
                Debug.Log($"[RelayManager] Host started successfully. Share Join Code: {JoinCode}");
            }
            else
            {
                Debug.LogError("[RelayManager] NetworkManager.StartHost() failed.");
                OnRelayError?.Invoke("Failed to start host.");
            }

            return success;
        }
        catch (RelayServiceException e)
        {
            Debug.LogError($"[RelayManager] Relay error while starting host: {e.Message}");
            OnRelayError?.Invoke($"Relay error: {e.Message}");
            return false;
        }
        catch (Exception e)
        {
            Debug.LogError($"[RelayManager] Error starting host: {e.Message}");
            OnRelayError?.Invoke($"Error: {e.Message}");
            return false;
        }
    }

    /// <summary>
    /// Client joins a relay allocation using a join code, configures transport, and starts client.
    /// </summary>
    public async Task<bool> JoinWithRelay(string joinCode)
    {
        if (string.IsNullOrWhiteSpace(joinCode))
        {
            Debug.LogError("[RelayManager] Join code is empty!");
            OnRelayError?.Invoke("Join code cannot be empty.");
            return false;
        }

        try
        {
            await InitializeServicesAsync();

            if (!servicesInitialized)
            {
                Debug.LogError("[RelayManager] Services not initialized, cannot join.");
                OnRelayError?.Invoke("Unity Services not initialized.");
                return false;
            }

            Debug.Log($"[RelayManager] Joining relay with code: {joinCode}...");
            JoinAllocation joinAllocation = await RelayService.Instance.JoinAllocationAsync(joinCode);

            var transport = NetworkManager.Singleton.GetComponent<UnityTransport>();
            if (transport == null)
            {
                Debug.LogError("[RelayManager] UnityTransport component not found on NetworkManager!");
                OnRelayError?.Invoke("UnityTransport component missing.");
                return false;
            }

            var relayServerData = AllocationUtils.ToRelayServerData(joinAllocation, "dtls");
            transport.SetRelayServerData(relayServerData);

            JoinCode = joinCode;

            bool success = NetworkManager.Singleton.StartClient();
            if (success)
            {
                IsRelayReady = true;
                Debug.Log($"[RelayManager] Client started, connecting via relay with code: {joinCode}");
            }
            else
            {
                Debug.LogError("[RelayManager] NetworkManager.StartClient() failed.");
                OnRelayError?.Invoke("Failed to start client.");
            }

            return success;
        }
        catch (RelayServiceException e)
        {
            Debug.LogError($"[RelayManager] Relay error while joining: {e.Message}");
            OnRelayError?.Invoke($"Invalid join code or relay error: {e.Message}");
            return false;
        }
        catch (Exception e)
        {
            Debug.LogError($"[RelayManager] Error joining: {e.Message}");
            OnRelayError?.Invoke($"Error: {e.Message}");
            return false;
        }
    }

    /// <summary>
    /// Resets relay state. Call when returning to main menu or disconnecting.
    /// </summary>
    public void ResetRelay()
    {
        JoinCode = "";
        IsRelayReady = false;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }
}
