using AI.TeamHub.Domain.Workspaces;
using AI.TeamHub.Infrastructure.Detection;
using Xunit;

namespace AI.TeamHub.Infrastructure.Tests;

public sealed class WorkspaceDetectionTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "ai-team-hub-tests", Guid.NewGuid().ToString("N"));
    private readonly FileSystemWorkspaceDetector _detector = new();

    [Fact]
    public async Task DetectAsync_WhenFolderHasNoMarkers_ReturnsNotFound()
    {
        Directory.CreateDirectory(_root);

        var result = await _detector.DetectAsync(_root);

        Assert.Equal(WorkspaceDetectionStatus.NotFound, result.Status);
        Assert.Contains(result.Diagnostics, d => d.Code == "WORKSPACE_NOT_FOUND");
    }

    [Fact]
    public async Task DetectAsync_WhenOnlySkillExists_ReturnsPartial()
    {
        var skill = Path.Combine(_root, ".agents", "skills", "ai-team-collaboration");
        Directory.CreateDirectory(skill);
        await File.WriteAllTextAsync(Path.Combine(skill, "SKILL.md"), "# AI Team Skill");

        var result = await _detector.DetectAsync(_root);

        Assert.Equal(WorkspaceDetectionStatus.Partial, result.Status);
        Assert.Contains(result.Diagnostics, d => d.Code == "SKILL_WITHOUT_WORKSPACE");
    }

    [Fact]
    public async Task DetectAsync_WhenCurrentWorkspaceMarkersExist_ReturnsReady()
    {
        CreateCurrentWorkspace(schemaVersion: 1);

        var result = await _detector.DetectAsync(_root);

        Assert.Equal(WorkspaceDetectionStatus.Ready, result.Status);
        Assert.Equal(1, result.SchemaVersion);
        Assert.True(result.CanOpen);
    }

    [Fact]
    public async Task DetectAsync_WhenSchemaIsOlder_ReturnsNeedsMigration()
    {
        CreateCurrentWorkspace(schemaVersion: 0);

        var result = await _detector.DetectAsync(_root);

        Assert.Equal(WorkspaceDetectionStatus.NeedsMigration, result.Status);
        Assert.Contains(result.Diagnostics, d => d.Code == "SCHEMA_MIGRATION_REQUIRED");
    }

    [Fact]
    public async Task DetectAsync_WhenSchemaIsNewerThanApp_ReturnsConflict()
    {
        CreateCurrentWorkspace(schemaVersion: 99);

        var result = await _detector.DetectAsync(_root);

        Assert.Equal(WorkspaceDetectionStatus.Conflict, result.Status);
        Assert.Contains(result.Diagnostics, d => d.Code == "SCHEMA_NEWER_THAN_APP");
    }

    [Fact]
    public async Task DetectAsync_WhenOnlyLegacyRootExists_ReturnsNeedsMigration()
    {
        Directory.CreateDirectory(Path.Combine(_root, ".ai-collaboration"));

        var result = await _detector.DetectAsync(_root);

        Assert.Equal(WorkspaceDetectionStatus.NeedsMigration, result.Status);
        Assert.Contains(result.Diagnostics, d => d.Code == "LEGACY_ROOT_DETECTED");
    }

    [Fact]
    public async Task DetectAsync_WhenCurrentAndLegacyRootsExist_ReturnsConflict()
    {
        Directory.CreateDirectory(Path.Combine(_root, ".ai-team"));
        Directory.CreateDirectory(Path.Combine(_root, ".ai-collaboration"));

        var result = await _detector.DetectAsync(_root);

        Assert.Equal(WorkspaceDetectionStatus.Conflict, result.Status);
        Assert.Contains(result.Diagnostics, d => d.Code == "MULTIPLE_WORKSPACE_ROOTS");
    }

    [Fact]
    public async Task DetectAsync_WhenConfigHasNoSchema_ReturnsPartial()
    {
        Directory.CreateDirectory(Path.Combine(_root, ".ai-team", "state"));
        Directory.CreateDirectory(Path.Combine(_root, ".agents", "skills", "ai-team-collaboration"));
        await File.WriteAllTextAsync(Path.Combine(_root, ".ai-team", "CONFIG.yaml"), "team_name: \"Broken config\"");
        await File.WriteAllTextAsync(Path.Combine(_root, ".ai-team", "state", "CURRENT-STATUS.md"), "# Status");
        await File.WriteAllTextAsync(Path.Combine(_root, ".agents", "skills", "ai-team-collaboration", "SKILL.md"), "# Skill");

        var result = await _detector.DetectAsync(_root);

        Assert.Equal(WorkspaceDetectionStatus.Partial, result.Status);
        Assert.Contains(result.Diagnostics, d => d.Code == "CONFIG_SCHEMA_UNREADABLE");
    }

    private void CreateCurrentWorkspace(int schemaVersion)
    {
        Directory.CreateDirectory(Path.Combine(_root, ".ai-team", "state"));
        Directory.CreateDirectory(Path.Combine(_root, ".agents", "skills", "ai-team-collaboration"));
        File.WriteAllText(Path.Combine(_root, ".ai-team", "CONFIG.yaml"), $"schema_version: {schemaVersion}\nteam_name: \"Tests\"\n");
        File.WriteAllText(Path.Combine(_root, ".ai-team", "state", "CURRENT-STATUS.md"), "# Status");
        File.WriteAllText(Path.Combine(_root, ".agents", "skills", "ai-team-collaboration", "SKILL.md"), "# Skill");
    }

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }
}
