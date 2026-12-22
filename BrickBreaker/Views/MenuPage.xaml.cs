using BrickBreaker.Core.Services;
using BrickBreaker.Helpers;
using BrickBreaker.ViewModels;

namespace BrickBreaker.Views;

public partial class MenuPage : ContentPage
{
    private readonly GameDataService _data;
    private readonly MenuViewModel _viewModel;
    private bool _navigating;

    // Pages are created by dependency injection, so the services arrive as constructor parameters.
    public MenuPage(GameDataService data, MenuViewModel viewModel)
    {
        InitializeComponent();
        _data = data;
        _viewModel = viewModel;
        BindingContext = _viewModel;
        Responsive.ConstrainWidth(this, MainStack, maxWidth: 460);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _navigating = false;
        try
        {
            await _data.EnsureLoadedAsync();
            _viewModel.Refresh();
            await Task.WhenAll(
                Anim.DropInAsync(BrickRow.Children.OfType<VisualElement>()),
                Anim.PopInAsync(TitleLabel, 400));
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Something went wrong", ex.Message, "OK");
        }
    }

    private async void OnContinueClicked(object? sender, EventArgs e) =>
        await GoAsync($"{AppShell.GameRoute}?continue=true");

    private async void OnNewGameClicked(object? sender, EventArgs e)
    {
        if (_data.Progress.SavedRun is not null)
        {
            bool ok = await DisplayAlertAsync("Start a new game?",
                "You have a game in progress. Starting a new one will replace it.",
                "New game", "Cancel");
            if (!ok) return;
        }
        await GoAsync($"{AppShell.GameRoute}?level=1");
    }

    private async void OnLevelsClicked(object? sender, EventArgs e) => await GoAsync(AppShell.LevelsRoute);
    private async void OnStatsClicked(object? sender, EventArgs e) => await GoAsync(AppShell.StatsRoute);
    private async void OnSettingsClicked(object? sender, EventArgs e) => await GoAsync(AppShell.SettingsRoute);

    /// <summary>
    /// One place for navigation: stops double-taps opening the page twice,
    /// and catches navigation errors instead of crashing.
    /// </summary>
    private async Task GoAsync(string route)
    {
        if (_navigating) return;
        _navigating = true;
        try
        {
            await Shell.Current.GoToAsync(route);
        }
        catch (Exception ex)
        {
            _navigating = false;
            await DisplayAlertAsync("Navigation error", ex.Message, "OK");
        }
    }
}
