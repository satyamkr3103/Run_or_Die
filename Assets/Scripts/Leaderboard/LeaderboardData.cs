using System;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

[Serializable]
public class LeaderboardEntryData
{
    public int Rank;
    public string PlayerId;
    public string PlayerName;
    public long Score;
    public string FormattedScore;
    public PlayerRole Role;
    public string ExtraInfo;
    public string Timestamp;
    public string MatchId;

    public LeaderboardEntryData()
    {
        Rank = 0;
        PlayerId = "";
        PlayerName = "Unknown";
        Score = 100;
        FormattedScore = LeaderboardConstants.FormatBerries(100);
        Role = PlayerRole.Unknown;
        ExtraInfo = "";
        Timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
        MatchId = "";
    }

    public LeaderboardEntryData(int rank, string playerId, string playerName, long score, PlayerRole role, string extraInfo = "", string timestamp = "", string matchId = "")
    {
        Rank = rank;
        PlayerId = playerId ?? "";
        PlayerName = string.IsNullOrWhiteSpace(playerName) ? "Player" : playerName;
        Score = LeaderboardConstants.ClampScore(score);
        FormattedScore = LeaderboardConstants.FormatBerries(Score);
        Role = role;
        ExtraInfo = extraInfo ?? "";
        Timestamp = string.IsNullOrWhiteSpace(timestamp) ? DateTime.Now.ToString("yyyy-MM-dd HH:mm") : timestamp;
        MatchId = matchId ?? "";
    }
}

[Serializable]
public class LocalLeaderboardStorage
{
    public System.Collections.Generic.List<LeaderboardEntryData> overall = new();
    public System.Collections.Generic.List<LeaderboardEntryData> topRunner = new();
    public System.Collections.Generic.List<LeaderboardEntryData> topSaboteur = new();
}

[Serializable]
public struct NetworkPlayerStats : INetworkSerializable, IEquatable<NetworkPlayerStats>
{
    public FixedString64Bytes PlayerName;
    public FixedString64Bytes PlayerId;
    public PlayerRole Role;
    public ulong ClientId;
    public bool IsWinner;
    public long FinalScore;

    public int WaterFalls;
    public int SuccessfulWaterRescues;
    public int AbilityHitsReceived;
    public int Deaths;
    public float FinishTime;
    public float TimeSurvived;
    public float DistanceTraveled;
    public int CheckpointsReached;
    public bool FinishedLevel;

    public int SuccessfulAbilityHits;
    public int FallsCaused;
    public int TrapsTriggered;
    public int SpikeHits;
    public int BombHits;
    public int PushHits;
    public int BoulderHits;
    public float TimeToDefeatRunner;

    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        serializer.SerializeValue(ref PlayerName);
        serializer.SerializeValue(ref PlayerId);
        serializer.SerializeValue(ref Role);
        serializer.SerializeValue(ref ClientId);
        serializer.SerializeValue(ref IsWinner);
        serializer.SerializeValue(ref FinalScore);

        serializer.SerializeValue(ref WaterFalls);
        serializer.SerializeValue(ref SuccessfulWaterRescues);
        serializer.SerializeValue(ref AbilityHitsReceived);
        serializer.SerializeValue(ref Deaths);
        serializer.SerializeValue(ref FinishTime);
        serializer.SerializeValue(ref TimeSurvived);
        serializer.SerializeValue(ref DistanceTraveled);
        serializer.SerializeValue(ref CheckpointsReached);
        serializer.SerializeValue(ref FinishedLevel);

        serializer.SerializeValue(ref SuccessfulAbilityHits);
        serializer.SerializeValue(ref FallsCaused);
        serializer.SerializeValue(ref TrapsTriggered);
        serializer.SerializeValue(ref SpikeHits);
        serializer.SerializeValue(ref BombHits);
        serializer.SerializeValue(ref PushHits);
        serializer.SerializeValue(ref BoulderHits);
        serializer.SerializeValue(ref TimeToDefeatRunner);
    }

    public bool Equals(NetworkPlayerStats other)
    {
        return PlayerName.Equals(other.PlayerName) &&
               PlayerId.Equals(other.PlayerId) &&
               Role == other.Role &&
               ClientId == other.ClientId &&
               IsWinner == other.IsWinner &&
               FinalScore == other.FinalScore &&
               WaterFalls == other.WaterFalls &&
               SuccessfulWaterRescues == other.SuccessfulWaterRescues &&
               AbilityHitsReceived == other.AbilityHitsReceived &&
               Deaths == other.Deaths &&
               Mathf.Approximately(FinishTime, other.FinishTime) &&
               Mathf.Approximately(TimeSurvived, other.TimeSurvived) &&
               Mathf.Approximately(DistanceTraveled, other.DistanceTraveled) &&
               CheckpointsReached == other.CheckpointsReached &&
               FinishedLevel == other.FinishedLevel &&
               SuccessfulAbilityHits == other.SuccessfulAbilityHits &&
               FallsCaused == other.FallsCaused &&
               TrapsTriggered == other.TrapsTriggered &&
               SpikeHits == other.SpikeHits &&
               BombHits == other.BombHits &&
               PushHits == other.PushHits &&
               BoulderHits == other.BoulderHits &&
               Mathf.Approximately(TimeToDefeatRunner, other.TimeToDefeatRunner);
    }
}

[Serializable]
public struct NetworkMatchResult : INetworkSerializable, IEquatable<NetworkMatchResult>
{
    public FixedString64Bytes MatchId;
    public float MatchDuration;
    public GameManager.GameState Outcome;
    public PlayerRole WinnerRole;
    public NetworkPlayerStats RunnerStats;
    public NetworkPlayerStats SaboteurStats;

    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        serializer.SerializeValue(ref MatchId);
        serializer.SerializeValue(ref MatchDuration);
        serializer.SerializeValue(ref Outcome);
        serializer.SerializeValue(ref WinnerRole);
        serializer.SerializeValue(ref RunnerStats);
        serializer.SerializeValue(ref SaboteurStats);
    }

    public bool Equals(NetworkMatchResult other)
    {
        return MatchId.Equals(other.MatchId) &&
               Mathf.Approximately(MatchDuration, other.MatchDuration) &&
               Outcome == other.Outcome &&
               WinnerRole == other.WinnerRole &&
               RunnerStats.Equals(other.RunnerStats) &&
               SaboteurStats.Equals(other.SaboteurStats);
    }
}
