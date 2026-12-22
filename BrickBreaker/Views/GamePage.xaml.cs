using System.Diagnostics;
using BrickBreaker.Core.Game;
using BrickBreaker.Core.Models;
using BrickBreaker.Core.Services;
using BrickBreaker.Drawing;
using BrickBreaker.Helpers;
using BrickBreaker.Services;
using BrickBreaker.ViewModels;

namespace BrickBreaker.Views;

/// <summary>A button shown on the overlay: its text and what happens when it's clicked.</summary>
public sealed record OverlayButton(string Text, Action Action);

/// <summary>
/// Connects the pieces together:
///   timer tick -> engine.Update(dt) -> handle events -> update HUD -> redraw.
/// The page itself contains no game rules - those are all in GameEngine.
///
/// Navigation parameters (from Shell):
///   game?level=3       start a new game on level 3
///   game?continue=true continue the saved game
/// </summary>
public partial class GamePage : ContentPage, IQueryAttributable
{
    private readonly GameDataService _data;
    private readonly FeedbackService _feedback;
    private readonly PaddleImageService _images;
    private readonly GameDrawable _drawable = new();
    private readonly GameHudViewModel _hud = new();
    private readonly Stopwatch _clock = new();

    private IDispatcherTimer? _timer;
    private GameEngine? _engine;
    private TimeSpan _lastTick;
    private GameState _lastState;

    private int _requestedLevel = 1;
    private bool _continueRequested;
    private bool _started;
    private bool _leaving;

    // Statistics already added to PlayerProgress, so they aren't counted twice.
    private int _bricksSaved;
    private int _powerUpsSaved;
    private double _unsavedPlaySeconds;

    // What the overlay buttons do (changes with the state being shown).
    private Action? _primaryAction;
    private Action? _secondaryAction;

    public GamePage(GameDataService data, FeedbackService feedback, PaddleImageService images)
    {
        InitializeComponent();
        _data = data;
        _feedback = feedback;
        _images = images;

        BindingContext = _hud;
        GameCanvas.Drawable = _drawable;
        Responsive.ConstrainWidth(this, OverlayCard, maxWidth: 360, sideMargin: 20);
    }

