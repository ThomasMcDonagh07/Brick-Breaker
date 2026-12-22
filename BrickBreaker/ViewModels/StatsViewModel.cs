using BrickBreaker.Core.Game;
using BrickBreaker.Core.Models;
using BrickBreaker.Helpers;

namespace BrickBreaker.ViewModels;

public sealed record LevelStatRow(string Title, string Best, string Time, string Stars);
public sealed record RecentGameRow(string When, string Score, string Detail, Color BadgeColor);

/// <summary>A bar in the "recent scores" chart. Height is in device-independent units.</summary>
public sealed record ScoreBar(double Height, string Label, Color Color);

public sealed class StatsViewModel : BaseViewModel
{
    private const double ChartHeight = 110;

    public string HighScore { get; private set; } = "0";
    public string GamesPlayed { get; private set; } = "0";
    public string WinRate { get; private set; } = "–";
    public string AverageScore { get; private set; } = "–";
    public string BricksDestroyed { get; private set; } = "0";
    public string PowerUps { get; private set; } = "0";
    public string PlayTime { get; private set; } = "0:00";
    public string Stars { get; private set; } = "0";

    public IReadOnlyList<LevelStatRow> LevelRows { get; private set; } = Array.Empty<LevelStatRow>();
    public IReadOnlyList<RecentGameRow> RecentGames { get; private set; } = Array.Empty<RecentGameRow>();
    public IReadOnlyList<ScoreBar> ScoreBars { get; private set; } = Array.Empty<ScoreBar>();
    public bool HasGames { get; private set; }
    public bool HasNoGames => !HasGames;

    public void Load(PlayerProgress p)
    {
        HighScore = p.HighScore.ToString("N0");
        GamesPlayed = p.GamesPlayed.ToString("N0");
        WinRate = p.GamesPlayed == 0 ? "–" : $"{100.0 * p.GamesWon / p.GamesPlayed:0}%";
        AverageScore = p.RecentGames.Count == 0 ? "–" : p.AverageRecentScore.ToString("N0");
        BricksDestroyed = p.TotalBricksDestroyed.ToString("N0");
        PowerUps = p.TotalPowerUpsCollected.ToString("N0");
        PlayTime = Responsive.FormatTime(p.TotalPlaySeconds);
        Stars = $"{p.TotalStars} / {LevelLibrary.Count * 3}";

        LevelRows = LevelLibrary.Levels.Select(level =>
        {
            p.Levels.TryGetValue(level.Number, out var r);
            bool done = r is { Completed: true };
            return new LevelStatRow(
                $"{level.Number}. {level.Name}",
                done ? r!.BestScore.ToString("N0") : (p.IsUnlocked(level.Number) ? "–" : "Locked"),
                done ? Responsive.FormatTime(r!.BestTimeSeconds ?? -1) : "",
                Responsive.Stars(r?.Stars ?? 0));
        }).ToList();

        var accent = Color.FromArgb("#6C4DF6");
        var win = Color.FromArgb("#2BC48A");

        RecentGames = p.RecentGames.Select(g => new RecentGameRow(
            g.PlayedAt.ToLocalTime().ToString("d MMM, HH:mm"),
            g.Score.ToString("N0"),
            $"{(g.Won ? "Won" : $"Reached level {g.LevelReached}")}  ·  {g.Difficulty}",
            g.Won ? win : accent)).ToList();

        // Chart: last 10 games, oldest on the left
        var last = p.RecentGames.Take(10).Reverse().ToList();
        int max = Math.Max(1, last.Count == 0 ? 1 : last.Max(g => g.Score));
        ScoreBars = last.Select(g => new ScoreBar(
            Math.Max(4, ChartHeight * g.Score / max),
            g.Score >= 1000 ? $"{g.Score / 1000.0:0.#}k" : g.Score.ToString(),
            g.Won ? win : accent)).ToList();

        HasGames = p.RecentGames.Count > 0;
        OnPropertyChanged(string.Empty); // refresh every binding
    }
}
