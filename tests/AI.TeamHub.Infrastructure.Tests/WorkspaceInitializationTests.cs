using Xunit;
using AI.TeamHub.Domain.Workspaces;
using AI.TeamHub.Infrastructure.Detection;
using AI.TeamHub.Infrastructure.Initialization;

namespace AI.TeamHub.Infrastructure.Tests;

public sealed class WorkspaceInitializationTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "ai-team-hub-init-tests", Guid.NewGuid().ToString("N"));

    [Fact]
    public async Task PreviewAsync_ShowsFilesWithoutCreatingThem()
    {
        Directory.CreateDirectory(_root);
        var initializer = new EmbeddedTemplateWorkspaceInitializer();

        var preview = await initializer.PreviewAsync(_root);

        Assert.True(preview.CanInitialize);
        Assert.NotEmpty(preview.Files);
        Assert.False(Directory.Exists(Path.Combine(_root, ".ai-team")));
    }

    [Fact]
    public async Task InitializeAsync_CreatesCurrentWorkspaceWithoutOverwriting()
    {
        Directory.CreateDirectory(_root);
        var initializer = new EmbeddedTemplateWorkspaceInitializer();

        var result = await initializer.InitializeAsync(_root, "Integration Test Team");

        Assert.True(result.Succeeded, string.Join(Environment.NewLine, result.Diagnostics));
        Assert.True(File.Exists(Path.Combine(_root, ".ai-team", "CONFIG.yaml")));
        Assert.True(File.Exists(Path.Combine(_root, ".agents", "skills", "ai-team-collaboration", "SKILL.md")));
        var config = await File.ReadAllTextAsync(Path.Combine(_root, ".ai-team", "CONFIG.yaml"));
        Assert.Contains("team_name: \"Integration Test Team\"", config);

        var detection = await new FileSystemWorkspaceDetector().DetectAsync(_root);
        Assert.Equal(WorkspaceDetectionStatus.Ready, detection.Status);
    }

    [Fact]
    public async Task InitializeAsync_WhenAnyTemplateFileExists_StopsWithoutOverwriting()
    {
        Directory.CreateDirectory(Path.Combine(_root, ".ai-team"));
        var configPath = Path.Combine(_root, ".ai-team", "CONFIG.yaml");
        await File.WriteAllTextAsync(configPath, "keep this file");
        var initializer = new EmbeddedTemplateWorkspaceInitializer();

        var result = await initializer.InitializeAsync(_root, "Should Not Replace");

        Assert.False(result.Succeeded);
        Assert.Equal("keep this file", await File.ReadAllTextAsync(configPath));
        Assert.Empty(result.CreatedFiles);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }
}
