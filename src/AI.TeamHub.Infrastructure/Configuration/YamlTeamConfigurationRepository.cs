using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using AI.TeamHub.Application.Abstractions;
using AI.TeamHub.Domain.Configuration;
using YamlDotNet.Serialization;

namespace AI.TeamHub.Infrastructure.Configuration;

/// <summary>
/// Reads and updates the M2-managed sections of .ai-team/CONFIG.yaml.
/// Updates are surgical: unrelated top-level configuration blocks are left as their
/// original text, and a timestamped backup is created before replacement.
/// </summary>
public sealed class YamlTeamConfigurationRepository : ITeamConfigurationRepository
{
    private const string CollaborationDirectory = ".ai-team";
    private const string ConfigurationFileName = "CONFIG.yaml";
    private readonly IDeserializer _deserializer = new DeserializerBuilder()
        .IgnoreUnmatchedProperties()
        .Build();
    private readonly ISerializer _serializer = new SerializerBuilder()
        .Build();

    public async Task<TeamConfiguration> LoadAsync(string projectPath, CancellationToken cancellationToken = default)
    {
        var configPath = GetConfigPath(projectPath);
        if (!File.Exists(configPath))
            throw new FileNotFoundException("The selected project does not contain .ai-team/CONFIG.yaml.", configPath);

        var yaml = await File.ReadAllTextAsync(configPath, cancellationToken);
        ConfigurationFileDto dto;
        try
        {
            dto = _deserializer.Deserialize<ConfigurationFileDto>(yaml)
                  ?? throw new InvalidDataException("CONFIG.yaml is empty or has no YAML document.");
        }
        catch (Exception ex) when (ex is YamlDotNet.Core.YamlException or InvalidOperationException or ArgumentException)
        {
            throw new InvalidDataException($"CONFIG.yaml could not be parsed: {ex.Message}", ex);
        }

        var config = new TeamConfiguration
        {
            SchemaVersion = dto.SchemaVersion,
            TeamName = dto.TeamName ?? string.Empty,
            OriginalContentHash = ComputeHash(yaml),
            ConfigPath = configPath,
            Agents = (dto.Agents ?? []).Where(x => x is not null).Select(x => MapAgent(x!)).ToList(),
            ModelProfiles = (dto.ModelProfiles ?? []).Where(x => x is not null).Select(x => MapModel(x!)).ToList(),
            Roles = (dto.RolePolicy?.Roles ?? new Dictionary<string, RoleYamlDto?>())
                .Where(x => !string.IsNullOrWhiteSpace(x.Key) && x.Value is not null)
                .Select(x => MapRole(x.Key, x.Value!)).ToList(),
            FallbackChains = (dto.FallbackPolicy?.Chains ?? new Dictionary<string, List<string>?>())
                .Where(x => !string.IsNullOrWhiteSpace(x.Key))
                .ToDictionary(x => x.Key, x => x.Value ?? [], StringComparer.OrdinalIgnoreCase),
            FallbackEnabled = dto.FallbackPolicy?.Enabled ?? true
        };

        foreach (var role in config.Roles)
        {
            var hasLegacyOrchestratorAlias =
                string.Equals(role.Id, "orchestrator", StringComparison.OrdinalIgnoreCase) &&
                config.FallbackChains.ContainsKey("coordinator");
            if (!hasLegacyOrchestratorAlias)
                config.FallbackChains.TryAdd(role.Id, []);
        }

        return config;
    }

    public async Task<ConfigurationSaveResult> SaveAsync(
        string projectPath,
        TeamConfiguration configuration,
        string expectedContentHash,
        CancellationToken cancellationToken = default)
    {
        var configPath = GetConfigPath(projectPath);
        if (!File.Exists(configPath))
            return Failed("CONFIG_MISSING", "CONFIG.yaml no longer exists. Reopen the workspace before saving.");

        var lockPath = configPath + ".ai-team-hub.lock";
        try
        {
            var lockAttributes = File.GetAttributes(lockPath);
            if ((lockAttributes & FileAttributes.ReparsePoint) != 0 || (lockAttributes & FileAttributes.Directory) != 0)
                return Failed("LOCK_PATH_UNSAFE", "The configuration lock path is a symbolic link, reparse point or directory. Save was blocked.");
        }
        catch (FileNotFoundException) { }
        catch (DirectoryNotFoundException) { }

        await using var fileLock = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);

