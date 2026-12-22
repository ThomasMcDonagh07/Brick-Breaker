namespace BrickBreaker.WinUI;

/// <summary>
/// Windows entry point. It just hands over to the shared MauiProgram.
/// </summary>
public partial class App : MauiWinUIApplication
{
    public App()
    {
        this.InitializeComponent();
    }

    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}
