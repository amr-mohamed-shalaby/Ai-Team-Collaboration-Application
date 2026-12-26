namespace AI.TeamHub.Domain.Workspaces;

public sealed record RecentProject(
    string ProjectPath,
    string DisplayName,
    DateTimeOffset LastOpenedUtc,
    WorkspaceDetectionStatus LastKnownStatus);