        var originalText = await File.ReadAllTextAsync(configPath, cancellationToken);
        var currentHash = ComputeHash(originalText);
        if (!string.Equals(currentHash, expectedContentHash, StringComparison.OrdinalIgnoreCase))
            return Failed("CONFIG_CHANGED_EXTERNALLY", "CONFIG.yaml changed after it was loaded. Reload the configuration and reapply your edits; the external changes were not overwritten.");

        string updatedText;
        try
        {
            updatedText = UpdateManagedSections(originalText, configuration);
            // Validate the generated result before touching the user's file.
            _ = _deserializer.Deserialize<ConfigurationFileDto>(updatedText)
                ?? throw new InvalidDataException("The generated configuration could not be read back.");
        }
        catch (Exception ex) when (ex is YamlDotNet.Core.YamlException or InvalidOperationException or ArgumentException or InvalidDataException)
        {
            return Failed("CONFIG_SERIALIZATION_FAILED", $"Could not generate a valid CONFIG.yaml: {ex.Message}");
        }

        var backupDirectory = Path.Combine(Path.GetDirectoryName(configPath)!, "backups");
        Directory.CreateDirectory(backupDirectory);
        if ((File.GetAttributes(backupDirectory) & FileAttributes.ReparsePoint) != 0)
            return Failed("BACKUP_PATH_UNSAFE", "The .ai-team/backups directory is a symbolic link or reparse point. Save was blocked.");
        var backupPath = Path.Combine(backupDirectory, $"CONFIG-{DateTimeOffset.UtcNow:yyyyMMdd'T'HHmmssfff'Z'}-{Guid.NewGuid():N}.yaml");
        var temporaryPath = configPath + $".{Guid.NewGuid():N}.tmp";

        try
        {
            await File.WriteAllTextAsync(temporaryPath, updatedText, new UTF8Encoding(false), cancellationToken);
            // A second check narrows the external-edit race between initial read and replace.
            var latestText = await File.ReadAllTextAsync(configPath, cancellationToken);
            if (!string.Equals(ComputeHash(latestText), expectedContentHash, StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(temporaryPath);
                return Failed("CONFIG_CHANGED_EXTERNALLY", "CONFIG.yaml changed while the save was being prepared. Nothing was replaced; reload before saving.");
            }

            File.Copy(configPath, backupPath, overwrite: false);
            File.Move(temporaryPath, configPath, overwrite: true);
            var newHash = ComputeHash(updatedText);
            configuration.OriginalContentHash = newHash;
            configuration.ConfigPath = configPath;
            return new ConfigurationSaveResult(true, newHash, backupPath, []);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
            return Failed("CONFIG_SAVE_FAILED", $"Could not save CONFIG.yaml: {ex.Message}");
        }
    }

    private string UpdateManagedSections(string originalText, TeamConfiguration configuration)
    {
        var newline = originalText.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var lines = originalText.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').ToList();

        // Keep unrecognized fields from the existing entries. This lets a newer
        // collaboration-kit schema add metadata without an older Hub build deleting it.
        var unknownAgentFields = ExtractUnknownSequenceFields(lines, "agents", AgentKnownYamlKeys);
        var unknownModelFields = ExtractUnknownSequenceFields(lines, "model_profiles", ModelKnownYamlKeys);
        var unknownRoleFields = ExtractUnknownRoleFields(lines);

        var agents = configuration.Agents.Select(ToYaml).ToList();
        var models = configuration.ModelProfiles.Select(ToYaml).ToList();
        var roles = configuration.Roles.ToDictionary(x => x.Id, ToYaml, StringComparer.Ordinal);
        // Keep every configured chain, including legacy aliases/orphaned extension keys.
        // Add an empty chain for roles that do not yet have one; never discard a chain
        // merely because its key is not a current role ID.
        var chains = configuration.FallbackChains.ToDictionary(
            x => x.Key,
            x => x.Value ?? [],
            StringComparer.Ordinal);
        foreach (var role in configuration.Roles)
        {
            var hasLegacyOrchestratorAlias =
                string.Equals(role.Id, "orchestrator", StringComparison.OrdinalIgnoreCase) &&
                chains.ContainsKey("coordinator");
            if (!hasLegacyOrchestratorAlias)
                chains.TryAdd(role.Id, []);
        }

        var serializedAgents = PreserveUnknownSequenceFields(SerializeSection("agents", agents, 2, newline), unknownAgentFields, 2);
        var serializedModels = PreserveUnknownSequenceFields(SerializeSection("model_profiles", models, 2, newline), unknownModelFields, 2);
        var serializedRoles = PreserveUnknownMappingFields(SerializeNestedSection("roles", roles, 2, 4, newline), unknownRoleFields, 4);

        ReplaceTopLevel(lines, "agents", serializedAgents);
        ReplaceTopLevel(lines, "model_profiles", serializedModels);
        ReplaceNested(lines, "role_policy", "roles", serializedRoles);
        ReplaceNested(lines, "fallback_policy", "chains", SerializeNestedSection("chains", chains, 2, 4, newline));

        // Team name is scalar and safely replaced without regenerating the rest of the document.
        ReplaceScalar(lines, 0, "team_name", SerializeScalar(configuration.TeamName));
        // Preserve every unrelated policy key. Only the user-editable enabled flag is patched.
        ReplaceScalar(lines, 2, "enabled", configuration.FallbackEnabled ? "true" : "false", parentKey: "fallback_policy");

        var result = string.Join(newline, lines);
        if (!result.EndsWith(newline, StringComparison.Ordinal)) result += newline;
        return result;
    }

