using System;
using System.Globalization;
using UnityEngine;

public static class LeaderboardConstants
{
    public const string CURRENCY_NAME = "Berries";

    public const long MIN_SCORE = 100L;
    public const long MAX_SCORE = 5564800000L; 

    public const string OVERALL_LEADERBOARD_ID = "overall";
    public const string TOP_RUNNER_LEADERBOARD_ID = "top_runner";
    public const string TOP_SABOTEUR_LEADERBOARD_ID = "top_saboteur";

    public const string OVERALL_TITLE = "OVERALL";
    public const string TOP_RUNNER_TITLE = "TOP RUNNER";
    public const string TOP_SABOTEUR_TITLE = "TOP SABOTEUR";

    public static long ClampScore(long rawScore)
    {
        if (rawScore < MIN_SCORE) return MIN_SCORE;
        if (rawScore > MAX_SCORE) return MAX_SCORE;
        return rawScore;
    }

    public static string FormatBerries(long score)
    {
        long clamped = ClampScore(score);
        return string.Format(CultureInfo.InvariantCulture, "{0:N0} {1}", clamped, CURRENCY_NAME);
    }

    public static string GetLeaderboardId(LeaderboardCategory category)
    {
        return category switch
        {
            LeaderboardCategory.TopRunner => TOP_RUNNER_LEADERBOARD_ID,
            LeaderboardCategory.TopSaboteur => TOP_SABOTEUR_LEADERBOARD_ID,
            _ => OVERALL_LEADERBOARD_ID
        };
    }

    public static string GetCategoryTitle(LeaderboardCategory category)
    {
        return category switch
        {
            LeaderboardCategory.TopRunner => TOP_RUNNER_TITLE,
            LeaderboardCategory.TopSaboteur => TOP_SABOTEUR_TITLE,
            _ => OVERALL_TITLE
        };
    }
}

public enum LeaderboardCategory
{
    Overall,
    TopRunner,
    TopSaboteur
}
