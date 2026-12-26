using AI.TeamHub.Domain.Workspaces;

namespace AI.TeamHub.Application.Abstractions;

public interface IWorkspaceInitializer
{
    Task<WorkspaceInitializationPreview> PreviewAsync(string projectPath, CancellationToken cancellationToken = default);
    Task<WorkspaceInitializationResult> InitializeAsync(
        string projectPath,
        string teamName,
        CancellationToken cancellationToken = default);
}