    private static readonly HashSet<string> AgentKnownYamlKeys = new(StringComparer.Ordinal)
    {
        "id", "label", "platform", "surface", "enabled", "active_model", "model_family", "access_mode",
        "can_read_project_files", "can_write_project_files", "can_run_terminal", "can_commit_git",
        "can_read_github", "can_write_github", "capabilities", "capability_scores", "reliability_score",
        "context_fit_score", "context_capacity", "availability", "quota_status", "quota_note",
        "privacy_status", "privacy_class", "last_verified_at", "instructions", "notes"
    };

    private static readonly HashSet<string> ModelKnownYamlKeys = new(StringComparer.Ordinal)
    {
        "id", "endpoint_id", "display_name", "provider", "enabled", "availability", "free_tier",
        "quota_status", "context_capacity", "capabilities", "capability_scores", "reliability_score",
        "privacy_status", "notes"
    };

    private static readonly HashSet<string> RoleKnownYamlKeys = new(StringComparer.Ordinal)
    {
        "display_name", "description", "enabled", "candidates", "preferred_agents", "required_capabilities",
        "disallowed_agents", "allowed_data_sensitivity", "require_independent_review", "allow_file_changes",
        "can_execute_commands", "require_user_approval"
    };

    private static Dictionary<string, List<string>> ExtractUnknownSequenceFields(
        List<string> lines,
        string sectionKey,
        HashSet<string> knownKeys)
    {
        var result = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var sectionStart = FindBlockStart(lines, 0, sectionKey, 0, lines.Count);
        if (sectionStart < 0) return result;
        var sectionEnd = FindBlockEnd(lines, sectionStart, 0, lines.Count);

        for (var itemStart = sectionStart + 1; itemStart < sectionEnd;)
        {
            if (!TryReadSequenceItemId(lines[itemStart], 2, out var id))
            {
                itemStart++;
                continue;
            }

            var itemEnd = FindBlockEnd(lines, itemStart, 2, sectionEnd);
            var unknownLines = ExtractUnknownDirectProperties(lines, itemStart + 1, itemEnd, 4, knownKeys);
            if (unknownLines.Count > 0) result[id] = unknownLines;
            itemStart = Math.Max(itemEnd, itemStart + 1);
        }

        return result;
    }

    private static Dictionary<string, List<string>> ExtractUnknownRoleFields(List<string> lines)
    {
        var result = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var rolePolicyStart = FindBlockStart(lines, 0, "role_policy", 0, lines.Count);
        if (rolePolicyStart < 0) return result;
        var rolePolicyEnd = FindBlockEnd(lines, rolePolicyStart, 0, lines.Count);
        var rolesStart = FindBlockStart(lines, 2, "roles", rolePolicyStart + 1, rolePolicyEnd);
        if (rolesStart < 0) return result;
        var rolesEnd = FindBlockEnd(lines, rolesStart, 2, rolePolicyEnd);

        for (var roleStart = rolesStart + 1; roleStart < rolesEnd;)
        {
            if (!TryReadMappingKey(lines[roleStart], 4, out var roleId))
            {
                roleStart++;
                continue;
            }

            var roleEnd = FindBlockEnd(lines, roleStart, 4, rolesEnd);
            var unknownLines = ExtractUnknownDirectProperties(lines, roleStart + 1, roleEnd, 6, RoleKnownYamlKeys);
            if (unknownLines.Count > 0) result[roleId] = unknownLines;
            roleStart = Math.Max(roleEnd, roleStart + 1);
        }

        return result;
    }

