using System.Net;
using System.Net.Sockets;
using UnityEngine;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;

public class NetworkTestUI : MonoBehaviour
{
    private const string Base32Alphabet = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";

    [Header("Network Settings")]
    [SerializeField] private ushort defaultPort = 7777;

    private ushort port = 7777;
    private string localIp = "127.0.0.1";
    private string hostRoomCode = "";
    private string inputRoomCode = "";
    private string statusMessage = "";
    private bool isConnecting = false;

    private GUIStyle boxStyle;
    private GUIStyle headerStyle;
    private GUIStyle labelStyle;
    private GUIStyle codeBadgeStyle;
    private GUIStyle statusStyle;
    private GUIStyle buttonStyle;
    private GUIStyle smallButtonStyle;
    private GUIStyle textFieldStyle;
    private bool stylesInitialized = false;

    private void Awake()
    {
        port = defaultPort;
        localIp = DetectLocalIPv4();
        hostRoomCode = IpToRoomCode(localIp);
        inputRoomCode = PlayerPrefs.GetString("LastRoomCode", hostRoomCode);
    }

    private void Start()
    {
        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientConnectedCallback += HandleClientConnected;
            NetworkManager.Singleton.OnClientDisconnectCallback += HandleClientDisconnected;
        }

        if (NetworkSessionData.ConnectionMode == NetworkConnectionMode.Host)
        {
            StartHostGame();
        }
        else if (NetworkSessionData.ConnectionMode == NetworkConnectionMode.Client)
        {
            if (!string.IsNullOrEmpty(NetworkSessionData.TargetRoomCode))
            {
                inputRoomCode = NetworkSessionData.TargetRoomCode;
            }
            StartClientGame();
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

    private void InitStyles()
    {
        if (stylesInitialized) return;

        boxStyle = new GUIStyle(GUI.skin.box)
        {
            padding = new RectOffset(16, 16, 14, 14)
        };

        headerStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 15,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        headerStyle.normal.textColor = new Color(1f, 0.85f, 0.3f);

        labelStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 12,
            wordWrap = true
        };
        labelStyle.normal.textColor = Color.white;

        codeBadgeStyle = new GUIStyle(GUI.skin.box)
        {
            fontSize = 17,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            fixedHeight = 34
        };
        codeBadgeStyle.normal.textColor = new Color(0.2f, 1f, 0.6f);

        statusStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 11,
            wordWrap = true,
            fontStyle = FontStyle.Italic
        };
        statusStyle.normal.textColor = new Color(0.4f, 1f, 0.4f);

        buttonStyle = new GUIStyle(GUI.skin.button)
        {
            fontSize = 12,
            fontStyle = FontStyle.Bold,
            fixedHeight = 32
        };

        smallButtonStyle = new GUIStyle(GUI.skin.button)
        {
            fontSize = 11,
            fixedHeight = 28
        };

        textFieldStyle = new GUIStyle(GUI.skin.textField)
        {
            fontSize = 15,
            fontStyle = FontStyle.Bold,
            fixedHeight = 30,
            alignment = TextAnchor.MiddleCenter
        };
        textFieldStyle.normal.textColor = new Color(1f, 0.95f, 0.5f);

