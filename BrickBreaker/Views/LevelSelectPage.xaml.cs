using BrickBreaker.Core.Services;
using BrickBreaker.Helpers;
using BrickBreaker.ViewModels;

namespace BrickBreaker.Views;

public partial class LevelSelectPage : ContentPage
{
    private const double CardMinWidth = 320;

    private readonly GameDataService _data;
    private readonly LevelSelectViewModel _viewModel;
    private bool _navigating;

    public LevelSelectPage(GameDataService data, LevelSelectViewModel viewModel)
    {
        InitializeComponent();
        _data = data;
        _viewModel = viewModel;
        BindingContext = _viewModel;
        SizeChanged += (_, _) => UpdateColumns();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _navigating = false;
        await _data.EnsureLoadedAsync();
        _viewModel.Load(_data.Progress);
    }

    /// <summary>One column on a phone, two or three on a wide desktop window.</summary>
    private void UpdateColumns()
    {
        if (Width <= 0 || LevelsView.ItemsLayout is not GridItemsLayout grid) return;
        int span = Math.Clamp((int)(Width / CardMinWidth), 1, 3);
        if (grid.Span != span) grid.Span = span;
    }

    private async void OnLevelSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not LevelCardItem level) return;
        LevelsView.SelectedItem = null; // so the same card can be tapped again

        if (level.IsLocked)
        {
            await Anim.ShakeAsync(LevelsView);
            await DisplayAlertAsync("Level locked", $"Complete level {level.Number - 1} to unlock {level.Name}.", "OK");
            return;
        }

        if (_data.Progress.SavedRun is not null)
        {
            bool ok = await DisplayAlertAsync("Start a new game?",
                "Starting a level will replace your saved game.", "Play", "Cancel");
            if (!ok) return;
        }

        if (_navigating) return;
        _navigating = true;
        try
        {
            await Shell.Current.GoToAsync($"{AppShell.GameRoute}?level={level.Number}");
        }
        catch (Exception ex)
        {
            _navigating = false;
            await DisplayAlertAsync("Navigation error", ex.Message, "OK");
        }
    }
}
