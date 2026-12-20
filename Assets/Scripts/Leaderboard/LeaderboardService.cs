using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

public class LeaderboardService : MonoBehaviour
{
    private const string STORAGE_KEY = "LocalLeaderboardData_v2";
    private const int MAX_STORED_ENTRIES = 50;

    private static LeaderboardService instance;

    public static LeaderboardService Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindFirstObjectByType<LeaderboardService>();
                if (instance == null)
                {
                    GameObject go = new GameObject("[LeaderboardService]");
                    instance = go.AddComponent<LeaderboardService>();
                    DontDestroyOnLoad(go);
                }
            }
            return instance;
        }
        private set => instance = value;
    }

    private LocalLeaderboardStorage storage = new();
    private readonly HashSet<string> processedMatchIds = new();
    private bool isLoaded = false;

    private void Awake()
    {
        if (instance == null)
        {
            instance = this;
            DontDestroyOnLoad(gameObject);
            LoadStorage();
        }
        else if (instance != this)
        {
            Destroy(gameObject);
        }
    }

    private void Start()
    {
        if (!isLoaded)
        {
            LoadStorage();
        }
    }

    public void LoadStorage()
    {
        try
        {
            if (PlayerPrefs.HasKey("LocalLeaderboardData_v1"))
            {
                PlayerPrefs.DeleteKey("LocalLeaderboardData_v1");
            }

            if (PlayerPrefs.HasKey(STORAGE_KEY))
            {
                string json = PlayerPrefs.GetString(STORAGE_KEY);
                if (!string.IsNullOrWhiteSpace(json))
                {
                    storage = JsonUtility.FromJson<LocalLeaderboardStorage>(json) ?? new LocalLeaderboardStorage();
                }
                else
                {
                    storage = new LocalLeaderboardStorage();
                }
            }
            else
            {
                storage = new LocalLeaderboardStorage();
            }
        }
        catch (Exception)
        {

            storage = new LocalLeaderboardStorage();
        }

        ValidateStorageStructure();
        DeduplicateStorage();
        SaveStorage();
        isLoaded = true;
    }

    private void ValidateStorageStructure()
    {
        if (storage == null) storage = new LocalLeaderboardStorage();
        if (storage.overall == null) storage.overall = new List<LeaderboardEntryData>();
        if (storage.topRunner == null) storage.topRunner = new List<LeaderboardEntryData>();
        if (storage.topSaboteur == null) storage.topSaboteur = new List<LeaderboardEntryData>();
    }

    private void DeduplicateStorage()
    {
        DeduplicateList(storage.overall);
        DeduplicateList(storage.topRunner);
        DeduplicateList(storage.topSaboteur);
        ReindexAllCategories();
    }

    private void DeduplicateList(List<LeaderboardEntryData> list)
    {
        if (list == null || list.Count <= 1) return;

        var unique = new List<LeaderboardEntryData>();
        foreach (var entry in list)
        {
            if (entry == null) continue;

            bool isDuplicate = unique.Any(u =>
                (!string.IsNullOrEmpty(u.MatchId) && !string.IsNullOrEmpty(entry.MatchId) && u.MatchId == entry.MatchId && u.Role == entry.Role) ||
                (u.PlayerName == entry.PlayerName && u.Score == entry.Score && u.Role == entry.Role && u.Timestamp == entry.Timestamp));

            if (!isDuplicate)
            {
                unique.Add(entry);
                if (!string.IsNullOrEmpty(entry.MatchId))
                {
                    processedMatchIds.Add(entry.MatchId);
                }
            }
        }

        list.Clear();
        list.AddRange(unique);
    }

    public void SaveStorage()
    {
        try
        {
            ValidateStorageStructure();
            ReindexAllCategories();
            string json = JsonUtility.ToJson(storage, true);
            PlayerPrefs.SetString(STORAGE_KEY, json);
            PlayerPrefs.Save();

        }
        catch (Exception)
        {

        }
    }

    public void RecordMatchResult(NetworkMatchResult result)
    {
        if (!isLoaded) LoadStorage();
        ValidateStorageStructure();

        string matchId = result.MatchId.ToString();
        if (string.IsNullOrWhiteSpace(matchId))
        {
            matchId = "match_" + Guid.NewGuid().ToString("N")[..8];
        }

        if (processedMatchIds.Contains(matchId))
        {

            return;
        }

        if (storage.overall.Any(e => !string.IsNullOrEmpty(e.MatchId) && e.MatchId == matchId))
        {
            processedMatchIds.Add(matchId);

            return;
        }

        processedMatchIds.Add(matchId);
        string timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm");

        string runnerName = result.RunnerStats.PlayerName.ToString();
        if (string.IsNullOrWhiteSpace(runnerName))
        {
            runnerName = PlayerNameManager.DEFAULT_RUNNER_NAME;
        }
        long runnerScore = result.RunnerStats.FinalScore;
        string runnerExtra = result.RunnerStats.FinishedLevel
            ? $"Escaped ({result.RunnerStats.FinishTime:F1}s)"
            : $"Survived {result.RunnerStats.TimeSurvived:F1}s";

        AddScoreInternal(runnerName, runnerScore, PlayerRole.Runner, runnerExtra, timestamp, matchId);

        string saboteurName = result.SaboteurStats.PlayerName.ToString();
        if (string.IsNullOrWhiteSpace(saboteurName))
        {
            saboteurName = PlayerNameManager.DEFAULT_SABOTEUR_NAME;
        }
        long saboteurScore = result.SaboteurStats.FinalScore;
        string saboteurExtra = result.SaboteurStats.IsWinner
            ? $"Eliminated in {result.SaboteurStats.TimeToDefeatRunner:F1}s"
            : $"{result.SaboteurStats.SuccessfulAbilityHits} Hits";

        AddScoreInternal(saboteurName, saboteurScore, PlayerRole.Saboteur, saboteurExtra, timestamp, matchId);

        SaveStorage();

    }

    public void AddScore(string playerName, long score, PlayerRole role, string extraInfo = "")
    {
        if (!isLoaded) LoadStorage();
        AddScoreInternal(playerName, score, role, extraInfo, DateTime.Now.ToString("yyyy-MM-dd HH:mm"), "custom_" + Guid.NewGuid().ToString("N")[..8]);
        SaveStorage();
    }

    private void AddScoreInternal(string playerName, long score, PlayerRole role, string extraInfo, string timestamp, string matchId)
    {
        ValidateStorageStructure();

        if (string.IsNullOrWhiteSpace(playerName))
        {
            playerName = PlayerNameManager.Instance != null ? PlayerNameManager.Instance.GetLocalPlayerName() : "Player";
        }
        long clampedScore = LeaderboardConstants.ClampScore(score);

        string playerId = "local_" + Guid.NewGuid().ToString("N")[..8];
        var entry = new LeaderboardEntryData(0, playerId, playerName, clampedScore, role, extraInfo, timestamp, matchId);

        storage.overall.Add(entry);

        if (role == PlayerRole.Runner)
        {
            storage.topRunner.Add(new LeaderboardEntryData(0, playerId, playerName, clampedScore, role, extraInfo, timestamp, matchId));
        }
        else if (role == PlayerRole.Saboteur)
        {
            storage.topSaboteur.Add(new LeaderboardEntryData(0, playerId, playerName, clampedScore, role, extraInfo, timestamp, matchId));
        }
    }

    private void ReindexAllCategories()
    {
        ValidateStorageStructure();
        ReindexCategory(storage.overall);
        ReindexCategory(storage.topRunner);
        ReindexCategory(storage.topSaboteur);
    }

    private void ReindexCategory(List<LeaderboardEntryData> list)
    {
        if (list == null) return;

        list.Sort((a, b) => b.Score.CompareTo(a.Score));

        if (list.Count > MAX_STORED_ENTRIES)
        {
            list.RemoveRange(MAX_STORED_ENTRIES, list.Count - MAX_STORED_ENTRIES);
        }

        for (int i = 0; i < list.Count; i++)
        {
            list[i].Rank = i + 1;
            list[i].FormattedScore = LeaderboardConstants.FormatBerries(list[i].Score);
        }
    }

    public Task<List<LeaderboardEntryData>> GetScoresAsync(string leaderboardId, int limit = 20, int offset = 0, bool forceRefresh = false)
    {
        if (!isLoaded || forceRefresh)
        {
            LoadStorage();
        }

        List<LeaderboardEntryData> sourceList = GetCategoryList(leaderboardId);
        List<LeaderboardEntryData> result = new();

        if (sourceList != null && sourceList.Count > 0)
        {
            int safeOffset = Mathf.Clamp(offset, 0, sourceList.Count);
            int safeCount = Mathf.Clamp(limit, 0, sourceList.Count - safeOffset);
            result = sourceList.GetRange(safeOffset, safeCount);
        }

        return Task.FromResult(result);
    }

    public Task<LeaderboardEntryData> GetPlayerScoreAsync(string leaderboardId, bool forceRefresh = false)
    {
        if (!isLoaded || forceRefresh)
        {
            LoadStorage();
        }

        string localPlayerName = PlayerNameManager.Instance != null
            ? PlayerNameManager.Instance.GetLocalPlayerName()
            : PlayerPrefs.GetString(PlayerNameManager.PLAYER_PREFS_NAME_KEY, "Player");

        string runnerName = PlayerNameManager.Instance != null
            ? PlayerNameManager.Instance.GetRunnerName()
            : PlayerPrefs.GetString(PlayerNameManager.PLAYER_PREFS_RUNNER_NAME_KEY, "Runner");

        string saboteurName = PlayerNameManager.Instance != null
            ? PlayerNameManager.Instance.GetSaboteurName()
            : PlayerPrefs.GetString(PlayerNameManager.PLAYER_PREFS_SABOTEUR_NAME_KEY, "Saboteur");

        List<LeaderboardEntryData> sourceList = GetCategoryList(leaderboardId);
        LeaderboardEntryData bestEntry = null;

        if (sourceList != null)
        {
            string targetName = localPlayerName;
            if (string.Equals(leaderboardId, LeaderboardConstants.TOP_RUNNER_LEADERBOARD_ID, StringComparison.OrdinalIgnoreCase))
            {
                targetName = runnerName;
            }
            else if (string.Equals(leaderboardId, LeaderboardConstants.TOP_SABOTEUR_LEADERBOARD_ID, StringComparison.OrdinalIgnoreCase))
            {
                targetName = saboteurName;
            }

            bestEntry = sourceList.FirstOrDefault(e =>
                string.Equals(e.PlayerName, targetName, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(e.PlayerName, localPlayerName, StringComparison.OrdinalIgnoreCase));
        }

        return Task.FromResult(bestEntry);
    }

    private List<LeaderboardEntryData> GetCategoryList(string leaderboardId)
    {
        ValidateStorageStructure();

        if (string.Equals(leaderboardId, LeaderboardConstants.TOP_RUNNER_LEADERBOARD_ID, StringComparison.OrdinalIgnoreCase))
        {
            return storage.topRunner;
        }

        if (string.Equals(leaderboardId, LeaderboardConstants.TOP_SABOTEUR_LEADERBOARD_ID, StringComparison.OrdinalIgnoreCase))
        {
            return storage.topSaboteur;
        }

        return storage.overall;
    }

    [ContextMenu("Clear Local Leaderboard")]
    public void ClearLocalLeaderboard()
    {
        storage = new LocalLeaderboardStorage();
        processedMatchIds.Clear();
        PlayerPrefs.DeleteKey("LocalLeaderboardData_v1");
        PlayerPrefs.DeleteKey(STORAGE_KEY);
        SaveStorage();

    }

#if UNITY_EDITOR
    [UnityEditor.MenuItem("Tools/Leaderboard/Clear All Local Leaderboard Data")]
    public static void ClearAllLeaderboardDataEditor()
    {
        PlayerPrefs.DeleteKey("LocalLeaderboardData_v1");
        PlayerPrefs.DeleteKey("LocalLeaderboardData_v2");
        PlayerPrefs.Save();

        if (instance != null)
        {
            instance.ClearLocalLeaderboard();
        }
        else
        {
            var empty = new LocalLeaderboardStorage();
            PlayerPrefs.SetString(STORAGE_KEY, JsonUtility.ToJson(empty));
            PlayerPrefs.Save();
        }

    }
#endif
}