    // ===================== Navigation & lifecycle =====================

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("level", out var value) && int.TryParse(value?.ToString(), out int level))
            _requestedLevel = level;

        _continueRequested = query.TryGetValue("continue", out var cont) &&
                             string.Equals(cont?.ToString(), "true", StringComparison.OrdinalIgnoreCase);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        try
        {
            await _data.EnsureLoadedAsync();
            ApplySettings();
            if (!_started) StartGame();

            if (Window is not null) Window.Deactivated += OnWindowDeactivated;
            StartLoop();
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Couldn't start the game", ex.Message, "OK");
            await LeaveAsync();
        }
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        StopLoop();
        if (Window is not null) Window.Deactivated -= OnWindowDeactivated;

        // Leaving with the back button (or the app closing) - remember where we were.
        _engine?.Pause();
        _ = SaveRunInProgressAsync();
    }

    /// <summary>App sent to the background / window lost focus: pause and save.</summary>
    private void OnWindowDeactivated(object? sender, EventArgs e)
    {
        if (_engine is null) return;
        _engine.Pause();
        _ = SaveRunInProgressAsync();
    }

    private void ApplySettings()
    {
        var s = _data.Settings;
        _drawable.Palette = s.Palette;
        _drawable.ShowBallTrail = s.ShowBallTrail;
        _drawable.ReducedMotion = s.ReducedMotion;
        if (_engine is not null) _engine.ParticlesEnabled = !s.ReducedMotion;

        // If the image file has gone missing this simply returns null and the normal paddle is drawn.
        string? path = _images.GetFullPath(s.PaddleImageFileName);
        PaddleImage.IsVisible = path is not null;
        PaddleImage.Source = path is null ? null : ImageSource.FromFile(path);
    }

    private void StartGame()
    {
        var progress = _data.Progress;

        if (_continueRequested && progress.SavedRun is { } run)
        {
            // A saved game keeps the difficulty it was started with.
            _engine = new GameEngine(run.Difficulty);
            _engine.StartLevel(run.Level, run.Score, run.Lives);
        }
        else
        {
            int level = progress.IsUnlocked(_requestedLevel) ? _requestedLevel : 1;
            _engine = new GameEngine(_data.Settings.Difficulty);
            _engine.NewGame(level);
        }

        _engine.ParticlesEnabled = !_data.Settings.ReducedMotion;
        _drawable.Engine = _engine;
        _started = true;
        _bricksSaved = 0;
        _powerUpsSaved = 0;
        _lastState = _engine.State;
        HideOverlay();
        HintLabel.IsVisible = true;
        _hud.Update(_engine);
    }

    // ===================== Game loop =====================

    private void StartLoop()
    {
        if (_timer is null)
        {
            _timer = Dispatcher.CreateTimer();
            _timer.Interval = TimeSpan.FromMilliseconds(16); // ~60 frames per second
            _timer.IsRepeating = true;
            _timer.Tick += OnTick;
        }
        _clock.Restart();
        _lastTick = TimeSpan.Zero;
        _timer.Start();
    }

    private void StopLoop()
    {
        _timer?.Stop();
        _clock.Stop();
    }

    /// <summary>
    /// Runs every frame on the UI thread. Timers don't fire exactly every 16ms,
    /// so we measure the real time since the last frame (dt) and pass that to
    /// the engine. This keeps the ball speed the same on slow and fast devices.
    /// </summary>
    private void OnTick(object? sender, EventArgs e)
    {
        if (_engine is null) return;

        TimeSpan now = _clock.Elapsed;
        float dt = (float)(now - _lastTick).TotalSeconds;
        _lastTick = now;

        try
        {
            _engine.Update(dt);
            if (_engine.State == GameState.Playing) _unsavedPlaySeconds += dt;

            HandleEvents(_engine.DrainEvents());

            if (_engine.State != _lastState)
            {
                _lastState = _engine.State;
                OnStateChanged(_lastState);
            }

            _hud.Update(_engine);
            PositionPaddleImage();
            GameCanvas.Invalidate(); // ask MAUI to call GameDrawable.Draw
        }
        catch (Exception ex)
        {
            // Should never happen, but a bug in one frame must not crash the app.
            StopLoop();
            Debug.WriteLine(ex);
            _ = ShowErrorAndLeaveAsync(ex);
        }
    }

    private void HandleEvents(IReadOnlyList<GameEvent> events)
    {
        foreach (var ev in events)
        {
            switch (ev.Type)
            {
                case GameEventType.BrickDestroyed:
                    _feedback.Light();
                    break;

                case GameEventType.Explosion:
                    _feedback.Heavy();
                    break;

                case GameEventType.LifeLost:
                    _feedback.Heavy();
                    _ = Anim.PulseAsync(LivesLabel, 1.6);
                    _ = Anim.FloatTextAsync(ToastLabel, "Life lost!");
                    break;

                case GameEventType.PowerUpCollected:
                    _feedback.Light();
                    _ = Anim.PulseAsync(ScoreLabel, 1.15);
                    _ = Anim.FloatTextAsync(ToastLabel, PowerUpName(ev.PowerUp));
                    break;
            }
        }
    }

    private static string PowerUpName(PowerUpType? type) => type switch
    {
        PowerUpType.WidePaddle => "Wide paddle!",
        PowerUpType.ExtraLife => "+1 life!",
        PowerUpType.SlowMotion => "Slow motion!",
        PowerUpType.MultiBall => "Multi-ball!",
        _ => "Power-up!"
    };

    private void OnStateChanged(GameState state)
    {
        HintLabel.IsVisible = state == GameState.Ready;

        switch (state)
        {
            case GameState.Ready:
            case GameState.Playing:
                HideOverlay();
                break;
            case GameState.Paused:
                ShowPausedOverlay();
                break;
            case GameState.LevelComplete:
            case GameState.Victory:
                _ = OnLevelFinishedAsync();
                break;
            case GameState.GameOver:
                _ = OnGameOverAsync();
                break;
        }
    }

    // ===================== Input =====================

    private void OnStartInteraction(object? sender, TouchEventArgs e)
    {
        if (_engine is null || e.Touches.Length == 0) return;
        MovePaddle(e.Touches[0].X);
        if (_engine.State == GameState.Ready)
        {
            _engine.Launch();
        }
    }

    private void OnDragInteraction(object? sender, TouchEventArgs e)
    {
        if (e.Touches.Length > 0) MovePaddle(e.Touches[0].X);
    }

    private void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        Point? position = e.GetPosition(GameCanvas);
        if (position is { } p) MovePaddle((float)p.X);
    }

    /// <summary>Converts a screen x-coordinate into game-world units.</summary>
    private void MovePaddle(float viewX)
    {
        if (_engine is null || _drawable.Scale <= 0) return;
        float worldX = (viewX - _drawable.OffsetX) / _drawable.Scale;
        _engine.MovePaddleTo(worldX);
    }

    private void OnPauseClicked(object? sender, EventArgs e)
    {
        if (_engine is null) return;
        if (_engine.State == GameState.Paused) _engine.Resume();
        else _engine.Pause();
    }

    private void PositionPaddleImage()
    {
        if (!PaddleImage.IsVisible || _engine is null) return;

        Box b = _engine.Paddle.Bounds;
        double width = b.Width * _drawable.Scale;
        double height = b.Height * _drawable.Scale;

        // Only change the size when it actually changes - resizing triggers a layout pass.
        if (Math.Abs(PaddleImage.WidthRequest - width) > 0.5) PaddleImage.WidthRequest = width;
        if (Math.Abs(PaddleImage.HeightRequest - height) > 0.5) PaddleImage.HeightRequest = height;

        PaddleImage.TranslationX = _drawable.OffsetX + b.X * _drawable.Scale;
        PaddleImage.TranslationY = _drawable.OffsetY + b.Y * _drawable.Scale;
    }

    // ===================== Overlays =====================

    private void ShowPausedOverlay()
    {
        if (_engine is not { } engine) return;
        ShowOverlay(
            title: "Paused",
            stars: "",
            badge: "",
            body: $"Level {engine.LevelNumber}: {engine.LevelName}\nScore {engine.Score:N0}  ·  Lives {engine.Lives}",
            primary: new OverlayButton("Resume", engine.Resume),
            secondary: new OverlayButton("Restart level", RestartLevel));
    }

    private void RestartLevel()
    {
        if (_engine is null) return;
        _engine.StartLevel(_engine.LevelNumber, _engine.ScoreAtLevelStart, _engine.LivesAtLevelStart);
        _lastState = _engine.State;
        OnStateChanged(_engine.State);
    }

    private async Task OnLevelFinishedAsync()
    {
        if (_engine is not { } engine || engine.LastLevelResult is not { } result) return;

        bool newBest = await SaveLevelCompleteAsync(result);
        bool newHighScore = false;
        if (result.IsFinalLevel) newHighScore = await SaveFinishedGameAsync(won: true);

        string body =
            $"Level score  {result.LevelScore:N0}\n" +
            $"Time  {Responsive.FormatTime(result.TimeSeconds)}\n" +
            $"Time bonus  +{result.TimeBonus:N0}\n" +
            $"No lives lost  +{result.NoLivesLostBonus:N0}";

        string badge = newHighScore ? "New high score!" : newBest ? "New best for this level!" : "";

        if (result.IsFinalLevel)
        {
            ShowOverlay("You beat every level!", Responsive.Stars(result.Stars), badge,
                body + $"\n\nFinal score  {engine.Score:N0}",
                primary: new OverlayButton("Play again", () => NewGame(1)),
                secondary: new OverlayButton("Level select", () => _ = GoToLevelsAsync()));
        }
        else
        {
            ShowOverlay($"Level {result.LevelNumber} complete!", Responsive.Stars(result.Stars), badge, body,
                primary: new OverlayButton("Next level", engine.StartNextLevel),
                secondary: null);
        }
    }

    private async Task OnGameOverAsync()
    {
        if (_engine is not { } engine) return;
        int level = engine.LevelNumber;
        bool newHigh = await SaveFinishedGameAsync(won: false);

        OverlayButton? fromStart = level > 1 ? new OverlayButton("Start from level 1", () => NewGame(1)) : null;
        ShowOverlay("Game over", "", newHigh ? "New high score!" : "",
            $"Score {engine.Score:N0}\nYou reached level {level}: {engine.LevelName}",
            primary: new OverlayButton($"Try level {level} again", () => NewGame(level)),
            secondary: fromStart);
    }

    private void NewGame(int level)
    {
        _continueRequested = false;
        _requestedLevel = level;
        // A fresh engine picks up the current difficulty setting.
        StartGame();
    }

    private void ShowOverlay(string title, string stars, string badge, string body,
        OverlayButton primary, OverlayButton? secondary)
    {
        OverlayTitle.Text = title;
        OverlayStars.Text = stars;
        OverlayStars.IsVisible = stars.Length > 0;
        OverlayBadge.Text = badge;
        OverlayBadge.IsVisible = badge.Length > 0;
        OverlayBody.Text = body;

        PrimaryButton.Text = primary.Text;
        _primaryAction = primary.Action;

        SecondaryButton.IsVisible = secondary is not null;
        SecondaryButton.Text = secondary?.Text ?? "";
        _secondaryAction = secondary?.Action;

        PauseButton.IsEnabled = _engine?.State == GameState.Paused;
        Overlay.IsVisible = true;
        _ = Anim.PopInAsync(OverlayCard);
    }

    private void HideOverlay()
    {
        Overlay.IsVisible = false;
        PauseButton.IsEnabled = true;
    }

    private void OnPrimaryClicked(object? sender, EventArgs e) => _primaryAction?.Invoke();
    private void OnSecondaryClicked(object? sender, EventArgs e) => _secondaryAction?.Invoke();

    private async void OnMenuClicked(object? sender, EventArgs e)
    {
        await SaveRunInProgressAsync();
        await LeaveAsync("//menu");
    }

    private async Task GoToLevelsAsync()
    {
        // Back to the menu first, then open level select, so the back button goes to the menu.
        await LeaveAsync("//menu");
        try
        {
            await Shell.Current.GoToAsync(AppShell.LevelsRoute);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Navigation failed: {ex}");
        }
    }

    // ===================== Saving =====================

    /// <summary>Adds this game's new bricks / power-ups / play time to the totals.</summary>
    private void FlushStatistics()
    {
        if (_engine is null) return;
        var p = _data.Progress;
        p.TotalBricksDestroyed += _engine.BricksDestroyed - _bricksSaved;
        p.TotalPowerUpsCollected += _engine.PowerUpsCollected - _powerUpsSaved;
        p.TotalPlaySeconds += _unsavedPlaySeconds;
        _bricksSaved = _engine.BricksDestroyed;
        _powerUpsSaved = _engine.PowerUpsCollected;
        _unsavedPlaySeconds = 0;
    }

    private async Task<bool> SaveLevelCompleteAsync(LevelResult result)
    {
        var p = _data.Progress;
        FlushStatistics();
        bool newBest = p.RecordLevelComplete(result.LevelNumber, result.LevelScore, result.TimeSeconds,
            result.Stars, LevelLibrary.Count);

        // Next time "Continue" starts the next level with the current score and lives.
        p.SavedRun = result.IsFinalLevel ? null : new SavedRun
        {
            Level = result.LevelNumber + 1,
            Score = _engine!.Score,
            Lives = _engine.Lives,
            Difficulty = _engine.Difficulty,
            SavedAt = DateTime.UtcNow
        };

        await SaveProgressOrWarnAsync();
        return newBest;
    }

    private async Task<bool> SaveFinishedGameAsync(bool won)
    {
        if (_engine is null) return false;
        var p = _data.Progress;
        FlushStatistics();
        bool newHigh = p.RecordGame(new GameRecord
        {
            PlayedAt = DateTime.UtcNow,
            Score = _engine.Score,
            LevelReached = _engine.LevelNumber,
            Difficulty = _engine.Difficulty,
            Won = won
        });
        p.SavedRun = null;
        await SaveProgressOrWarnAsync();
        return newHigh;
    }

    /// <summary>
    /// Saves a game that is still in progress. It saves the score and lives from the
    /// START of the current level, so quitting and continuing can't be used to dodge a
    /// lost life half way through a level.
    /// </summary>
    private async Task SaveRunInProgressAsync()
    {
        if (_engine is null) return;
        if (_engine.State is GameState.GameOver or GameState.Victory or GameState.LevelComplete)
            return; // already saved when that state was reached

        FlushStatistics();
        _data.Progress.SavedRun = new SavedRun
        {
            Level = _engine.LevelNumber,
            Score = _engine.ScoreAtLevelStart,
            Lives = _engine.LivesAtLevelStart,
            Difficulty = _engine.Difficulty,
            SavedAt = DateTime.UtcNow
        };
        await _data.SaveProgressAsync();
    }

    private async Task SaveProgressOrWarnAsync()
    {
        if (!await _data.SaveProgressAsync())
            _ = Anim.FloatTextAsync(ToastLabel, "Couldn't save progress");
    }

    private async Task ShowErrorAndLeaveAsync(Exception ex)
    {
        await DisplayAlertAsync("Something went wrong", $"The game hit an error and was stopped.\n{ex.Message}", "OK");
        await LeaveAsync();
    }

    private async Task LeaveAsync(string route = "..")
    {
        if (_leaving) return;
        _leaving = true;
        try
        {
            await Shell.Current.GoToAsync(route);
        }
        catch (Exception ex)
        {
            _leaving = false;
            Debug.WriteLine($"Navigation failed: {ex}");
        }
    }
}