    private static List<string> ExtractUnknownDirectProperties(
        IReadOnlyList<string> lines,
        int start,
        int end,
        int propertyIndent,
        HashSet<string> knownKeys)
    {
        var result = new List<string>();
        for (var index = start; index < end;)
        {
            if (!TryReadMappingKey(lines[index], propertyIndent, out var key))
            {
                index++;
                continue;
            }

            var propertyEnd = index + 1;
            while (propertyEnd < end && !TryReadMappingKey(lines[propertyEnd], propertyIndent, out _))
                propertyEnd++;

            if (!knownKeys.Contains(key))
                for (var line = index; line < propertyEnd; line++) result.Add(lines[line]);

            index = propertyEnd;
        }
        return result;
    }

    private static string PreserveUnknownSequenceFields(
        string serializedSection,
        IReadOnlyDictionary<string, List<string>> unknownFields,
        int itemIndent)
    {
        if (unknownFields.Count == 0) return serializedSection;
        var lines = NormalizeLines(serializedSection);
        for (var index = 0; index < lines.Count; index++)
        {
            if (!TryReadSequenceItemId(lines[index], itemIndent, out var id) || !unknownFields.TryGetValue(id, out var fields)) continue;
            var itemEnd = index + 1;
            while (itemEnd < lines.Count && !TryReadSequenceItemId(lines[itemEnd], itemIndent, out _)) itemEnd++;
            lines.InsertRange(itemEnd, fields);
            index = itemEnd + fields.Count - 1;
        }
        return string.Join("\n", lines);
    }

    private static string PreserveUnknownMappingFields(
        string serializedSection,
        IReadOnlyDictionary<string, List<string>> unknownFields,
        int itemIndent)
    {
        if (unknownFields.Count == 0) return serializedSection;
        var lines = NormalizeLines(serializedSection);
        for (var index = 0; index < lines.Count; index++)
        {
            if (!TryReadMappingKey(lines[index], itemIndent, out var id) || !unknownFields.TryGetValue(id, out var fields)) continue;
            var itemEnd = index + 1;
            while (itemEnd < lines.Count && !TryReadMappingKey(lines[itemEnd], itemIndent, out _)) itemEnd++;
            lines.InsertRange(itemEnd, fields);
            index = itemEnd + fields.Count - 1;
        }
        return string.Join("\n", lines);
    }

    private static List<string> NormalizeLines(string text) =>
        text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').ToList();

    private static bool TryReadSequenceItemId(string line, int indent, out string id)
    {
        id = string.Empty;
        if (line.Length < indent + 4 || line.TakeWhile(char.IsWhiteSpace).Count() != indent) return false;
        var trimmed = line[indent..];
        if (!trimmed.StartsWith("- id:", StringComparison.Ordinal)) return false;
        id = UnquoteYamlScalar(trimmed[5..].Trim());
        return id.Length > 0;
    }

    private static bool TryReadMappingKey(string line, int indent, out string key)
    {
        key = string.Empty;
        if (line.Length == 0 || line.TakeWhile(char.IsWhiteSpace).Count() != indent) return false;
        var trimmed = line[indent..];
        if (trimmed.Length == 0 || trimmed.StartsWith('#') || trimmed.StartsWith("- ", StringComparison.Ordinal)) return false;
        var colon = trimmed.IndexOf(':');
        if (colon <= 0) return false;
        key = UnquoteYamlScalar(trimmed[..colon].Trim());
        return key.Length > 0;
    }

    private static string UnquoteYamlScalar(string value) =>
        value.Trim().Trim('"', '\'');

    private string SerializeSection<T>(string key, T value, int indent, string newline)
    {
        var serialized = _serializer.Serialize(value).TrimEnd('\r', '\n');
        var indentation = new string(' ', indent);
        var body = string.Join(newline, serialized.Split('\n').Select(line => indentation + line.TrimEnd('\r')));
        return key + ":" + newline + body;
    }

    private string SerializeNestedSection<T>(string key, T value, int keyIndent, int bodyIndent, string newline)
    {
        var serialized = _serializer.Serialize(value).TrimEnd('\r', '\n');
        var keyPrefix = new string(' ', keyIndent);
        var bodyPrefix = new string(' ', bodyIndent);
        var body = string.Join(newline, serialized.Split('\n').Select(line => bodyPrefix + line.TrimEnd('\r')));
        return keyPrefix + key + ":" + newline + body;
    }

