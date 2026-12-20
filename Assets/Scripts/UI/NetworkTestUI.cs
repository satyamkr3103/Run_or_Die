using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using Unity.Netcode;
using TMPro;

public class NetworkTestUI : MonoBehaviour
{
    [Header("In-Game Connection HUD / Controls (Optional)")]
    [SerializeField] private GameObject inGameHudPanel;
    [SerializeField] private TMP_Text inGameStatusText;
    [SerializeField] private Button backButton;

    private string statusMessage = "";

    private void Awake()
    {
        if (backButton != null)
        {
            backButton.onClick.RemoveListener(OnBackButtonClicked);
            backButton.onClick.AddListener(OnBackButtonClicked);
        }
    }

    private async void Start()
    {

        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientConnectedCallback += HandleClientConnected;
            NetworkManager.Singleton.OnClientDisconnectCallback += HandleClientDisconnected;
        }

        if (RelayManager.Instance != null)
        {
            RelayManager.Instance.OnRelayError += HandleRelayError;
        }

        if (NetworkSessionData.ConnectionMode == NetworkConnectionMode.Host)
        {

            await StartHostGame();
        }
        else if (NetworkSessionData.ConnectionMode == NetworkConnectionMode.Client)
        {
            string joinCode = NetworkSessionData.TargetRoomCode;

            await StartClientGame(joinCode);
        }

        if (NetworkManager.Singleton == null || (!NetworkManager.Singleton.IsServer && !NetworkManager.Singleton.IsClient))
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    private void OnDestroy()
    {
        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientConnectedCallback -= HandleClientConnected;
            NetworkManager.Singleton.OnClientDisconnectCallback -= HandleClientDisconnected;
        }

        if (RelayManager.Instance != null)
        {
            RelayManager.Instance.OnRelayError -= HandleRelayError;
        }
    }

    private void Update()
    {
        UpdateInGameHudDisplay();
    }

    private void UpdateInGameHudDisplay()
    {
        if (NetworkManager.Singleton == null)
            return;

        bool isRunning = NetworkManager.Singleton.IsServer || NetworkManager.Singleton.IsClient;
        bool isPlaying = GameManager.Instance != null && GameManager.Instance.IsPlaying();

        if (inGameHudPanel != null)
        {
            if (inGameHudPanel.activeSelf != isPlaying)
            {
                inGameHudPanel.SetActive(isPlaying);
            }
        }

        if (inGameStatusText != null && isRunning)
        {
            string currentJoinCode = RelayManager.Instance != null ? RelayManager.Instance.JoinCode : "N/A";

            if (NetworkManager.Singleton.IsHost)
            {
                int clientCount = NetworkManager.Singleton.ConnectedClientsIds.Count;
                string clientStatus = clientCount >= 2
                    ? "<color=#00FF88>Saboteur Connected (2/2)</color>"
                    : "<color=#FFAA00>Waiting for Saboteur (1/2)...</color>";

                inGameStatusText.text = $"<b>● HOST [RUNNER]</b> | CODE: <b>{currentJoinCode}</b> | {clientStatus}";
            }
            else if (NetworkManager.Singleton.IsClient)
            {
                inGameStatusText.text = $"<b>● CLIENT [SABOTEUR]</b> | CODE: <b>{currentJoinCode}</b> | Connected";
            }
        }
    }

    public void OnBackButtonClicked()
    {

        if (NetworkManager.Singleton != null)
        {
            if (NetworkManager.Singleton.IsServer || NetworkManager.Singleton.IsClient)
            {
                NetworkManager.Singleton.Shutdown();
            }
            Destroy(NetworkManager.Singleton.gameObject);
        }

        if (RelayManager.Instance != null)
        {
            RelayManager.Instance.ResetRelay();
        }

        NetworkSessionData.Reset();

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Time.timeScale = 1.0f;

        SceneManager.LoadScene("MainMenu");
    }

    public async System.Threading.Tasks.Task StartHostGame()
    {
        if (RelayManager.Instance == null)
        {
            statusMessage = "RelayManager not found! Add it to the scene.";

            return;
        }

        statusMessage = "Creating relay session...";

        bool success = await RelayManager.Instance.StartHostWithRelay(2);
        if (success)
        {
            statusMessage = $"Host started! Share Join Code: {RelayManager.Instance.JoinCode}";
        }
        else
        {
            statusMessage = "Failed to start Host! Check console for details.";
        }

    }

    public async System.Threading.Tasks.Task StartClientGame(string joinCode)
    {
        if (RelayManager.Instance == null)
        {
            statusMessage = "RelayManager not found! Add it to the scene.";

            return;
        }

        if (string.IsNullOrWhiteSpace(joinCode))
        {
            statusMessage = "No join code provided!";

            return;
        }

        statusMessage = $"Joining relay with code {joinCode}...";

        bool success = await RelayManager.Instance.JoinWithRelay(joinCode);
        if (!success)
        {
            statusMessage = $"Could not join room with code: {joinCode}";

        }
    }

    private void HandleClientConnected(ulong clientId)
    {
        if (NetworkManager.Singleton == null) return;

        if (NetworkManager.Singleton.IsHost)
        {
            if (clientId != NetworkManager.Singleton.LocalClientId)
            {
                statusMessage = $"Player 2 (Saboteur, ClientId: {clientId}) joined successfully!";
            }
        }
        else
        {
            statusMessage = "Connected to room! You are the Saboteur.";
        }

    }

    private void HandleClientDisconnected(ulong clientId)
    {
        if (NetworkManager.Singleton == null) return;

        if (!NetworkManager.Singleton.IsHost)
        {
            statusMessage = "Disconnected from host/relay.";
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else
        {
            statusMessage = $"Player {clientId} disconnected.";
        }

    }

    private void HandleRelayError(string errorMessage)
    {
        statusMessage = errorMessage;

    }
}
