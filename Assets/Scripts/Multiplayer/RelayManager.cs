using System;
using System.Threading.Tasks;
using UnityEngine;
using Unity.Services.Core;
using Unity.Services.Authentication;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;

[DefaultExecutionOrder(-100)]
public class RelayManager : MonoBehaviour
{
    private static RelayManager instance;

    public static RelayManager Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindFirstObjectByType<RelayManager>();
                if (instance == null)
                {
                    GameObject go = new GameObject("[RelayManager]");
                    instance = go.AddComponent<RelayManager>();
                    DontDestroyOnLoad(go);
                }
            }
            return instance;
        }
        private set => instance = value;
    }

    public string JoinCode { get; private set; } = "";
    public bool IsRelayReady { get; private set; } = false;

    public event Action<string> OnJoinCodeGenerated;
    public event Action<string> OnRelayError;

    private bool servicesInitialized = false;
    private bool isInitializing = false;

    private void Awake()
    {
        if (instance == null)
        {
            instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else if (instance != this)
        {
            Destroy(gameObject);
        }
    }

    public async Task InitializeServicesAsync()
    {
        if (servicesInitialized && AuthenticationService.Instance != null && AuthenticationService.Instance.IsSignedIn)
            return;

        if (isInitializing)
        {
            while (isInitializing)
            {
                await Task.Yield();
            }
            return;
        }

        isInitializing = true;

        try
        {

            if (UnityServices.State == ServicesInitializationState.Uninitialized)
            {
                var options = new InitializationOptions();
                string profile = "Player_" + UnityEngine.Random.Range(100000, 999999);
                options.SetProfile(profile);

                await UnityServices.InitializeAsync(options);
            }

            if (AuthenticationService.Instance != null && !AuthenticationService.Instance.IsSignedIn)
            {

                await AuthenticationService.Instance.SignInAnonymouslyAsync();

            }

            servicesInitialized = true;

        }
        catch (Exception e)
        {

            OnRelayError?.Invoke($"Failed to initialize services: {e.Message}");
        }
        finally
        {
            isInitializing = false;
        }
    }

    public async Task<bool> StartHostWithRelay(int maxConnections = 2)
    {
        try
        {

            await InitializeServicesAsync();

            if (!servicesInitialized)
            {

                OnRelayError?.Invoke("Unity Services not initialized.");
                return false;
            }

            if (NetworkManager.Singleton == null)
            {

                OnRelayError?.Invoke("NetworkManager missing.");
                return false;
            }

            if (NetworkManager.Singleton.IsListening)
            {

                NetworkManager.Singleton.Shutdown();
                await Task.Yield();
            }

            Allocation allocation = await RelayService.Instance.CreateAllocationAsync(maxConnections);

            JoinCode = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);

            var transport = NetworkManager.Singleton.GetComponent<UnityTransport>();
            if (transport == null)
            {

                OnRelayError?.Invoke("UnityTransport component missing.");
                return false;
            }

            var relayServerData = AllocationUtils.ToRelayServerData(allocation, "udp");
            transport.SetRelayServerData(relayServerData);
            transport.MaxPacketQueueSize = 256;
            transport.HeartbeatTimeoutMS = 1500;
            transport.ConnectTimeoutMS = 2500;

            bool success = NetworkManager.Singleton.StartHost();
            if (success)
            {
                IsRelayReady = true;
                OnJoinCodeGenerated?.Invoke(JoinCode);

            }
            else
            {

                OnRelayError?.Invoke("Failed to start host.");
            }

            return success;
        }
        catch (RelayServiceException e)
        {

            OnRelayError?.Invoke($"Relay error: {e.Message}");
            return false;
        }
        catch (Exception e)
        {

            OnRelayError?.Invoke($"Error: {e.Message}");
            return false;
        }
    }

    public async Task<bool> JoinWithRelay(string joinCode)
    {
        if (string.IsNullOrWhiteSpace(joinCode))
        {

            OnRelayError?.Invoke("Join code cannot be empty.");
            return false;
        }

        joinCode = joinCode.Trim().ToUpperInvariant();

        try
        {

            await InitializeServicesAsync();

            if (!servicesInitialized)
            {

                OnRelayError?.Invoke("Unity Services not initialized.");
                return false;
            }

            if (NetworkManager.Singleton == null)
            {

                OnRelayError?.Invoke("NetworkManager missing.");
                return false;
            }

            if (NetworkManager.Singleton.IsListening)
            {

                NetworkManager.Singleton.Shutdown();
                await Task.Yield();
            }

            JoinAllocation joinAllocation = await RelayService.Instance.JoinAllocationAsync(joinCode);

            var transport = NetworkManager.Singleton.GetComponent<UnityTransport>();
            if (transport == null)
            {

                OnRelayError?.Invoke("UnityTransport component missing.");
                return false;
            }

            var relayServerData = AllocationUtils.ToRelayServerData(joinAllocation, "udp");
            transport.SetRelayServerData(relayServerData);
            transport.MaxPacketQueueSize = 256;
            transport.HeartbeatTimeoutMS = 1500;
            transport.ConnectTimeoutMS = 2500;

            JoinCode = joinCode;

            bool success = NetworkManager.Singleton.StartClient();
            if (success)
            {
                IsRelayReady = true;

            }
            else
            {

                OnRelayError?.Invoke("Failed to start client.");
            }

            return success;
        }
        catch (RelayServiceException e)
        {

            OnRelayError?.Invoke($"Invalid join code or relay error: {e.Message}");
            return false;
        }
        catch (Exception e)
        {

            OnRelayError?.Invoke($"Error: {e.Message}");
            return false;
        }
    }

    public void ResetRelay()
    {

        JoinCode = "";
        IsRelayReady = false;
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
    }
}
