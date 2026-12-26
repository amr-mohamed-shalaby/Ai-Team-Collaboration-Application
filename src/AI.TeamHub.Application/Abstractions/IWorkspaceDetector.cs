using AI.TeamHub.Domain.Workspaces;

namespace AI.TeamHub.Application.Abstractions;

public interface IWorkspaceDetector
{
    Task<WorkspaceDetectionResult> DetectAsync(string projectPath, CancellationToken cancellationToken = default);
}
