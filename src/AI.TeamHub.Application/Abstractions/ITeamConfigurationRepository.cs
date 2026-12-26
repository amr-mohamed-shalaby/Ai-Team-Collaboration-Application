using AI.TeamHub.Domain.Configuration;

namespace AI.TeamHub.Application.Abstractions;

public interface ITeamConfigurationRepository
{
    Task<TeamConfiguration> LoadAsync(string projectPath, CancellationToken cancellationToken = default);

    Task<ConfigurationSaveResult> SaveAsync(
        string projectPath,
        TeamConfiguration configuration,
        string expectedContentHash,
        CancellationToken cancellationToken = default);
}
