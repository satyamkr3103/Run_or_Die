using UnityEngine;
using Unity.Netcode;

public enum WaterRescueState
{
    None,
    Falling,
    Drowning,
    Contest,
    RunnerWinning,
    SaboteurWinning,
    LaboonRescue,
    ReturningToGame,
    Complete
}

[System.Serializable]
public struct WaterFallData : INetworkSerializable
{
    public Vector3 fallPosition;
    public float fallTime;
    public float savedRemainingTime;
    public Vector3 runnerSpawnPosition;
    public Vector3 nearestSafeGround;
    public ulong runnerNetworkObjectId;

    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        serializer.SerializeValue(ref fallPosition);
        serializer.SerializeValue(ref fallTime);
        serializer.SerializeValue(ref savedRemainingTime);
        serializer.SerializeValue(ref runnerSpawnPosition);
        serializer.SerializeValue(ref nearestSafeGround);
        serializer.SerializeValue(ref runnerNetworkObjectId);
    }
}
