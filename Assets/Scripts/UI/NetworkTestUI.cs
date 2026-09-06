using System.Net;
using System.Net.Sockets;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using TMPro;

public class NetworkTestUI : MonoBehaviour
{
    private const string Base32Alphabet = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";

    [Header("Network Settings")]
    [SerializeField] private ushort defaultPort = 7777;

    [Header("In-Game Connection HUD / Controls (Optional)")]
    [SerializeField] private GameObject inGameHudPanel;
    [SerializeField] private TMP_Text inGameStatusText;
    [SerializeField] private Button backButton;

    private ushort port = 7777;
    private string localIp = "127.0.0.1";
    private string hostRoomCode = "";
    private string statusMessage = "";

    private void Awake()
    {
        port = defaultPort;
        localIp = DetectLocalIPv4();
        hostRoomCode = IpToRoomCode(localIp);

        if (backButton != null)
        {
            backButton.onClick.RemoveListener(OnBackButtonClicked);
            backButton.onClick.AddListener(OnBackButtonClicked);
        }
    }

    private void Start()
    {
        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientConnectedCallback += HandleClientConnected;
            NetworkManager.Singleton.OnClientDisconnectCallback += HandleClientDisconnected;
        }

        // Auto-connect / host based on selection from MainMenu
        if (NetworkSessionData.ConnectionMode == NetworkConnectionMode.Host)
        {
            StartHostGame();
        }
        else if (NetworkSessionData.ConnectionMode == NetworkConnectionMode.Client)
        {
            string targetIp = !string.IsNullOrEmpty(NetworkSessionData.TargetIp) ? NetworkSessionData.TargetIp : "127.0.0.1";
            StartClientGame(targetIp);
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
            if (NetworkManager.Singleton.IsHost)
            {
                int clientCount = NetworkManager.Singleton.ConnectedClientsIds.Count;
                string clientStatus = clientCount >= 2
                    ? "<color=#00FF88>Saboteur Connected (2/2)</color>"
                    : "<color=#FFAA00>Waiting for Saboteur (1/2)...</color>";

                inGameStatusText.text = $"<b>● HOST [RUNNER]</b> | ROOM CODE: <b>{hostRoomCode}</b> | {clientStatus}";
            }
            else if (NetworkManager.Singleton.IsClient)
            {
                string activeCode = !string.IsNullOrEmpty(NetworkSessionData.TargetRoomCode) ? NetworkSessionData.TargetRoomCode : hostRoomCode;
                inGameStatusText.text = $"<b>● CLIENT [SABOTEUR]</b> | ROOM CODE: <b>{activeCode}</b> | Connected";
            }
        }
    }

    public void OnBackButtonClicked()
    {
        if (NetworkManager.Singleton != null && (NetworkManager.Singleton.IsServer || NetworkManager.Singleton.IsClient))
        {
            NetworkManager.Singleton.Shutdown();
        }

        SceneManager.LoadScene("MainMenu");
    }

    public void StartHostGame()
    {
        if (NetworkManager.Singleton == null)
            return;

        var transport = NetworkManager.Singleton.GetComponent<UnityTransport>();
        if (transport != null)
        {
            transport.SetConnectionData("127.0.0.1", port, "0.0.0.0");
        }

        bool success = NetworkManager.Singleton.StartHost();
        if (success)
        {
            statusMessage = $"Host started! Share Room Code: {hostRoomCode} with Player 2.";
        }
        else
        {
            statusMessage = "Failed to start Host! Check console for details.";
        }

        Debug.Log($"[NetworkTestUI] {statusMessage}");
    }

    public void StartClientGame(string ipOrCode = null)
    {
        if (NetworkManager.Singleton == null)
            return;

        string targetIp = "127.0.0.1";
        if (!string.IsNullOrEmpty(ipOrCode))
        {
            if (IPAddress.TryParse(ipOrCode, out _))
            {
                targetIp = ipOrCode;
            }
            else
            {
                string converted = RoomCodeToIp(ipOrCode);
                if (!string.IsNullOrEmpty(converted)) targetIp = converted;
            }
        }
        else if (!string.IsNullOrEmpty(NetworkSessionData.TargetIp))
        {
            targetIp = NetworkSessionData.TargetIp;
        }

        var transport = NetworkManager.Singleton.GetComponent<UnityTransport>();
        if (transport != null)
        {
            transport.SetConnectionData(targetIp, port);
        }

        statusMessage = $"Connecting to room {NetworkSessionData.TargetRoomCode}...";
        Debug.Log($"[NetworkTestUI] {statusMessage}");

        bool success = NetworkManager.Singleton.StartClient();
        if (!success)
        {
            statusMessage = $"Could not connect to host ({targetIp}).";
            Debug.LogWarning($"[NetworkTestUI] {statusMessage}");
        }
    }

    private void HandleClientConnected(ulong clientId)
    {
        if (NetworkManager.Singleton == null) return;

        if (NetworkManager.Singleton.IsHost)
        {
            if (clientId != NetworkManager.Singleton.LocalClientId)
            {
                statusMessage = "Player 2 (Saboteur) joined successfully!";
            }
        }
        else
        {
            statusMessage = "Connected to room! You are the Saboteur.";
        }

        Debug.Log($"[NetworkTestUI] {statusMessage}");
    }

    private void HandleClientDisconnected(ulong clientId)
    {
        if (NetworkManager.Singleton == null) return;

        if (!NetworkManager.Singleton.IsHost)
        {
            statusMessage = "Disconnected from room. Make sure both laptops are on the same network.";
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else
        {
            statusMessage = $"Player {clientId} disconnected.";
        }

        Debug.Log($"[NetworkTestUI] {statusMessage}");
    }

    public static string IpToRoomCode(string ipAddress)
    {
        if (!IPAddress.TryParse(ipAddress, out IPAddress ip) || ip.AddressFamily != AddressFamily.InterNetwork)
            return "LOCAL01";

        byte[] bytes = ip.GetAddressBytes();
        uint value = ((uint)bytes[0] << 24) | ((uint)bytes[1] << 16) | ((uint)bytes[2] << 8) | bytes[3];

        char[] chars = new char[7];
        for (int i = 6; i >= 0; i--)
        {
            chars[i] = Base32Alphabet[(int)(value & 0x1F)];
            value >>= 5;
        }

        return $"{new string(chars, 0, 3)}-{new string(chars, 3, 4)}";
    }

    public static string RoomCodeToIp(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return null;

        string cleaned = code.Replace("-", "").Replace(" ", "").Trim().ToUpperInvariant();

        if (cleaned == "LOCAL" || cleaned == "LOCALHOST" || cleaned == "LOCAL01")
            return "127.0.0.1";

        if (IPAddress.TryParse(code.Trim(), out IPAddress directIp) && directIp.AddressFamily == AddressFamily.InterNetwork)
            return directIp.ToString();

        if (cleaned.Length != 7)
            return null;

        uint value = 0;
        for (int i = 0; i < 7; i++)
        {
            int index = Base32Alphabet.IndexOf(cleaned[i]);
            if (index < 0) return null;
            value = (value << 5) | (uint)index;
        }

        byte b0 = (byte)((value >> 24) & 0xFF);
        byte b1 = (byte)((value >> 16) & 0xFF);
        byte b2 = (byte)((value >> 8) & 0xFF);
        byte b3 = (byte)(value & 0xFF);

        return $"{b0}.{b1}.{b2}.{b3}";
    }

    public static string DetectLocalIPv4()
    {
        try
        {
            using (Socket socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, 0))
            {
                socket.Connect("8.8.8.8", 65530);
                if (socket.LocalEndPoint is IPEndPoint endPoint)
                {
                    return endPoint.Address.ToString();
                }
            }
        }
        catch
        {
            try
            {
                foreach (IPAddress ip in Dns.GetHostEntry(Dns.GetHostName()).AddressList)
                {
                    if (ip.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip))
                    {
                        return ip.ToString();
                    }
                }
            }
            catch
            {
            }
        }

        return "127.0.0.1";
    }
}