    private static void ReplaceTopLevel(List<string> lines, string key, string replacement) =>
        ReplaceBlock(lines, 0, key, replacement, 0, lines.Count);

    private static void ReplaceNested(List<string> lines, string parentKey, string childKey, string replacement)
    {
        var parentStart = FindBlockStart(lines, 0, parentKey, 0, lines.Count);
        if (parentStart < 0)
        {
            lines.Add(parentKey + ":");
            lines.AddRange(replacement.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'));
            return;
        }

        var parentEnd = FindBlockEnd(lines, parentStart, 0, lines.Count);
        ReplaceBlock(lines, 2, childKey, replacement, parentStart + 1, parentEnd);
    }

    private static void ReplaceBlock(List<string> lines, int indent, string key, string replacement, int rangeStart, int rangeEnd)
    {
        var start = FindBlockStart(lines, indent, key, rangeStart, rangeEnd);
        if (start < 0)
        {
            if (indent == 0)
            {
                lines.AddRange(replacement.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'));
                return;
            }

            var insertAt = FindBlockEnd(lines, rangeStart - 1, indent - 2, rangeEnd);
            lines.InsertRange(insertAt, replacement.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'));
            return;
        }

        var end = FindBlockEnd(lines, start, indent, rangeEnd);
        lines.RemoveRange(start, end - start);
        lines.InsertRange(start, replacement.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'));
    }

    private static int FindBlockStart(IReadOnlyList<string> lines, int indent, string key, int rangeStart, int rangeEnd)
    {
        var expectedPrefix = new string(' ', indent);
        var pattern = new Regex("^" + Regex.Escape(expectedPrefix + key) + @":(?:\s*#.*)?\s*$", RegexOptions.CultureInvariant);
        for (var i = Math.Max(0, rangeStart); i < Math.Min(lines.Count, rangeEnd); i++)
            if (pattern.IsMatch(lines[i])) return i;
        return -1;
    }

    private static int FindBlockEnd(IReadOnlyList<string> lines, int start, int indent, int rangeEnd)
    {
        for (var i = start + 1; i < Math.Min(lines.Count, rangeEnd); i++)
        {
            var line = lines[i];
            if (string.IsNullOrWhiteSpace(line)) continue;
            var currentIndent = line.Length - line.TrimStart().Length;
            var trimmed = line.TrimStart();
            if (trimmed.StartsWith('#'))
            {
                if (currentIndent <= indent) return i;
                continue;
            }
            if (currentIndent <= indent) return i;
        }
        return Math.Min(lines.Count, rangeEnd);
    }

    private static void ReplaceScalar(List<string> lines, int indent, string key, string value, string? parentKey = null)
    {
        var start = 0;
        var end = lines.Count;
        if (parentKey is not null)
        {
            start = FindBlockStart(lines, 0, parentKey, 0, lines.Count);
            if (start < 0) return;
            end = FindBlockEnd(lines, start, 0, lines.Count);
        }
        var prefix = new string(' ', indent);
        var pattern = new Regex("^" + Regex.Escape(prefix + key) + @":(?:\s*.*)?$", RegexOptions.CultureInvariant);
        for (var i = start; i < end; i++)
        {
            if (!pattern.IsMatch(lines[i])) continue;
            lines[i] = prefix + key + ": " + value;
            return;
        }
        if (parentKey is null) lines.Insert(0, prefix + key + ": " + value);
        else lines.Insert(end, prefix + key + ": " + value);
    }

    private static string SerializeScalar(string value) => new SerializerBuilder().Build().Serialize(value).TrimEnd('\r', '\n');

    private static string GetConfigPath(string projectPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectPath);
        var root = Path.GetFullPath(projectPath.Trim());
        if (!Directory.Exists(root)) throw new DirectoryNotFoundException($"Project folder does not exist: {root}");
        var collaborationRoot = Path.Combine(root, CollaborationDirectory);
        if (Directory.Exists(collaborationRoot) && (File.GetAttributes(collaborationRoot) & FileAttributes.ReparsePoint) != 0)
            throw new UnauthorizedAccessException("The .ai-team directory is a symbolic link or reparse point. Editing through it is blocked for safety.");
        var configPath = Path.Combine(collaborationRoot, ConfigurationFileName);
        if (File.Exists(configPath) && (File.GetAttributes(configPath) & FileAttributes.ReparsePoint) != 0)
            throw new UnauthorizedAccessException("CONFIG.yaml is a symbolic link or reparse point. Editing it is blocked for safety.");
        return configPath;
    }

    private static ConfigurationSaveResult Failed(string code, string message) =>
        new(false, null, null, [new ConfigurationValidationIssue(code, message)]);

    private static string ComputeHash(string content) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content)));

