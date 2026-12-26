namespace AI.TeamHub.Domain.Workspaces;

public sealed record WorkspaceDiagnostic(
    string Code,
    string Title,
    string Message,
    DiagnosticSeverity Severity,
    string? RelativePath = null);
