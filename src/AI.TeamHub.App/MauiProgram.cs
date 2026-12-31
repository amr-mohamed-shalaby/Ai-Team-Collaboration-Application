using AI.TeamHub.App.Services;
using AI.TeamHub.Application.Abstractions;
using AI.TeamHub.Application.Services;
using AI.TeamHub.Infrastructure.Detection;
using AI.TeamHub.Infrastructure.Configuration;
using AI.TeamHub.Infrastructure.Initialization;
using AI.TeamHub.Infrastructure.Persistence;
using AI.TeamHub.Infrastructure.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.Hosting;

namespace AI.TeamHub.App;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();

        builder.Services.AddMauiBlazorWebView();
        builder.Services.AddSingleton<UiPreferences>();
        builder.Services.AddSingleton<IWorkspaceDetector, FileSystemWorkspaceDetector>();
        builder.Services.AddSingleton<IRecentProjectStore, JsonRecentProjectStore>();
        builder.Services.AddSingleton<IWorkspaceInitializer, EmbeddedTemplateWorkspaceInitializer>();
        builder.Services.AddSingleton<ProjectWorkspaceService>();
        builder.Services.AddSingleton<WorkspaceSession>();
        builder.Services.AddSingleton<ITeamConfigurationRepository, YamlTeamConfigurationRepository>();
        builder.Services.AddSingleton<TeamConfigurationService>();
        builder.Services.AddSingleton<ITaskReferenceScanner, MarkdownTaskReferenceScanner>();

#if WINDOWS
        builder.Services.AddSingleton<IProjectFolderPicker, Platforms.Windows.WindowsProjectFolderPicker>();
#endif

#if DEBUG
        builder.Services.AddBlazorWebViewDeveloperTools();
        builder.Logging.AddDebug();
#endif
        return builder.Build();
    }
}