    private static string ScalarText(object? value, string fallback = "") => value switch
    {
        null => fallback,
        bool boolean => boolean ? "true" : "false",
        _ => Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? fallback
    };

    private static AgentSystemProfile MapAgent(AgentYamlDto dto) => new()
    {
        Id = dto.Id ?? string.Empty,
        Label = dto.Label ?? dto.Id ?? string.Empty,
        Platform = dto.Platform ?? "custom",
        Surface = dto.Surface ?? "custom",
        Enabled = dto.Enabled,
        ActiveModel = dto.ActiveModel ?? string.Empty,
        ModelFamily = dto.ModelFamily ?? "configurable",
        AccessMode = dto.AccessMode ?? "manual",
        CanReadProjectFiles = ScalarText(dto.CanReadProjectFiles, "unknown"),
        CanWriteProjectFiles = ScalarText(dto.CanWriteProjectFiles, "unknown"),
        CanRunTerminal = ScalarText(dto.CanRunTerminal, "unknown"),
        CanCommitGit = ScalarText(dto.CanCommitGit, "unknown"),
        CanReadGitHub = ScalarText(dto.CanReadGitHub, "unknown"),
        CanWriteGitHub = ScalarText(dto.CanWriteGitHub, "unknown"),
        Capabilities = dto.Capabilities ?? [],
        CapabilityScores = dto.CapabilityScores ?? "needs-assessment",
        ReliabilityScore = dto.ReliabilityScore ?? "unknown",
        ContextFitScore = dto.ContextFitScore ?? "unknown",
        ContextCapacity = dto.ContextCapacity ?? "unknown",
        Availability = dto.Availability ?? "needs-user-confirmation",
        QuotaStatus = dto.QuotaStatus ?? "unknown",
        QuotaNote = dto.QuotaNote ?? string.Empty,
        PrivacyStatus = dto.PrivacyStatus ?? "needs-user-review",
        PrivacyClass = dto.PrivacyClass ?? "unknown",
        LastVerifiedAt = dto.LastVerifiedAt ?? string.Empty,
        Instructions = dto.Instructions ?? string.Empty,
        Notes = dto.Notes ?? string.Empty
    };

    private static ModelProfile MapModel(ModelYamlDto dto) => new()
    {
        Id = dto.Id ?? string.Empty,
        EndpointId = dto.EndpointId ?? string.Empty,
        DisplayName = dto.DisplayName ?? dto.Id ?? string.Empty,
        Provider = dto.Provider ?? string.Empty,
        Enabled = dto.Enabled,
        Availability = dto.Availability ?? "needs-user-confirmation",
        FreeTier = dto.FreeTier ?? "unknown",
        QuotaStatus = dto.QuotaStatus ?? "unknown",
        ContextCapacity = dto.ContextCapacity ?? "unknown",
        Capabilities = dto.Capabilities ?? [],
        CapabilityScores = dto.CapabilityScores ?? "needs-assessment",
        ReliabilityScore = dto.ReliabilityScore ?? "unknown",
        PrivacyStatus = dto.PrivacyStatus ?? "needs-user-review",
        Notes = dto.Notes ?? string.Empty
    };

    private static RoleDefinition MapRole(string id, RoleYamlDto dto) => new()
    {
        Id = id,
        DisplayName = string.IsNullOrWhiteSpace(dto.DisplayName) ? Humanize(id) : dto.DisplayName,
        Description = dto.Description ?? string.Empty,
        Enabled = dto.Enabled,
        Candidates = dto.Candidates ?? [],
        PreferredAgents = dto.PreferredAgents ?? [],
        RequiredCapabilities = dto.RequiredCapabilities ?? [],
        DisallowedAgents = dto.DisallowedAgents ?? [],
        AllowedDataSensitivity = dto.AllowedDataSensitivity ?? [],
        RequireIndependentReview = dto.RequireIndependentReview,
        AllowFileChanges = dto.AllowFileChanges,
        CanExecuteCommands = dto.CanExecuteCommands,
        RequireUserApproval = dto.RequireUserApproval
    };

    private static string Humanize(string value) => string.Join(' ', value.Split('-', StringSplitOptions.RemoveEmptyEntries).Select(x => char.ToUpperInvariant(x[0]) + x[1..]));

