namespace AI.TeamHub.Domain.Configuration;

/// <summary>
/// Editable view of the M2-managed portions of .ai-team/CONFIG.yaml.
/// Values such as quota, availability and privacy are user-maintained declarations,
/// not live provider measurements.
/// </summary>
public sealed class TeamConfiguration
{
    public int SchemaVersion { get; set; } = 1;
    public string TeamName { get; set; } = "Project AI Team";
    public string OriginalContentHash { get; set; } = string.Empty;
    public string ConfigPath { get; set; } = string.Empty;
    public List<AgentSystemProfile> Agents { get; set; } = [];
    public List<ModelProfile> ModelProfiles { get; set; } = [];
    public List<RoleDefinition> Roles { get; set; } = [];
    public Dictionary<string, List<string>> FallbackChains { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public bool FallbackEnabled { get; set; } = true;
}

public sealed class AgentSystemProfile
{
    public string Id { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string Platform { get; set; } = "custom";
    public string Surface { get; set; } = "custom";
    public bool Enabled { get; set; } = true;
    public string ActiveModel { get; set; } = string.Empty;
    public string ModelFamily { get; set; } = "configurable";
    public string AccessMode { get; set; } = "manual";
    public string CanReadProjectFiles { get; set; } = "unknown";
    public string CanWriteProjectFiles { get; set; } = "unknown";
    public string CanRunTerminal { get; set; } = "unknown";
    public string CanCommitGit { get; set; } = "unknown";
    public string CanReadGitHub { get; set; } = "unknown";
    public string CanWriteGitHub { get; set; } = "unknown";
    public List<string> Capabilities { get; set; } = [];
    public string CapabilityScores { get; set; } = "needs-assessment";
    public string ReliabilityScore { get; set; } = "unknown";
    public string ContextFitScore { get; set; } = "unknown";
    public string ContextCapacity { get; set; } = "unknown";
    public string Availability { get; set; } = "needs-user-confirmation";
    public string QuotaStatus { get; set; } = "unknown";
    public string QuotaNote { get; set; } = string.Empty;
    public string PrivacyStatus { get; set; } = "needs-user-review";
    public string PrivacyClass { get; set; } = "unknown";
    public string LastVerifiedAt { get; set; } = string.Empty;
    public string Instructions { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
}

public sealed class ModelProfile
{
    public string Id { get; set; } = string.Empty;
    public string EndpointId { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public bool Enabled { get; set; } = true;
    public string Availability { get; set; } = "needs-user-confirmation";
    public string FreeTier { get; set; } = "unknown";
    public string QuotaStatus { get; set; } = "unknown";
    public string ContextCapacity { get; set; } = "unknown";
    public List<string> Capabilities { get; set; } = [];
    public string CapabilityScores { get; set; } = "needs-assessment";
    public string ReliabilityScore { get; set; } = "unknown";
    public string PrivacyStatus { get; set; } = "needs-user-review";
    public string Notes { get; set; } = string.Empty;
}

public sealed class RoleDefinition
{
    public string Id { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool Enabled { get; set; } = true;
    public List<string> Candidates { get; set; } = [];
    public List<string> PreferredAgents { get; set; } = [];
    public List<string> RequiredCapabilities { get; set; } = [];
    public List<string> DisallowedAgents { get; set; } = [];
    public List<string> AllowedDataSensitivity { get; set; } = [];
    public bool RequireIndependentReview { get; set; }
    public bool AllowFileChanges { get; set; }
    public bool CanExecuteCommands { get; set; }
    public bool RequireUserApproval { get; set; } = true;
}

public sealed record ConfigurationValidationIssue(string Code, string Message, string? Field = null);

public sealed record ConfigurationSaveResult(
    bool Succeeded,
    string? NewContentHash,
    string? BackupPath,
    IReadOnlyList<ConfigurationValidationIssue> Issues);
