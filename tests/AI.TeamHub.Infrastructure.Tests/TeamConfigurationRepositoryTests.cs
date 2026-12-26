using Xunit;
using System.IO.Compression;
using AI.TeamHub.Application.Services;
using AI.TeamHub.Domain.Configuration;
using AI.TeamHub.Infrastructure.Configuration;

namespace AI.TeamHub.Infrastructure.Tests;

public sealed class TeamConfigurationRepositoryTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "AI-Team-Hub-ConfigTests", Guid.NewGuid().ToString("N"));
    private readonly YamlTeamConfigurationRepository _repository = new();

    public TeamConfigurationRepositoryTests() => Directory.CreateDirectory(Path.Combine(_root, ".ai-team"));

    [Fact]
    public async Task LoadAsync_ReadsAgentModelsRolesAndFallbackChains()
    {
        await WriteConfigAsync(SampleConfiguration);

        var config = await _repository.LoadAsync(_root);

        Assert.Equal("Test Team", config.TeamName);
        Assert.Equal(2, config.Agents.Count);
        Assert.Equal("true", config.Agents[0].CanReadProjectFiles);
        Assert.Equal("only_if_attached_or_connected", config.Agents[1].CanReadProjectFiles);
        Assert.Single(config.ModelProfiles);
        Assert.Equal("developer", config.Roles.Single().Id);
        Assert.True(config.Roles.Single().RequireUserApproval);
        Assert.Equal(new[] { "codex-main", "opencode-main" }, config.FallbackChains["developer"]);
        Assert.False(string.IsNullOrWhiteSpace(config.OriginalContentHash));
    }

    [Fact]
    public async Task LoadAsync_ReadsTheEmbeddedStarterKitConfiguration()
    {
        var assembly = typeof(YamlTeamConfigurationRepository).Assembly;
        await using var resource = assembly.GetManifestResourceStream("AI.TeamHub.Infrastructure.Templates.ai-team-collaboration-kit-template.zip");
        Assert.NotNull(resource);
        using var archive = new ZipArchive(resource!, ZipArchiveMode.Read, leaveOpen: false);
        var entry = archive.GetEntry(".ai-team/CONFIG.yaml");
        Assert.NotNull(entry);
        await using (var entryStream = entry!.Open())
        await using (var output = File.Create(Path.Combine(_root, ".ai-team", "CONFIG.yaml")))
            await entryStream.CopyToAsync(output);

        var config = await _repository.LoadAsync(_root);

        Assert.Equal(6, config.Agents.Count);
        Assert.Equal(2, config.ModelProfiles.Count);
        Assert.Equal(13, config.Roles.Count);
        Assert.Equal(13, config.FallbackChains.Count);
        Assert.Contains("developer", config.FallbackChains.Keys);
        Assert.Contains("orchestrator", config.FallbackChains.Keys);
        Assert.All(config.Roles, role => Assert.True(role.RequireUserApproval));
        foreach (var role in config.Roles)
            Assert.All(config.FallbackChains[role.Id], endpointId => Assert.Contains(endpointId, role.Candidates));
        Assert.Empty(new TeamConfigurationService(_repository).Validate(config));
    }

    [Fact]
    public async Task SaveAsync_PreservesLegacyCoordinatorChainAliasForOrchestratorRole()
    {
        var assembly = typeof(YamlTeamConfigurationRepository).Assembly;
        await using var resource = assembly.GetManifestResourceStream("AI.TeamHub.Infrastructure.Templates.ai-team-collaboration-kit-template.zip");
        Assert.NotNull(resource);
        using var archive = new ZipArchive(resource!, ZipArchiveMode.Read, leaveOpen: false);
        var entry = archive.GetEntry(".ai-team/CONFIG.yaml");
        Assert.NotNull(entry);
        string yaml;
        await using (var entryStream = entry!.Open())
        using (var reader = new StreamReader(entryStream))
            yaml = await reader.ReadToEndAsync();

        // Simulate an already initialized 0.2.0 workspace whose role is named
        // "orchestrator" but whose matching fallback chain is named "coordinator".
        var fallbackIndex = yaml.IndexOf("fallback_policy:", StringComparison.Ordinal);
        Assert.True(fallbackIndex >= 0);
        var beforeFallback = yaml[..fallbackIndex];
        var afterFallback = yaml[fallbackIndex..];
        var chainIndex = afterFallback.IndexOf("    orchestrator:", StringComparison.Ordinal);
        Assert.True(chainIndex >= 0);
        afterFallback = afterFallback[..chainIndex] + "    coordinator:" + afterFallback[(chainIndex + "    orchestrator:".Length)..];
        await WriteConfigAsync(beforeFallback + afterFallback);

        var config = await _repository.LoadAsync(_root);
        Assert.Contains("coordinator", config.FallbackChains.Keys);
        Assert.DoesNotContain("orchestrator", config.FallbackChains.Keys);
        var service = new TeamConfigurationService(_repository);
        Assert.DoesNotContain(service.Validate(config), x => x.Code == "FALLBACK_ROLE_MISSING");
        config.TeamName = "Updated Legacy Team";

        var result = await service.SaveAsync(_root, config);

        Assert.True(result.Succeeded, string.Join(Environment.NewLine, result.Issues.Select(x => x.Message)));
        var saved = await File.ReadAllTextAsync(Path.Combine(_root, ".ai-team", "CONFIG.yaml"));
        var fallbackPolicyIndex = saved.IndexOf("fallback_policy:", StringComparison.Ordinal);
        Assert.True(fallbackPolicyIndex >= 0, "The saved configuration must retain fallback_policy.");

        // The orchestrator role must remain under role_policy.roles. Only the
        // fallback chain key uses the legacy coordinator alias. Scope these
        // assertions to fallback_policy so the valid role entry is not mistaken
        // for an incorrectly serialized fallback chain.
        var rolePolicyIndex = saved.IndexOf(
            "\nrole_policy:",
            fallbackPolicyIndex,
            StringComparison.Ordinal);

        Assert.True(rolePolicyIndex > fallbackPolicyIndex);

        var savedFallbackPolicy = saved[fallbackPolicyIndex..rolePolicyIndex];

        Assert.Contains("    coordinator:", savedFallbackPolicy);
        Assert.DoesNotContain("    orchestrator:", savedFallbackPolicy);

        var savedRolePolicy = saved[rolePolicyIndex..];
        Assert.Contains("    orchestrator:", savedRolePolicy);
        Assert.Contains("    coordinator:", savedFallbackPolicy);
        Assert.DoesNotContain("    orchestrator:", savedFallbackPolicy);

        var reloaded = await _repository.LoadAsync(_root);
        Assert.Contains(reloaded.Roles, role => role.Id == "orchestrator");
        Assert.Contains("coordinator", reloaded.FallbackChains.Keys);
        Assert.DoesNotContain("orchestrator", reloaded.FallbackChains.Keys);
        Assert.Equal(config.FallbackChains["coordinator"], reloaded.FallbackChains["coordinator"]);
    }

    [Fact]
    public async Task SaveAsync_UpdatesManagedSections_PreservesOtherSections_AndCreatesBackup()
    {
        var extendedConfiguration = SampleConfiguration
            .Replace("    privacy_status: needs-user-review\n  - id: opencode-main", "    privacy_status: needs-user-review\n    future_agent_metadata:\n      region: eu-west\n    future_agent_rules:\n    - rule_id: keep-this-rule\n      enabled: true\n  - id: opencode-main", StringComparison.Ordinal)
            .Replace("    context_capacity: unknown\nrole_policy:", "    context_capacity: unknown\n    future_model_metadata:\n      vendor_flag: enabled\nrole_policy:", StringComparison.Ordinal)
            .Replace("      preferred_agents: [codex-main]\nfallback_policy:", "      preferred_agents: [codex-main]\n      future_role_metadata:\n        review_level: strict\nfallback_policy:", StringComparison.Ordinal);
        await WriteConfigAsync(extendedConfiguration);
        var config = await _repository.LoadAsync(_root);
        config.TeamName = "Updated Team";
        config.Agents[0].Label = "Codex Pro";
        config.Agents[0].Capabilities = ["backend-implementation", "testing"];
        config.FallbackChains["developer"] = ["opencode-main", "codex-main"];
        config.FallbackEnabled = false;
        config.Roles[0].RequireIndependentReview = true;

        var result = await _repository.SaveAsync(_root, config, config.OriginalContentHash);

        Assert.True(result.Succeeded, string.Join(Environment.NewLine, result.Issues.Select(x => x.Message)));
        Assert.NotNull(result.BackupPath);
        Assert.True(File.Exists(result.BackupPath));
        Assert.Contains("team_name: \"Test Team\"", await File.ReadAllTextAsync(result.BackupPath));
        var savedText = await File.ReadAllTextAsync(Path.Combine(_root, ".ai-team", "CONFIG.yaml"));
        Assert.Contains("operating_policy:", savedText);
        Assert.Contains("direct_ai_to_ai_apis: false", savedText);
        Assert.Contains("approval_gates:", savedText);
        Assert.Contains("production_deployment: user", savedText);
        Assert.Contains("future_agent_metadata:", savedText);
        Assert.Contains("region: eu-west", savedText);
        Assert.Contains("future_agent_rules:", savedText);
        Assert.Contains("rule_id: keep-this-rule", savedText);
        Assert.Contains("future_model_metadata:", savedText);
        Assert.Contains("vendor_flag: enabled", savedText);
        Assert.Contains("future_role_metadata:", savedText);
        Assert.Contains("review_level: strict", savedText);
        Assert.Contains("team_name:", savedText);
        Assert.Contains("display_name:", savedText);

        var reloaded = await _repository.LoadAsync(_root);
        Assert.Equal("Updated Team", reloaded.TeamName);
        Assert.Equal("Codex Pro", reloaded.Agents[0].Label);
        Assert.Equal(new[] { "opencode-main", "codex-main" }, reloaded.FallbackChains["developer"]);
        Assert.True(reloaded.Roles[0].RequireIndependentReview);
        Assert.True(reloaded.Roles[0].RequireUserApproval);
        Assert.False(reloaded.FallbackEnabled);
        Assert.Equal(new[] { "backend-implementation", "testing" }, reloaded.Agents[0].Capabilities);
    }


    [Fact]
    public async Task SaveAsync_HandlesCrLfAndCreatesMissingNestedSections()
    {
        var initial = "schema_version: 1\nteam_name: \"Test Team\"\noperating_policy:\n  direct_ai_to_ai_apis: false\n";
        await WriteConfigAsync(initial);
        var config = await _repository.LoadAsync(_root);
        config.TeamName = "Updated CRLF Team";
        config.Roles.Add(new RoleDefinition
        {
            Id = "developer",
            DisplayName = "Developer",
            Candidates = ["codex-main"]
        });
        config.Agents.Add(new AgentSystemProfile { Id = "codex-main", Label = "Codex", Platform = "codex" });
        config.FallbackChains["developer"] = ["codex-main"];

        // Rewrite the source with CRLF after loading to exercise concurrency detection too.
        var crlf = initial.Replace("\n", "\r\n", StringComparison.Ordinal);
        await File.WriteAllTextAsync(Path.Combine(_root, ".ai-team", "CONFIG.yaml"), crlf);
        config.OriginalContentHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(crlf)));

        var result = await _repository.SaveAsync(_root, config, config.OriginalContentHash);

        Assert.True(result.Succeeded, string.Join(Environment.NewLine, result.Issues.Select(x => x.Message)));
        var saved = await File.ReadAllTextAsync(Path.Combine(_root, ".ai-team", "CONFIG.yaml"));
        Assert.DoesNotContain("\r\r\n", saved);
        Assert.Contains("operating_policy:", saved);
        Assert.Contains("role_policy:", saved);
        Assert.Contains("fallback_policy:", saved);
        var reloaded = await _repository.LoadAsync(_root);
        Assert.Equal("Updated CRLF Team", reloaded.TeamName);
        Assert.Equal(new[] { "codex-main" }, reloaded.FallbackChains["developer"]);
    }

    [Fact]
    public async Task SaveAsync_RefusesToOverwriteExternalChanges()
    {
        await WriteConfigAsync(SampleConfiguration);
        var config = await _repository.LoadAsync(_root);
        config.TeamName = "My edit";
        var configPath = Path.Combine(_root, ".ai-team", "CONFIG.yaml");
        await File.AppendAllTextAsync(configPath, "\nexternal_note: keep-me\n");

        var result = await _repository.SaveAsync(_root, config, config.OriginalContentHash);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Issues, x => x.Code == "CONFIG_CHANGED_EXTERNALLY");
        Assert.Contains("external_note: keep-me", await File.ReadAllTextAsync(configPath));
        Assert.False(Directory.Exists(Path.Combine(_root, ".ai-team", "backups")));
    }

    [Fact]
    public void Validator_ReportsDuplicateIdsAndUnknownReferences()
    {
        var config = new TeamConfiguration
        {
            Agents = [new AgentSystemProfile { Id = "codex-main", Label = "Codex" }],
            ModelProfiles = [new ModelProfile { Id = "model-one", EndpointId = "missing-agent", DisplayName = "Model" }],
            Roles = [new RoleDefinition { Id = "developer", DisplayName = "Developer", Candidates = ["missing-agent"] }],
            FallbackChains = new Dictionary<string, List<string>> { ["developer"] = ["missing-agent"] }
        };
        config.Agents.Add(new AgentSystemProfile { Id = "codex-main", Label = "Duplicate" });

        var issues = new TeamConfigurationService(_repository).Validate(config);

        Assert.Contains(issues, x => x.Code == "DUPLICATE_STABLE_ID");
        Assert.Contains(issues, x => x.Code == "MODEL_ENDPOINT_MISSING");
        Assert.Contains(issues, x => x.Code == "UNKNOWN_AGENT_REFERENCE");
        Assert.Contains(issues, x => x.Code == "FALLBACK_AGENT_MISSING");
    }

    [Fact]
    public void Validator_RequiresPreferredAgentToBeAnEligibleCandidate()
    {
        var config = new TeamConfiguration
        {
            Agents =
            [
                new AgentSystemProfile { Id = "codex-main", Label = "Codex", Platform = "codex" },
                new AgentSystemProfile { Id = "opencode-main", Label = "OpenCode", Platform = "opencode" }
            ],
            Roles =
            [
                new RoleDefinition
                {
                    Id = "developer",
                    DisplayName = "Developer",
                    Candidates = ["codex-main"],
                    PreferredAgents = ["opencode-main"]
                }
            ]
        };

        var issues = new TeamConfigurationService(_repository).Validate(config);

        Assert.Contains(issues, x => x.Code == "PREFERRED_AGENT_NOT_CANDIDATE");
    }

    [Fact]
    public void Validator_RejectsAnAgentListedAsBothCandidateAndDisallowed()
    {
        var config = new TeamConfiguration
        {
            Agents = [new AgentSystemProfile { Id = "codex-main", Label = "Codex", Platform = "codex" }],
            Roles =
            [
                new RoleDefinition
                {
                    Id = "developer",
                    DisplayName = "Developer",
                    Candidates = ["codex-main"],
                    DisallowedAgents = ["codex-main"]
                }
            ]
        };

        var issues = new TeamConfigurationService(_repository).Validate(config);

        Assert.Contains(issues, x => x.Code == "DISALLOWED_AGENT_IS_CANDIDATE");
    }

    [Fact]
    public void Validator_RequiresEnabledRolesToHaveAtLeastOneCandidate()
    {
        var config = new TeamConfiguration
        {
            Agents = [new AgentSystemProfile { Id = "codex-main", Label = "Codex", Platform = "codex" }],
            Roles = [new RoleDefinition { Id = "developer", DisplayName = "Developer", Enabled = true }]
        };

        var issues = new TeamConfigurationService(_repository).Validate(config);

        Assert.Contains(issues, x => x.Code == "ROLE_CANDIDATES_REQUIRED");
    }

    [Fact]
    public void Validator_RejectsActiveModelProfileFromAnotherEndpoint_ButAllowsLegacyFreeText()
    {
        var config = new TeamConfiguration
        {
            Agents =
            [
                new AgentSystemProfile { Id = "codex-main", Label = "Codex", Platform = "codex", ActiveModel = "opencode-model" },
                new AgentSystemProfile { Id = "opencode-main", Label = "OpenCode", Platform = "opencode", ActiveModel = "DeepSeek V4.1 Flash" }
            ],
            ModelProfiles =
            [
                new ModelProfile { Id = "opencode-model", EndpointId = "opencode-main", DisplayName = "DeepSeek V4.1 Flash" }
            ]
        };

        var issues = new TeamConfigurationService(_repository).Validate(config);

        Assert.Single(issues, x => x.Code == "ACTIVE_MODEL_ENDPOINT_MISMATCH");
        Assert.DoesNotContain(issues, x => x.Code == "MODEL_NAME_REQUIRED");
    }

    private Task WriteConfigAsync(string content) => File.WriteAllTextAsync(Path.Combine(_root, ".ai-team", "CONFIG.yaml"), content);

    public void Dispose()
    {
        try { if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true); }
        catch { /* Temp cleanup must not hide test results. */ }
    }

    private const string SampleConfiguration = """
schema_version: 1
team_name: "Test Team"
source_of_truth:
  provider: github
  repository: "sample/project"
  default_branch: main
operating_policy:
  orchestration: dynamic
  direct_ai_to_ai_apis: false
agents:
  - id: codex-main
    label: "OpenAI Codex"
    platform: codex
    surface: desktop_or_cli
    enabled: true
    active_model: "Codex Pro"
    model_family: OpenAI
    can_read_project_files: true
    can_write_project_files: true
    can_run_terminal: true
    can_commit_git: true
    can_read_github: true
    can_write_github: true
    availability: available
    quota_status: unknown
    privacy_status: needs-user-review
  - id: opencode-main
    label: OpenCode
    platform: opencode
    surface: desktop_or_cli
    enabled: true
    active_model: DeepSeek
    model_family: configurable
    can_read_project_files: "only_if_attached_or_connected"
    can_write_project_files: true
    can_run_terminal: true
    can_commit_git: true
    can_read_github: true
    can_write_github: true
    availability: available
    quota_status: unknown
    privacy_status: needs-user-review
model_profiles:
  - id: deepseek-flash
    endpoint_id: opencode-main
    display_name: "DeepSeek Flash"
    provider: DeepSeek
    enabled: true
    availability: available
    free_tier: free
    quota_status: unknown
    context_capacity: unknown
role_policy:
  coordinator_selection: best_available_by_task_fit
  roles:
    developer:
      candidates: [codex-main, opencode-main]
      preferred_agents: [codex-main]
fallback_policy:
  enabled: true
  order_status: needs-user-confirmation
  trigger_events: [quota_exhausted, provider_outage]
  chains:
    developer:
      - codex-main
      - opencode-main
approval_gates:
  production_deployment: user
""";
}
