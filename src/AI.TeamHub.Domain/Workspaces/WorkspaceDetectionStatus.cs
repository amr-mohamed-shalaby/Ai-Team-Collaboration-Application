namespace AI.TeamHub.Domain.Workspaces;

public enum WorkspaceDetectionStatus
{
    Ready,
    NeedsMigration,
    Partial,
    Conflict,
    NotFound
}

public enum DiagnosticSeverity
{
    Information,
    Warning,
    Error
}
