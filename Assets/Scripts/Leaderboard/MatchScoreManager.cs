using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

[DisallowMultipleComponent]
public class MatchScoreManager : NetworkBehaviour
{
    public static MatchScoreManager Instance { get; private set; }

    [Header("Runner Scoring Weights (Berries)")]
    [SerializeField] private long runnerBaseScore = 500L;
    [SerializeField] private long runnerFinishBonus = 2500L;
    [SerializeField] private long runnerMaxSpeedBonus = 3000L;
    [SerializeField] private long runnerSurvivalPerSecond = 10L;
    [SerializeField] private long runnerWaterRescueBonus = 400L;
    [SerializeField] private long runnerWaterFallPenalty = 300L;
    [SerializeField] private long runnerAbilityHitPenalty = 150L;

    [Header("Saboteur Scoring Weights (Berries)")]
    [SerializeField] private long saboteurBaseScore = 500L;
    [SerializeField] private long saboteurVictoryBonus = 3000L;
    [SerializeField] private long saboteurBoulderHitBonus = 350L;
    [SerializeField] private long saboteurBombHitBonus = 400L;
    [SerializeField] private long saboteurSpikeHitBonus = 300L;
    [SerializeField] private long saboteurPushBlastHitBonus = 250L;
    [SerializeField] private long saboteurWaterFallBonus = 450L;
    [SerializeField] private long saboteurFastEliminationMaxBonus = 2000L;

    [Header("Auto Submit on Match End")]
    [SerializeField] private bool autoSubmitToLeaderboard = true;

    private NetworkPlayerStats runnerStats;
    private NetworkPlayerStats saboteurStats;

    private bool matchInProgress = false;
    private bool matchFinished = false;
    private bool hasSubmittedResult = false;
    private string currentMatchId = "";
    private float matchStartTime = 0f;
    private float totalMatchDuration = 0f;

    private NetworkMatchResult lastMatchResult;
    private bool hasValidMatchResult = false;

    public bool IsMatchInProgress => matchInProgress;
    public bool IsMatchFinished => matchFinished;
    public NetworkMatchResult LastMatchResult => lastMatchResult;
    public bool HasValidMatchResult => hasValidMatchResult;
    public bool HasSubmittedResult => hasSubmittedResult;
    public string CurrentMatchId => currentMatchId;

