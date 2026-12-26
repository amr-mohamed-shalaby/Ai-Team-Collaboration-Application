using AI.TeamHub.Application.Abstractions;
using AI.TeamHub.Domain.Workspaces;

namespace AI.TeamHub.Application.Services;

/// <summary>
/// Coordinates project detection and recent-project history. It deliberately does not
/// perform Git network operations or invoke AI products.
/// </summary>
public sealed class ProjectWorkspaceService(
    IWorkspaceDetector detector,
    IRecentProjectStore recentProjects)
{
    public async Task<WorkspaceDetectionResult> OpenProjectAsync(
        string projectPath,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectPath);

        var fullPath = Path.GetFullPath(projectPath.Trim());
        if (!Directory.Exists(fullPath))
        {
            throw new DirectoryNotFoundException($"Project folder does not exist: {fullPath}");
        }

        var result = await detector.DetectAsync(fullPath, cancellationToken);
        await recentProjects.AddOrUpdateAsync(
            new RecentProject(
                fullPath,
                new DirectoryInfo(fullPath).Name,
                DateTimeOffset.UtcNow,
                result.Status),
            cancellationToken);

        return result;
    }
}
