using AI.TeamHub.Domain.Workspaces;

namespace AI.TeamHub.Application.Abstractions;

public interface IRecentProjectStore
{
    Task<IReadOnlyList<RecentProject>> GetRecentAsync(CancellationToken cancellationToken = default);
    Task AddOrUpdateAsync(RecentProject project, CancellationToken cancellationToken = default);
}
