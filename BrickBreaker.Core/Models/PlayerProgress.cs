using BrickBreaker.Core.Game;

namespace BrickBreaker.Core.Models;

/// <summary>Best result on one level.</summary>
public sealed class LevelRecord
{
    public bool Completed { get; set; }
    public int BestScore { get; set; }
    public double? BestTimeSeconds { get; set; }
    public int Stars { get; set; }
}

/// <summary>One finished game, shown in the "recent games" list.</summary>
public sealed class GameRecord
{
    public DateTime PlayedAt { get; set; }
    public int Score { get; set; }
    public int LevelReached { get; set; }
    public DifficultyLevel Difficulty { get; set; }
    public bool Won { get; set; }
}

/// <summary>A game that was left part-way through, so it can be continued from the menu.</summary>
public sealed class SavedRun
{
    public int Level { get; set; }
    public int Score { get; set; }
    public int Lives { get; set; }
    public DifficultyLevel Difficulty { get; set; }
    public DateTime SavedAt { get; set; }
}

/// <summary>Everything about the player's progress. Saved to progress.json.</summary>
public sealed class PlayerProgress
{
    public const int MaxRecentGames = 20;

    public int Version { get; set; } = 1;
    public int HighScore { get; set; }
    public int HighestUnlockedLevel { get; set; } = 1;

    /// <summary>Key = level number.</summary>
    public Dictionary<int, LevelRecord> Levels { get; set; } = new();

    public int GamesPlayed { get; set; }
    public int GamesWon { get; set; }
    public int TotalBricksDestroyed { get; set; }
    public int TotalPowerUpsCollected { get; set; }
    public double TotalPlaySeconds { get; set; }

    /// <summary>Newest first.</summary>
    public List<GameRecord> RecentGames { get; set; } = new();

    public SavedRun? SavedRun { get; set; }

    public LevelRecord GetLevel(int levelNumber)
    {
        if (!Levels.TryGetValue(levelNumber, out var record))
        {
            record = new LevelRecord();
            Levels[levelNumber] = record;
        }
        return record;
    }

    public bool IsUnlocked(int levelNumber) => levelNumber >= 1 && levelNumber <= HighestUnlockedLevel;

    /// <summary>Records a completed level. Returns true if it was a new best score for that level.</summary>
    public bool RecordLevelComplete(int levelNumber, int levelScore, double timeSeconds, int stars, int levelCount)
    {
        var record = GetLevel(levelNumber);
        bool newBest = !record.Completed || levelScore > record.BestScore;

        record.Completed = true;
        record.BestScore = Math.Max(record.BestScore, levelScore);
        record.Stars = Math.Max(record.Stars, Math.Clamp(stars, 0, 3));
        if (record.BestTimeSeconds is null || timeSeconds < record.BestTimeSeconds)
            record.BestTimeSeconds = timeSeconds;

        // Unlock the next level
        if (levelNumber < levelCount)
            HighestUnlockedLevel = Math.Max(HighestUnlockedLevel, levelNumber + 1);

        return newBest;
    }

    /// <summary>Records a finished game. Returns true if it is a new high score.</summary>
    public bool RecordGame(GameRecord game)
    {
        GamesPlayed++;
        if (game.Won) GamesWon++;

        bool newHigh = game.Score > HighScore;
        HighScore = Math.Max(HighScore, game.Score);

        RecentGames.Insert(0, game);
        if (RecentGames.Count > MaxRecentGames)
            RecentGames.RemoveRange(MaxRecentGames, RecentGames.Count - MaxRecentGames);

        return newHigh;
    }

    // ---------- Statistics ----------

    public double AverageRecentScore => RecentGames.Count == 0 ? 0 : RecentGames.Average(g => g.Score);

    public int TotalStars => Levels.Values.Sum(l => l.Stars);

    /// <summary>
    /// Repairs data that doesn't make sense (negative numbers, levels that
    /// don't exist, a null list from a damaged file) so the rest of the app can trust it.
    /// </summary>
    public void Sanitize(int levelCount)
    {
        Levels ??= new Dictionary<int, LevelRecord>();
        RecentGames ??= new List<GameRecord>();

        HighScore = Math.Max(0, HighScore);
        GamesPlayed = Math.Max(0, GamesPlayed);
        GamesWon = Math.Clamp(GamesWon, 0, GamesPlayed);
        TotalBricksDestroyed = Math.Max(0, TotalBricksDestroyed);
        TotalPowerUpsCollected = Math.Max(0, TotalPowerUpsCollected);
        TotalPlaySeconds = double.IsFinite(TotalPlaySeconds) ? Math.Max(0, TotalPlaySeconds) : 0;
        HighestUnlockedLevel = Math.Clamp(HighestUnlockedLevel, 1, levelCount);

        foreach (var key in Levels.Keys.ToList())
        {
            if (key < 1 || key > levelCount || Levels[key] is null)
            {
                Levels.Remove(key);
                continue;
            }
            var r = Levels[key];
            r.BestScore = Math.Max(0, r.BestScore);
            r.Stars = Math.Clamp(r.Stars, 0, 3);
            if (r.BestTimeSeconds is { } t && (!double.IsFinite(t) || t < 0)) r.BestTimeSeconds = null;
        }

        RecentGames.RemoveAll(g => g is null);
        foreach (var g in RecentGames)
        {
            g.Score = Math.Max(0, g.Score);
            g.LevelReached = Math.Clamp(g.LevelReached, 1, levelCount);
            if (!Enum.IsDefined(g.Difficulty)) g.Difficulty = DifficultyLevel.Normal;
        }
        if (RecentGames.Count > MaxRecentGames)
            RecentGames.RemoveRange(MaxRecentGames, RecentGames.Count - MaxRecentGames);

        if (SavedRun is { } run &&
            (run.Level < 1 || run.Level > levelCount || run.Lives < 1 || run.Score < 0 || !Enum.IsDefined(run.Difficulty)))
        {
            SavedRun = null;
        }
    }
}
