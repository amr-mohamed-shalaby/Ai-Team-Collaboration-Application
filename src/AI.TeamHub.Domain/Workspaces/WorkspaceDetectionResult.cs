namespace AI.TeamHub.Domain.Workspaces;

public sealed record WorkspaceDetectionResult(
    string ProjectPath,
    WorkspaceDetectionStatus Status,
    string? CollaborationRoot,
    string? ConfigPath,
    int? SchemaVersion,
    IReadOnlyList<WorkspaceDiagnostic> Diagnostics)
{
    public bool HasWorkspaceMarkers => Status != WorkspaceDetectionStatus.NotFound;
    public bool CanOpen => Status == WorkspaceDetectionStatus.Ready;
}
