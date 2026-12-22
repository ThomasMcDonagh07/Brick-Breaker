using BrickBreaker.Core.Services;
using BrickBreaker.Helpers;
using BrickBreaker.ViewModels;

namespace BrickBreaker.Views;

/// <summary>
/// Almost everything here is done with two-way bindings to SettingsViewModel.
/// The code-behind only handles the buttons that need a dialog box.
/// </summary>
public partial class SettingsPage : ContentPage
{
    private readonly GameDataService _data;
    private readonly SettingsViewModel _viewModel;

    public SettingsPage(GameDataService data, SettingsViewModel viewModel)
    {
        InitializeComponent();
        _data = data;
        _viewModel = viewModel;
        BindingContext = _viewModel;
        Responsive.ConstrainWidth(this, MainStack, maxWidth: 560);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _data.EnsureLoadedAsync();
        _viewModel.Refresh();
    }

    private async void OnPickImageClicked(object? sender, EventArgs e)
    {
        await _viewModel.PickPaddleImageAsync();
        if (_viewModel.HasStatusMessage) await Anim.PulseAsync(StatusLabel, 1.08);
    }

    private async void OnRemoveImageClicked(object? sender, EventArgs e)
    {
        bool ok = await DisplayAlertAsync("Remove paddle image?", "Your paddle will go back to the default look.", "Remove", "Cancel");
        if (ok) await _viewModel.RemovePaddleImageAsync();
    }

    private async void OnResetClicked(object? sender, EventArgs e)
    {
        bool ok = await DisplayAlertAsync("Reset all progress?",
            "This deletes your high score, stars, unlocked levels, statistics and saved game. Settings are kept.",
            "Reset", "Cancel");
        if (!ok) return;

        await _viewModel.ResetProgressAsync();
        await Anim.PulseAsync(StatusLabel, 1.08);
    }
}
