using System.Text.RegularExpressions;
using AI.TeamHub.Application.Abstractions;
using AI.TeamHub.Domain.Configuration;

namespace AI.TeamHub.Application.Services;

public sealed class TeamConfigurationService(ITeamConfigurationRepository repository)
{
    private static readonly Regex StableIdPattern = new("^[a-z0-9][a-z0-9-]{1,63}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public Task<TeamConfiguration> LoadAsync(string projectPath, CancellationToken cancellationToken = default) =>
        repository.LoadAsync(projectPath, cancellationToken);

    public async Task<ConfigurationSaveResult> SaveAsync(
        string projectPath,
        TeamConfiguration configuration,
        CancellationToken cancellationToken = default)
    {
        var issues = Validate(configuration);
        if (issues.Count > 0)
            return new ConfigurationSaveResult(false, null, null, issues);

        return await repository.SaveAsync(projectPath, configuration, configuration.OriginalContentHash, cancellationToken);
    }

    public IReadOnlyList<ConfigurationValidationIssue> Validate(TeamConfiguration configuration)
    {
        var issues = new List<ConfigurationValidationIssue>();
        if (string.IsNullOrWhiteSpace(configuration.TeamName))
            issues.Add(new("TEAM_NAME_REQUIRED", "Team name is required.", nameof(configuration.TeamName)));
        else if (configuration.TeamName.Length > 100)
            issues.Add(new("TEAM_NAME_TOO_LONG", "Team name must be 100 characters or fewer.", nameof(configuration.TeamName)));

        ValidateUniqueIds(configuration.Agents.Select(x => x.Id), "agent", issues);
        ValidateUniqueIds(configuration.ModelProfiles.Select(x => x.Id), "model profile", issues);
        ValidateUniqueIds(configuration.Roles.Select(x => x.Id), "role", issues);

        var agentIds = configuration.Agents.Select(x => x.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var roleIds = configuration.Roles.Select(x => x.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var agent in configuration.Agents)
        {
            if (string.IsNullOrWhiteSpace(agent.Label))
                issues.Add(new("AGENT_LABEL_REQUIRED", $"Agent '{agent.Id}' needs a display label.", $"agents.{agent.Id}.label"));
            if (string.IsNullOrWhiteSpace(agent.Platform))
                issues.Add(new("AGENT_PLATFORM_REQUIRED", $"Agent '{agent.Id}' needs a platform type.", $"agents.{agent.Id}.platform"));
        }

        foreach (var model in configuration.ModelProfiles)
        {
            if (!agentIds.Contains(model.EndpointId))
                issues.Add(new("MODEL_ENDPOINT_MISSING", $"Model '{model.Id}' references unknown endpoint '{model.EndpointId}'.", $"model_profiles.{model.Id}.endpoint_id"));
            if (string.IsNullOrWhiteSpace(model.DisplayName))
                issues.Add(new("MODEL_NAME_REQUIRED", $"Model '{model.Id}' needs a display name.", $"model_profiles.{model.Id}.display_name"));
        }

        // Active model values are allowed to remain legacy free-text labels. If an
        // endpoint value explicitly matches a model profile ID, however, that
        // profile must belong to the same endpoint.
        foreach (var agent in configuration.Agents.Where(x => !string.IsNullOrWhiteSpace(x.ActiveModel)))
        {
            var activeProfile = configuration.ModelProfiles.FirstOrDefault(x =>
                string.Equals(x.Id, agent.ActiveModel, StringComparison.OrdinalIgnoreCase));
            if (activeProfile is not null &&
                !string.Equals(activeProfile.EndpointId, agent.Id, StringComparison.OrdinalIgnoreCase))
            {
                issues.Add(new(
                    "ACTIVE_MODEL_ENDPOINT_MISMATCH",
                    $"Agent '{agent.Id}' selects model profile '{activeProfile.Id}', but that profile belongs to endpoint '{activeProfile.EndpointId}'.",
                    $"agents.{agent.Id}.active_model"));
            }
        }

        foreach (var role in configuration.Roles)
        {
            if (string.IsNullOrWhiteSpace(role.DisplayName))
                issues.Add(new("ROLE_NAME_REQUIRED", $"Role '{role.Id}' needs a display name.", $"role_policy.roles.{role.Id}.display_name"));
            if (role.Enabled && role.Candidates.Count == 0)
                issues.Add(new("ROLE_CANDIDATES_REQUIRED", $"Enabled role '{role.Id}' must have at least one eligible AI system.", $"role_policy.roles.{role.Id}.candidates"));
            AddUnknownReferences(role.Candidates, agentIds, $"Role '{role.Id}' candidate", issues);
            AddUnknownReferences(role.PreferredAgents, agentIds, $"Role '{role.Id}' preferred agent", issues);
            AddUnknownReferences(role.DisallowedAgents, agentIds, $"Role '{role.Id}' disallowed agent", issues);
            foreach (var preferredAgent in role.PreferredAgents)
                if (!role.Candidates.Contains(preferredAgent, StringComparer.OrdinalIgnoreCase))
                    issues.Add(new("PREFERRED_AGENT_NOT_CANDIDATE", $"Role '{role.Id}' marks '{preferredAgent}' as preferred, but it is not in the role's candidate list.", $"role_policy.roles.{role.Id}.preferred_agents"));
            foreach (var disallowedAgent in role.DisallowedAgents)
                if (role.Candidates.Contains(disallowedAgent, StringComparer.OrdinalIgnoreCase))
                    issues.Add(new("DISALLOWED_AGENT_IS_CANDIDATE", $"Role '{role.Id}' lists '{disallowedAgent}' as both a candidate and a disallowed endpoint.", $"role_policy.roles.{role.Id}.disallowed_agents"));
        }

        foreach (var chain in configuration.FallbackChains)
        {
            // The original collaboration-kit 0.2.0 template named the orchestrator
            // chain "coordinator" while the role itself is "orchestrator". Keep this
            // documented alias valid for existing workspaces.
            var isLegacyCoordinatorAlias =
                string.Equals(chain.Key, "coordinator", StringComparison.OrdinalIgnoreCase) &&
                roleIds.Contains("orchestrator");
            if (!roleIds.Contains(chain.Key) && !isLegacyCoordinatorAlias)
                issues.Add(new("FALLBACK_ROLE_MISSING", $"Fallback chain references unknown role '{chain.Key}'.", $"fallback_policy.chains.{chain.Key}"));
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var agentId in chain.Value)
            {
                if (!agentIds.Contains(agentId))
                    issues.Add(new("FALLBACK_AGENT_MISSING", $"Fallback chain '{chain.Key}' references unknown agent '{agentId}'.", $"fallback_policy.chains.{chain.Key}"));
                if (!seen.Add(agentId))
                    issues.Add(new("FALLBACK_DUPLICATE_AGENT", $"Fallback chain '{chain.Key}' contains '{agentId}' more than once.", $"fallback_policy.chains.{chain.Key}"));
            }
        }

        return issues;
    }

    private static void ValidateUniqueIds(IEnumerable<string> values, string kind, ICollection<ConfigurationValidationIssue> issues)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var id in values)
        {
            if (string.IsNullOrWhiteSpace(id) || !StableIdPattern.IsMatch(id))
                issues.Add(new("INVALID_STABLE_ID", $"Every {kind} ID must use lowercase letters, numbers and hyphens (2–64 characters).", kind));
            else if (!seen.Add(id))
                issues.Add(new("DUPLICATE_STABLE_ID", $"Duplicate {kind} ID '{id}'.", kind));
        }
    }

    private static void AddUnknownReferences(IEnumerable<string> references, HashSet<string> ids, string context, ICollection<ConfigurationValidationIssue> issues)
    {
        foreach (var reference in references.Where(x => !string.IsNullOrWhiteSpace(x)))
            if (!ids.Contains(reference))
                issues.Add(new("UNKNOWN_AGENT_REFERENCE", $"{context} references unknown agent '{reference}'."));
    }
}