    private static AgentYamlDto ToYaml(AgentSystemProfile x) => new()
    {
        Id = x.Id, Label = x.Label, Platform = x.Platform, Surface = x.Surface, Enabled = x.Enabled,
        ActiveModel = x.ActiveModel, ModelFamily = x.ModelFamily, AccessMode = x.AccessMode,
        CanReadProjectFiles = ToYamlScalar(x.CanReadProjectFiles), CanWriteProjectFiles = ToYamlScalar(x.CanWriteProjectFiles),
        CanRunTerminal = ToYamlScalar(x.CanRunTerminal), CanCommitGit = ToYamlScalar(x.CanCommitGit),
        CanReadGitHub = ToYamlScalar(x.CanReadGitHub), CanWriteGitHub = ToYamlScalar(x.CanWriteGitHub),
        Capabilities = x.Capabilities, CapabilityScores = x.CapabilityScores, ReliabilityScore = x.ReliabilityScore,
        ContextFitScore = x.ContextFitScore, ContextCapacity = x.ContextCapacity, Availability = x.Availability,
        QuotaStatus = x.QuotaStatus, QuotaNote = x.QuotaNote, PrivacyStatus = x.PrivacyStatus,
        PrivacyClass = x.PrivacyClass, LastVerifiedAt = x.LastVerifiedAt, Instructions = x.Instructions, Notes = x.Notes
    };

    private static ModelYamlDto ToYaml(ModelProfile x) => new()
    {
        Id = x.Id, EndpointId = x.EndpointId, DisplayName = x.DisplayName, Provider = x.Provider, Enabled = x.Enabled,
        Availability = x.Availability, FreeTier = x.FreeTier, QuotaStatus = x.QuotaStatus,
        ContextCapacity = x.ContextCapacity, Capabilities = x.Capabilities, CapabilityScores = x.CapabilityScores,
        ReliabilityScore = x.ReliabilityScore, PrivacyStatus = x.PrivacyStatus, Notes = x.Notes
    };

    private static RoleYamlDto ToYaml(RoleDefinition x) => new()
    {
        DisplayName = x.DisplayName, Description = x.Description, Enabled = x.Enabled,
        Candidates = x.Candidates, PreferredAgents = x.PreferredAgents, RequiredCapabilities = x.RequiredCapabilities,
        DisallowedAgents = x.DisallowedAgents, AllowedDataSensitivity = x.AllowedDataSensitivity,
        RequireIndependentReview = x.RequireIndependentReview, AllowFileChanges = x.AllowFileChanges,
        CanExecuteCommands = x.CanExecuteCommands, RequireUserApproval = x.RequireUserApproval
    };

    private static object ToYamlScalar(string value) => bool.TryParse(value, out var parsed) ? parsed : value;

    public sealed class ConfigurationFileDto
    {
        [YamlMember(Alias = "schema_version")] public int SchemaVersion { get; set; } = 1;
        [YamlMember(Alias = "team_name")] public string? TeamName { get; set; }
        [YamlMember(Alias = "agents")] public List<AgentYamlDto?>? Agents { get; set; }
        [YamlMember(Alias = "model_profiles")] public List<ModelYamlDto?>? ModelProfiles { get; set; }
        [YamlMember(Alias = "role_policy")] public RolePolicyYamlDto? RolePolicy { get; set; }
        [YamlMember(Alias = "fallback_policy")] public FallbackPolicyYamlDto? FallbackPolicy { get; set; }
    }

