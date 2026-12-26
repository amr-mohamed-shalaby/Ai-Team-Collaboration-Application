using Microsoft.Maui;
using Microsoft.Maui.Hosting;

namespace AI.TeamHub.App.WinUI;

public partial class App : MauiWinUIApplication
{
    public App()
    {
        InitializeComponent();
    }

    protected override MauiApp CreateMauiApp() => AI.TeamHub.App.MauiProgram.CreateMauiApp();
}
