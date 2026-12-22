using BrickBreaker.Core.Services;
using BrickBreaker.Helpers;
using BrickBreaker.ViewModels;

namespace BrickBreaker.Views;

public partial class StatsPage : ContentPage
{
    private readonly GameDataService _data;
    private readonly StatsViewModel _viewModel;

    public StatsPage(GameDataService data, StatsViewModel viewModel)
    {
        InitializeComponent();
        _data = data;
        _viewModel = viewModel;
        BindingContext = _viewModel;
        Responsive.ConstrainWidth(this, MainStack, maxWidth: 640);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _data.EnsureLoadedAsync();
        _viewModel.Load(_data.Progress);
        await Anim.PopInAsync(MainStack, 300);
    }
}
