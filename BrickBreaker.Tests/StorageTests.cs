using BrickBreaker.Core.Game;
using BrickBreaker.Core.Models;
using BrickBreaker.Core.Services;

namespace BrickBreaker.Tests;

public static class StorageTests
{
    private static string NewTempFolder()
    {
        string dir = Path.Combine(Path.GetTempPath(), "bb-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    public static async Task FirstRun()
    {
        var data = new GameDataService(new JsonStorage(NewTempFolder()));
        await data.EnsureLoadedAsync();
        Assert.Equal(DifficultyLevel.Normal, data.Settings.Difficulty, "default difficulty");
        Assert.Equal(1, data.Progress.HighestUnlockedLevel, "level 1 unlocked");
        Assert.True(data.LoadWarning is null, "no warning on first run");
    }

    public static async Task RoundTrip()
    {
        string dir = NewTempFolder();
        var data = new GameDataService(new JsonStorage(dir));
        await data.EnsureLoadedAsync();
        data.Settings.Difficulty = DifficultyLevel.Hard;
        data.Settings.Palette = BrickPalette.Neon;
        data.Settings.PaddleImageFileName = "paddle_custom_1.png";
        data.Progress.RecordLevelComplete(1, 900, 42.5, 3, LevelLibrary.Count);
        data.Progress.RecordGame(new GameRecord { Score = 1234, LevelReached = 2, PlayedAt = DateTime.Now });
        data.Progress.SavedRun = new SavedRun { Level = 2, Score = 900, Lives = 2, Difficulty = DifficultyLevel.Hard };
        Assert.True(await data.SaveSettingsAsync(), "settings saved");
        Assert.True(await data.SaveProgressAsync(), "progress saved");

        // Simulate restarting the app
        var reloaded = new GameDataService(new JsonStorage(dir));
        await reloaded.EnsureLoadedAsync();
        Assert.Equal(DifficultyLevel.Hard, reloaded.Settings.Difficulty, "difficulty restored");
        Assert.Equal(BrickPalette.Neon, reloaded.Settings.Palette, "palette restored");
        Assert.Equal("paddle_custom_1.png", reloaded.Settings.PaddleImageFileName, "image restored");
        Assert.Equal(1234, reloaded.Progress.HighScore, "high score restored");
        Assert.Equal(2, reloaded.Progress.HighestUnlockedLevel, "unlock restored");
        Assert.Equal(900, reloaded.Progress.GetLevel(1).BestScore, "level best restored");
        Assert.Equal(2, reloaded.Progress.SavedRun?.Lives, "saved run restored");

        string json = await File.ReadAllTextAsync(Path.Combine(dir, GameDataService.SettingsFile));
        Assert.True(json.Contains("\"Hard\""), "enums saved as readable strings");
        Assert.True(!File.Exists(Path.Combine(dir, GameDataService.SettingsFile + ".tmp")), "temp file cleaned up");
    }

    public static async Task CorruptFile()
    {
        string dir = NewTempFolder();
        await File.WriteAllTextAsync(Path.Combine(dir, GameDataService.ProgressFile), "{ \"HighScore\": 12, oops this is not json");
        var data = new GameDataService(new JsonStorage(dir));
        await data.EnsureLoadedAsync();
        Assert.Equal(0, data.Progress.HighScore, "progress reset to default");
        Assert.True(data.LoadWarning is not null, "user gets a warning");
        Assert.True(File.Exists(Path.Combine(dir, GameDataService.ProgressFile + ".corrupt")), "damaged file kept as backup");
    }

    public static async Task NullFile()
    {
        string dir = NewTempFolder();
        await File.WriteAllTextAsync(Path.Combine(dir, GameDataService.SettingsFile), "null");
        await File.WriteAllTextAsync(Path.Combine(dir, GameDataService.ProgressFile), "{\"Levels\":null,\"RecentGames\":null}");
        var data = new GameDataService(new JsonStorage(dir));
        await data.EnsureLoadedAsync();
        Assert.True(data.Settings is not null, "settings created");
        Assert.True(data.Progress.Levels is not null && data.Progress.RecentGames is not null, "null lists repaired");
    }

    public static async Task SanitiseBadValues()
    {
        string dir = NewTempFolder();
        await File.WriteAllTextAsync(Path.Combine(dir, GameDataService.SettingsFile),
            "{\"Difficulty\": 42, \"Palette\": \"Neon\", \"PaddleImageFileName\": \"../../etc/passwd\"}");
        await File.WriteAllTextAsync(Path.Combine(dir, GameDataService.ProgressFile),
            "{\"HighScore\": -50, \"HighestUnlockedLevel\": 99, \"Levels\": {\"1\": {\"BestScore\": -3, \"Stars\": 7}, \"77\": {}}," +
            "\"SavedRun\": {\"Level\": 40, \"Lives\": 2}}");
        var data = new GameDataService(new JsonStorage(dir));
        await data.EnsureLoadedAsync();
        Assert.Equal(DifficultyLevel.Normal, data.Settings.Difficulty, "invalid enum reset");
        Assert.Equal(BrickPalette.Neon, data.Settings.Palette, "valid value kept");
        Assert.True(data.Settings.PaddleImageFileName is null, "path traversal rejected");
        Assert.Equal(0, data.Progress.HighScore, "negative score fixed");
        Assert.Equal(LevelLibrary.Count, data.Progress.HighestUnlockedLevel, "unlock clamped");
        Assert.Equal(3, data.Progress.GetLevel(1).Stars, "stars clamped");
        Assert.True(!data.Progress.Levels.ContainsKey(77), "unknown level removed");
        Assert.True(data.Progress.SavedRun is null, "impossible saved run removed");
    }

    public static Task ProgressRules()
    {
        var p = new PlayerProgress();
        Assert.True(p.IsUnlocked(1) && !p.IsUnlocked(2), "only level 1 at start");
        Assert.True(p.RecordLevelComplete(1, 500, 50, 2, 5), "first clear is a best");
        Assert.True(p.IsUnlocked(2), "level 2 unlocked");
        Assert.True(!p.RecordLevelComplete(1, 300, 40, 1, 5), "lower score is not a best");
        Assert.Equal(500, p.GetLevel(1).BestScore, "best kept");
        Assert.Equal(2, p.GetLevel(1).Stars, "best stars kept");
        Assert.Equal(40.0, p.GetLevel(1).BestTimeSeconds, "fastest time kept");
        p.RecordLevelComplete(4, 100, 10, 1, 5);
        Assert.Equal(5, p.HighestUnlockedLevel, "level 4 unlocks 5");
        p.RecordLevelComplete(5, 100, 10, 1, 5);
        Assert.Equal(5, p.HighestUnlockedLevel, "can't unlock past last level");

        for (int i = 0; i < 25; i++) p.RecordGame(new GameRecord { Score = i * 10 });
        Assert.Equal(PlayerProgress.MaxRecentGames, p.RecentGames.Count, "recent list trimmed");
        Assert.Equal(240, p.RecentGames[0].Score, "newest first");
        Assert.Equal(240, p.HighScore, "high score");
        Assert.Equal(25, p.GamesPlayed, "games played");
        return Task.CompletedTask;
    }

    public static Task ImageValidator()
    {
        byte[] png = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0 };
        byte[] jpg = { 0xFF, 0xD8, 0xFF, 0xE0, 0, 0, 0, 0, 0, 0, 0, 0 };
        byte[] txt = "hello world!"u8.ToArray();
        Assert.True(ImageFileValidator.LooksLikeImage(png), "png");
        Assert.True(ImageFileValidator.LooksLikeImage(jpg), "jpg");
        Assert.True(!ImageFileValidator.LooksLikeImage(txt), "text is not an image");
        Assert.True(!ImageFileValidator.LooksLikeImage(Array.Empty<byte>()), "empty file");
        Assert.True(ImageFileValidator.HasAllowedExtension("Me.JPG"), "case-insensitive extension");
        Assert.True(!ImageFileValidator.HasAllowedExtension("virus.exe"), "exe rejected");
        return Task.CompletedTask;
    }
}
