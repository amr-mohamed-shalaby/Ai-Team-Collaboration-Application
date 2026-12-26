namespace AI.TeamHub.Domain.Workspaces;

public sealed record WorkspaceInitializationFile(string RelativePath, bool AlreadyExists);

public sealed record WorkspaceInitializationPreview(
    string ProjectPath,
    IReadOnlyList<WorkspaceInitializationFile> Files,
    IReadOnlyList<string> Conflicts)
{
    public bool CanInitialize => Conflicts.Count == 0;
}

public sealed record WorkspaceInitializationResult(
    bool Succeeded,
    IReadOnlyList<string> CreatedFiles,
    IReadOnlyList<string> Diagnostics);
