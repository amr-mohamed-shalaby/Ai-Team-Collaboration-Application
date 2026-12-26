namespace AI.TeamHub.Application.Abstractions;

/// <summary>Finds task files whose metadata refers to one or more configured team items.</summary>
public interface ITaskReferenceScanner
{
    Task<TaskReferenceScanResult> FindReferencesAsync(
        string projectPath,
        IEnumerable<string> metadataKeys,
        IEnumerable<string> targetValues,
        CancellationToken cancellationToken = default);
}

public sealed record TaskReferenceScanResult(
    IReadOnlyList<string> ReferencingFiles,
    string? Error = null)
{
    public bool Succeeded => Error is null;
}
