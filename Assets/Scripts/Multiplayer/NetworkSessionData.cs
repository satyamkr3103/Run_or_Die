using UnityEngine;

public enum NetworkRoleChoice
{
    None,
    RunnerHost,
    SaboteurClient
}

public enum NetworkConnectionMode
{
    Host,
    Client
}

public static class NetworkSessionData
{
    public static NetworkRoleChoice SelectedRole = NetworkRoleChoice.None;
    public static NetworkConnectionMode ConnectionMode = NetworkConnectionMode.Host;
    public static string TargetRoomCode = "";
    public static string TargetIp = "127.0.0.1";
    public static ushort TargetPort = 7777;

    public static void Reset()
    {
        SelectedRole = NetworkRoleChoice.None;
        ConnectionMode = NetworkConnectionMode.Host;
        TargetRoomCode = "";
        TargetIp = "127.0.0.1";
        TargetPort = 7777;
    }
}