    public event Action<NetworkMatchResult> OnMatchResultCalculated;
    public event Action<string> OnSubmissionStatusChanged;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        if (string.IsNullOrWhiteSpace(currentMatchId))
        {
            currentMatchId = Guid.NewGuid().ToString("N")[..12];
        }
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (IsServer)
        {
            ResetMatchStatistics();
        }
    }

    public override void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }

        base.OnDestroy();
    }

    public void ResetMatchStatistics()
    {
        if (!IsServer) return;

        currentMatchId = Guid.NewGuid().ToString("N")[..12];
        matchInProgress = true;
        matchFinished = false;
        hasSubmittedResult = false;
        matchStartTime = Time.time;
        totalMatchDuration = 0f;

        runnerStats = new NetworkPlayerStats
        {
            Role = PlayerRole.Runner,
            FinalScore = LeaderboardConstants.MIN_SCORE
        };

        saboteurStats = new NetworkPlayerStats
        {
            Role = PlayerRole.Saboteur,
            FinalScore = LeaderboardConstants.MIN_SCORE
        };

    }

    public void RegisterRunnerWaterFall()
    {
        if (!IsServer || matchFinished) return;

        runnerStats.WaterFalls++;
        saboteurStats.FallsCaused++;

    }

    public void RegisterSuccessfulRescue()
    {
        if (!IsServer || matchFinished) return;

        runnerStats.SuccessfulWaterRescues++;

    }

    public void RegisterBoulderHit()
    {
        if (!IsServer || matchFinished) return;

        runnerStats.AbilityHitsReceived++;
        saboteurStats.SuccessfulAbilityHits++;
        saboteurStats.BoulderHits++;

    }

    public void RegisterBombHit()
    {
        if (!IsServer || matchFinished) return;

        runnerStats.AbilityHitsReceived++;
        saboteurStats.SuccessfulAbilityHits++;
        saboteurStats.BombHits++;
        saboteurStats.TrapsTriggered++;

    }

    public void RegisterSpikeHit()
    {
        if (!IsServer || matchFinished) return;

        runnerStats.AbilityHitsReceived++;
        saboteurStats.SuccessfulAbilityHits++;
        saboteurStats.SpikeHits++;
        saboteurStats.TrapsTriggered++;

    }

    public void RegisterPushBlastHit()
    {
        if (!IsServer || matchFinished) return;

        runnerStats.AbilityHitsReceived++;
        saboteurStats.SuccessfulAbilityHits++;
        saboteurStats.PushHits++;

    }

    public void RegisterCheckpointReached(int checkpointIndex)
    {
        if (!IsServer || matchFinished) return;

        if (checkpointIndex > runnerStats.CheckpointsReached)
        {
            runnerStats.CheckpointsReached = checkpointIndex;

        }
    }

    public void RegisterRunnerFinished(float finishTime)
    {
        if (!IsServer || matchFinished) return;

        runnerStats.FinishedLevel = true;
        runnerStats.FinishTime = finishTime;

    }

    public void RegisterMatchOutcome(bool runnerWon)
    {
        if (!IsServer || matchFinished) return;

        matchFinished = true;
        matchInProgress = false;

        float gameTimeDuration = 0f;
        GameTimer timer = FindFirstObjectByType<GameTimer>();
        if (timer != null)
        {
            gameTimeDuration = 180f - timer.GetRemainingTime();
        }
        else
        {
            gameTimeDuration = Time.time - matchStartTime;
        }

        totalMatchDuration = Mathf.Max(gameTimeDuration, 1.0f);

        runnerStats.IsWinner = runnerWon;
        saboteurStats.IsWinner = !runnerWon;

        runnerStats.TimeSurvived = runnerWon ? totalMatchDuration : Mathf.Max(totalMatchDuration - 0.5f, 0f);
        if (runnerWon && runnerStats.FinishTime <= 0f)
        {
            runnerStats.FinishTime = totalMatchDuration;
            runnerStats.FinishedLevel = true;
        }

        if (!runnerWon)
        {
            runnerStats.Deaths = 1;
            saboteurStats.TimeToDefeatRunner = totalMatchDuration;
        }

        if (string.IsNullOrWhiteSpace(currentMatchId))
        {
            currentMatchId = Guid.NewGuid().ToString("N")[..12];
        }

        string resolvedRunnerName = "";
        string resolvedRunnerId = "";
        string resolvedSaboteurName = "";
        string resolvedSaboteurId = "";

        NetworkPlayerRole[] allRoles = FindObjectsByType<NetworkPlayerRole>(FindObjectsSortMode.None);
        foreach (var role in allRoles)
        {
            if (role != null)
            {
                if (role.IsRunner())
                {
                    if (!string.IsNullOrWhiteSpace(role.PlayerName.Value.ToString()))
                        resolvedRunnerName = role.PlayerName.Value.ToString();
                    if (!string.IsNullOrWhiteSpace(role.PlayerId.Value.ToString()))
                        resolvedRunnerId = role.PlayerId.Value.ToString();
                }
                else if (role.IsSaboteur())
                {
                    if (!string.IsNullOrWhiteSpace(role.PlayerName.Value.ToString()))
                        resolvedSaboteurName = role.PlayerName.Value.ToString();
                    if (!string.IsNullOrWhiteSpace(role.PlayerId.Value.ToString()))
                        resolvedSaboteurId = role.PlayerId.Value.ToString();
                }
            }
        }

        if (string.IsNullOrWhiteSpace(resolvedRunnerName) && PlayerNameManager.Instance != null)
        {
            resolvedRunnerName = PlayerNameManager.Instance.GetRunnerName();
            resolvedRunnerId = PlayerNameManager.Instance.GetRunnerPlayerId();
        }

        if (string.IsNullOrWhiteSpace(resolvedSaboteurName) && PlayerNameManager.Instance != null)
        {
            resolvedSaboteurName = PlayerNameManager.Instance.GetSaboteurName();
            resolvedSaboteurId = PlayerNameManager.Instance.GetSaboteurPlayerId();
        }

        runnerStats.PlayerName = !string.IsNullOrWhiteSpace(resolvedRunnerName) ? resolvedRunnerName : PlayerNameManager.DEFAULT_RUNNER_NAME;
        runnerStats.PlayerId = !string.IsNullOrWhiteSpace(resolvedRunnerId) ? resolvedRunnerId : "runner_" + Guid.NewGuid().ToString("N")[..6];

        saboteurStats.PlayerName = !string.IsNullOrWhiteSpace(resolvedSaboteurName) ? resolvedSaboteurName : PlayerNameManager.DEFAULT_SABOTEUR_NAME;
        saboteurStats.PlayerId = !string.IsNullOrWhiteSpace(resolvedSaboteurId) ? resolvedSaboteurId : "saboteur_" + Guid.NewGuid().ToString("N")[..6];

        runnerStats.FinalScore = CalculateRunnerScore(runnerStats, totalMatchDuration);
        saboteurStats.FinalScore = CalculateSaboteurScore(saboteurStats, totalMatchDuration);

        NetworkMatchResult result = new NetworkMatchResult
        {
            MatchId = currentMatchId,
            MatchDuration = totalMatchDuration,
            Outcome = runnerWon ? GameManager.GameState.RunnerWon : GameManager.GameState.SaboteurWon,
            WinnerRole = runnerWon ? PlayerRole.Runner : PlayerRole.Saboteur,
            RunnerStats = runnerStats,
            SaboteurStats = saboteurStats
        };

        lastMatchResult = result;
        hasValidMatchResult = true;

        NotifyMatchResultRpc(result);
    }

    public long CalculateRunnerScore(NetworkPlayerStats stats, float matchDuration)
    {
        long score = runnerBaseScore;

        if (stats.FinishedLevel || stats.IsWinner)
        {
            score += runnerFinishBonus;

            float maxExpectedTime = 180f;
            float timeRatio = Mathf.Clamp01((maxExpectedTime - matchDuration) / maxExpectedTime);
            long speedBonus = (long)(runnerMaxSpeedBonus * timeRatio);
            score += speedBonus;
        }

        score += (long)(stats.TimeSurvived * runnerSurvivalPerSecond);

        score += stats.SuccessfulWaterRescues * runnerWaterRescueBonus;

        score += stats.CheckpointsReached * 200L;

        score -= stats.WaterFalls * runnerWaterFallPenalty;
        score -= stats.AbilityHitsReceived * runnerAbilityHitPenalty;

        return LeaderboardConstants.ClampScore(score);
    }

    public long CalculateSaboteurScore(NetworkPlayerStats stats, float matchDuration)
    {
        long score = saboteurBaseScore;

        if (stats.IsWinner)
        {
            score += saboteurVictoryBonus;

            float maxExpectedTime = 180f;
            float speedRatio = Mathf.Clamp01((maxExpectedTime - matchDuration) / maxExpectedTime);
            long fastBonus = (long)(saboteurFastEliminationMaxBonus * speedRatio);
            score += fastBonus;
        }

        score += stats.BoulderHits * saboteurBoulderHitBonus;
        score += stats.BombHits * saboteurBombHitBonus;
        score += stats.SpikeHits * saboteurSpikeHitsBonus;
        score += stats.PushHits * saboteurPushBlastHitBonus;

        score += stats.FallsCaused * saboteurWaterFallBonus;

        return LeaderboardConstants.ClampScore(score);
    }

    private long saboteurSpikeHitsBonus => saboteurSpikeHitBonus;

    [Rpc(SendTo.Everyone)]
    private void NotifyMatchResultRpc(NetworkMatchResult result)
    {
        lastMatchResult = result;
        hasValidMatchResult = true;

        if (autoSubmitToLeaderboard && LeaderboardService.Instance != null)
        {
            LeaderboardService.Instance.RecordMatchResult(result);
            hasSubmittedResult = true;
        }

        OnMatchResultCalculated?.Invoke(result);
        OnSubmissionStatusChanged?.Invoke("<color=#00FF88>Score saved to local leaderboard!</color>");
    }

    public void RetryLeaderboardSubmission()
    {
        if (hasValidMatchResult && LeaderboardService.Instance != null)
        {
            LeaderboardService.Instance.RecordMatchResult(lastMatchResult);
            OnSubmissionStatusChanged?.Invoke("<color=#00FF88>Score saved to local leaderboard!</color>");
        }
    }

    public PlayerRole DetermineLocalRole()
    {
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.LocalClient != null && NetworkManager.Singleton.LocalClient.PlayerObject != null)
        {
            NetworkPlayerRole role = NetworkManager.Singleton.LocalClient.PlayerObject.GetComponent<NetworkPlayerRole>();
            if (role != null) return role.Role.Value;
        }

        if (NetworkSessionData.SelectedRole == NetworkRoleChoice.SaboteurClient)
        {
            return NetworkSessionData.ConnectionMode == NetworkConnectionMode.Client ? PlayerRole.Saboteur : PlayerRole.Saboteur;
        }

        return IsServer ? PlayerRole.Runner : PlayerRole.Saboteur;
    }
}