    public sealed class AgentYamlDto
    {
        [YamlMember(Alias = "id")] public string? Id { get; set; }
        [YamlMember(Alias = "label")] public string? Label { get; set; }
        [YamlMember(Alias = "platform")] public string? Platform { get; set; }
        [YamlMember(Alias = "surface")] public string? Surface { get; set; }
        [YamlMember(Alias = "enabled")] public bool Enabled { get; set; } = true;
        [YamlMember(Alias = "active_model")] public string? ActiveModel { get; set; }
        [YamlMember(Alias = "model_family")] public string? ModelFamily { get; set; }
        [YamlMember(Alias = "access_mode")] public string? AccessMode { get; set; }
        [YamlMember(Alias = "can_read_project_files")] public object? CanReadProjectFiles { get; set; }
        [YamlMember(Alias = "can_write_project_files")] public object? CanWriteProjectFiles { get; set; }
        [YamlMember(Alias = "can_run_terminal")] public object? CanRunTerminal { get; set; }
        [YamlMember(Alias = "can_commit_git")] public object? CanCommitGit { get; set; }
        [YamlMember(Alias = "can_read_github")] public object? CanReadGitHub { get; set; }
        [YamlMember(Alias = "can_write_github")] public object? CanWriteGitHub { get; set; }
        [YamlMember(Alias = "capabilities")] public List<string>? Capabilities { get; set; }
        [YamlMember(Alias = "capability_scores")] public string? CapabilityScores { get; set; }
        [YamlMember(Alias = "reliability_score")] public string? ReliabilityScore { get; set; }
        [YamlMember(Alias = "context_fit_score")] public string? ContextFitScore { get; set; }
        [YamlMember(Alias = "context_capacity")] public string? ContextCapacity { get; set; }
        [YamlMember(Alias = "availability")] public string? Availability { get; set; }
        [YamlMember(Alias = "quota_status")] public string? QuotaStatus { get; set; }
        [YamlMember(Alias = "quota_note")] public string? QuotaNote { get; set; }
        [YamlMember(Alias = "privacy_status")] public string? PrivacyStatus { get; set; }
        [YamlMember(Alias = "privacy_class")] public string? PrivacyClass { get; set; }
        [YamlMember(Alias = "last_verified_at")] public string? LastVerifiedAt { get; set; }
        [YamlMember(Alias = "instructions")] public string? Instructions { get; set; }
        [YamlMember(Alias = "notes")] public string? Notes { get; set; }
    }

    public sealed class ModelYamlDto
    {
        [YamlMember(Alias = "id")] public string? Id { get; set; }
        [YamlMember(Alias = "endpoint_id")] public string? EndpointId { get; set; }
        [YamlMember(Alias = "display_name")] public string? DisplayName { get; set; }
        [YamlMember(Alias = "provider")] public string? Provider { get; set; }
        [YamlMember(Alias = "enabled")] public bool Enabled { get; set; } = true;
        [YamlMember(Alias = "availability")] public string? Availability { get; set; }
        [YamlMember(Alias = "free_tier")] public string? FreeTier { get; set; }
        [YamlMember(Alias = "quota_status")] public string? QuotaStatus { get; set; }
        [YamlMember(Alias = "context_capacity")] public string? ContextCapacity { get; set; }
        [YamlMember(Alias = "capabilities")] public List<string>? Capabilities { get; set; }
        [YamlMember(Alias = "capability_scores")] public string? CapabilityScores { get; set; }
        [YamlMember(Alias = "reliability_score")] public string? ReliabilityScore { get; set; }
        [YamlMember(Alias = "privacy_status")] public string? PrivacyStatus { get; set; }
        [YamlMember(Alias = "notes")] public string? Notes { get; set; }
    }

    public sealed class RolePolicyYamlDto
    {
        [YamlMember(Alias = "roles")] public Dictionary<string, RoleYamlDto?>? Roles { get; set; }
    }

    public sealed class RoleYamlDto
    {
        [YamlMember(Alias = "display_name")] public string? DisplayName { get; set; }
        [YamlMember(Alias = "description")] public string? Description { get; set; }
        [YamlMember(Alias = "enabled")] public bool Enabled { get; set; } = true;
        [YamlMember(Alias = "candidates")] public List<string>? Candidates { get; set; }
        [YamlMember(Alias = "preferred_agents")] public List<string>? PreferredAgents { get; set; }
        [YamlMember(Alias = "required_capabilities")] public List<string>? RequiredCapabilities { get; set; }
        [YamlMember(Alias = "disallowed_agents")] public List<string>? DisallowedAgents { get; set; }
        [YamlMember(Alias = "allowed_data_sensitivity")] public List<string>? AllowedDataSensitivity { get; set; }
        [YamlMember(Alias = "require_independent_review")] public bool RequireIndependentReview { get; set; }
        [YamlMember(Alias = "allow_file_changes")] public bool AllowFileChanges { get; set; }
        [YamlMember(Alias = "can_execute_commands")] public bool CanExecuteCommands { get; set; }
        [YamlMember(Alias = "require_user_approval")] public bool RequireUserApproval { get; set; } = true;
    }

    public sealed class FallbackPolicyYamlDto
    {
        [YamlMember(Alias = "enabled")] public bool Enabled { get; set; } = true;
        [YamlMember(Alias = "chains")] public Dictionary<string, List<string>?>? Chains { get; set; }
    }
}