        stylesInitialized = true;
    }

    private void OnGUI()
    {
        InitStyles();

        if (NetworkManager.Singleton == null)
            return;

        bool isRunning = NetworkManager.Singleton.IsServer || NetworkManager.Singleton.IsClient;

        if (isRunning)
        {
            DrawInGameHud();
        }
    }

    private void DrawLobbyPanel()
    {
        float panelWidth = 380f;
        float panelHeight = 325f;
        float x = 20f;
        float y = 20f;

        GUILayout.BeginArea(new Rect(x, y, panelWidth, panelHeight), boxStyle);

        GUILayout.Label("RUN OR DIE — 2 PLAYER LOBBY", headerStyle);
        GUILayout.Space(6);

        GUILayout.Label("LAPTOP 1: HOST (RUNNER — LUFFY)", labelStyle);

        GUILayout.BeginHorizontal();
        GUILayout.Box($"ROOM CODE:  {hostRoomCode}", codeBadgeStyle, GUILayout.ExpandWidth(true));
        if (GUILayout.Button("Copy Code", smallButtonStyle, GUILayout.Width(80)))
        {
            GUIUtility.systemCopyBuffer = hostRoomCode;
            statusMessage = $"Copied Room Code ({hostRoomCode}) to clipboard!";
        }
        GUILayout.EndHorizontal();

        GUILayout.Space(2);

        if (GUILayout.Button("START HOST (Play as Luffy)", buttonStyle))
        {
            StartHostGame();
        }

        GUILayout.Space(8);
        DrawHorizontalLine();
        GUILayout.Space(8);

        GUILayout.Label("LAPTOP 2: JOIN (SABOTEUR)", labelStyle);
        GUILayout.Label("Enter Room Code from Host Laptop:", labelStyle);

        GUILayout.BeginHorizontal();
        inputRoomCode = GUILayout.TextField(inputRoomCode.ToUpperInvariant(), textFieldStyle);
        if (GUILayout.Button("Paste Code", smallButtonStyle, GUILayout.Width(80)))
        {
            string clip = GUIUtility.systemCopyBuffer;
            if (!string.IsNullOrEmpty(clip))
            {
                inputRoomCode = clip.Trim().ToUpperInvariant();
            }
        }
        GUILayout.EndHorizontal();

        GUILayout.Space(4);

        GUI.enabled = !isConnecting;
        if (GUILayout.Button(isConnecting ? "Connecting to Host..." : "JOIN AS SABOTEUR", buttonStyle))
        {
            StartClientGame();
        }
        GUI.enabled = true;

        GUILayout.Space(6);

        if (!string.IsNullOrEmpty(statusMessage))
        {
            GUILayout.Label(statusMessage, statusStyle);
        }

        GUILayout.EndArea();
    }

    private void DrawInGameHud()
    {
        GUILayout.BeginArea(new Rect(20, 15, 450, 40));
        GUILayout.BeginHorizontal();

        if (NetworkManager.Singleton.IsHost)
        {
            int clientCount = NetworkManager.Singleton.ConnectedClientsIds.Count;
            string clientStatus = clientCount >= 2
                ? "<color=#00FF88>Saboteur Connected (2/2)</color>"
                : "<color=#FFAA00>Waiting for Saboteur (1/2)...</color>";

            GUILayout.Label($"<b>● HOST [RUNNER]</b> | ROOM CODE: <b>{hostRoomCode}</b> | {clientStatus}", labelStyle);
        }
        else if (NetworkManager.Singleton.IsClient)
        {
            string activeCode = string.IsNullOrEmpty(inputRoomCode) ? hostRoomCode : inputRoomCode;
            GUILayout.Label($"<b>● CLIENT [SABOTEUR]</b> | ROOM CODE: <b>{activeCode}</b> | Connected", labelStyle);
        }

        GUILayout.EndHorizontal();
        GUILayout.EndArea();
    }

    public void StartHostGame()
    {
        var transport = NetworkManager.Singleton.GetComponent<UnityTransport>();
        if (transport != null)
        {
            transport.SetConnectionData("127.0.0.1", port, "0.0.0.0");
        }

        bool success = NetworkManager.Singleton.StartHost();
        if (success)
        {
            statusMessage = $"Host started! Share Room Code: <b>{hostRoomCode}</b> with Player 2.";
        }
        else
        {
            statusMessage = "Failed to start Host! Check console for details.";
        }
    }

    public void StartClientGame(string code = null)
    {
        if (!string.IsNullOrEmpty(code))
        {
            inputRoomCode = code;
        }
        string targetCode = inputRoomCode.Trim();
        if (string.IsNullOrEmpty(targetCode))
        {
            statusMessage = "Please enter the Room Code from the host laptop!";
            return;
        }

        string targetIp = RoomCodeToIp(targetCode);
        if (string.IsNullOrEmpty(targetIp))
        {
            statusMessage = "Invalid Room Code! Please verify the code from the host laptop.";
            return;
        }

        PlayerPrefs.SetString("LastRoomCode", code);
        PlayerPrefs.Save();

        var transport = NetworkManager.Singleton.GetComponent<UnityTransport>();
        if (transport != null)
        {
            transport.SetConnectionData(targetIp, port);
        }

        isConnecting = true;
        statusMessage = $"Connecting to room {code}...";

        bool success = NetworkManager.Singleton.StartClient();
        if (!success)
        {
            isConnecting = false;
            statusMessage = $"Could not connect to room {code}.";
        }
    }

    private void HandleClientConnected(ulong clientId)
    {
        if (NetworkManager.Singleton.IsHost)
        {
            if (clientId != NetworkManager.Singleton.LocalClientId)
            {
                statusMessage = "Player 2 (Saboteur) joined successfully!";
            }
        }
        else
        {
            isConnecting = false;
            statusMessage = "Connected to room! You are the Saboteur.";
        }
    }

    private void HandleClientDisconnected(ulong clientId)
    {
        if (!NetworkManager.Singleton.IsHost)
        {
            isConnecting = false;
            statusMessage = "Disconnected from room. Make sure both laptops are on the same network.";
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else
        {
            statusMessage = $"Player {clientId} disconnected.";
        }
    }

    private void DrawHorizontalLine()
    {
        Rect rect = GUILayoutUtility.GetRect(GUIContent.none, GUIStyle.none, GUILayout.Height(1));
        if (Event.current.type == EventType.Repaint)
        {
            Color oldColor = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.2f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = oldColor;
        }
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
