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
    public static string TargetIp = "";
    public static ushort TargetPort = 7777;

    public static void Reset()
    {
        SelectedRole = NetworkRoleChoice.None;
        ConnectionMode = NetworkConnectionMode.Host;
        TargetRoomCode = "";
        TargetIp = "";
        TargetPort = 7777;
    }
}
