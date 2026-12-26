namespace AI.TeamHub.Application.Abstractions;

public interface IProjectFolderPicker
{
    Task<string?> PickFolderAsync(CancellationToken cancellationToken = default);
}
