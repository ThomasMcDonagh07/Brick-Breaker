using System.Collections.ObjectModel;
using BrickBreaker.Core.Game;
using BrickBreaker.Core.Models;
using BrickBreaker.Helpers;

namespace BrickBreaker.ViewModels;

/// <summary>One card on the level select page.</summary>
public sealed class LevelCardItem
{
    public int Number { get; init; }
    public string Name { get; init; } = "";
    public bool IsLocked { get; init; }
    public bool IsUnlocked => !IsLocked;
    public string StarsText { get; init; } = "";
    public string BestText { get; init; } = "";
    public string DetailText { get; init; } = "";
    public double CardOpacity => IsLocked ? 0.5 : 1.0;
}

public sealed class LevelSelectViewModel : BaseViewModel
{
    private string _summary = "";

    public ObservableCollection<LevelCardItem> Levels { get; } = new();

    public string Summary
    {
        get => _summary;
        private set => SetProperty(ref _summary, value);
    }

    public void Load(PlayerProgress progress)
    {
        Levels.Clear();
        foreach (var level in LevelLibrary.Levels)
        {
            progress.Levels.TryGetValue(level.Number, out var record);
            bool locked = !progress.IsUnlocked(level.Number);

            Levels.Add(new LevelCardItem
            {
                Number = level.Number,
                Name = level.Name,
                IsLocked = locked,
                StarsText = Responsive.Stars(record?.Stars ?? 0),
                BestText = locked ? "Locked"
                    : record is { Completed: true } ? $"Best {record.BestScore:N0}  ·  {Responsive.FormatTime(record.BestTimeSeconds ?? -1)}"
                    : "Not cleared yet",
                DetailText = Describe(level)
            });
        }

        int stars = progress.TotalStars;
        Summary = $"{stars} of {LevelLibrary.Count * 3} stars collected";
    }

    /// <summary>e.g. "40 bricks · 6 explosive · speed ×1.16"</summary>
    private static string Describe(LevelDefinition level)
    {
        var cells = level.Layout.SelectMany(row => row).Select(LevelLibrary.ParseCell).Where(t => t is not null).ToList();
        var parts = new List<string> { $"{cells.Count(t => t != BrickType.Unbreakable)} bricks" };
        int steel = cells.Count(t => t == BrickType.Steel);
        int explosive = cells.Count(t => t == BrickType.Explosive);
        int walls = cells.Count(t => t == BrickType.Unbreakable);
        if (steel > 0) parts.Add($"{steel} steel");
        if (explosive > 0) parts.Add($"{explosive} explosive");
        if (walls > 0) parts.Add($"{walls} walls");
        parts.Add($"speed ×{level.SpeedMultiplier:0.00}");
        return string.Join("  ·  ", parts);
    }
}
