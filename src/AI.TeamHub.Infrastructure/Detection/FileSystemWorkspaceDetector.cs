using System.Text.RegularExpressions;
using AI.TeamHub.Application.Abstractions;
using AI.TeamHub.Domain.Workspaces;

namespace AI.TeamHub.Infrastructure.Detection;

/// <summary>
/// Detects only known marker paths at the selected project root. It never recursively
/// traverses the repository, node_modules, bin/obj, or external directories.
/// </summary>
public sealed class FileSystemWorkspaceDetector : IWorkspaceDetector
{
    public const int SupportedSchemaVersion = 1;
    private const string CurrentRootName = ".ai-team";
    private const string LegacyRootName = ".ai-collaboration";
    private const string SkillRelativePath = ".agents/skills/ai-team-collaboration/SKILL.md";
    private static readonly Regex SchemaRegex = new(
        @"(?m)^\s*schema_version\s*:\s*(?<version>\d+)\s*(?:#.*)?$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public async Task<WorkspaceDetectionResult> DetectAsync(
        string projectPath,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectPath);

        string root;
        try
        {
            root = Path.GetFullPath(projectPath.Trim());
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return InvalidPath(projectPath, ex.Message);
        }

        if (!Directory.Exists(root))
        {
            return new WorkspaceDetectionResult(
                root,
                WorkspaceDetectionStatus.NotFound,
                null,
                null,
                null,
                [new WorkspaceDiagnostic("PROJECT_NOT_FOUND", "Folder not found", "The selected project folder does not exist.", DiagnosticSeverity.Error)]);
        }

        var currentRoot = Path.Combine(root, CurrentRootName);
        var legacyRoot = Path.Combine(root, LegacyRootName);
        var skillPath = Path.Combine(root, SkillRelativePath.Replace('/', Path.DirectorySeparatorChar));
        var hasCurrentRoot = Directory.Exists(currentRoot);
        var hasLegacyRoot = Directory.Exists(legacyRoot);
        var hasSkill = File.Exists(skillPath);
        var diagnostics = new List<WorkspaceDiagnostic>();

        if (hasCurrentRoot && hasLegacyRoot)
        {
            diagnostics.Add(new WorkspaceDiagnostic(
                "MULTIPLE_WORKSPACE_ROOTS",
                "Multiple collaboration roots found",
                $"Both '{CurrentRootName}' and '{LegacyRootName}' exist. Select or merge the intended workspace before continuing.",
                DiagnosticSeverity.Error));
            return Result(WorkspaceDetectionStatus.Conflict, root, currentRoot, null, null, diagnostics);
        }

        if (!hasCurrentRoot && !hasLegacyRoot && !hasSkill)
        {
            diagnostics.Add(new WorkspaceDiagnostic(
                "WORKSPACE_NOT_FOUND",
                "No AI Team workspace found",
                "This folder does not contain a recognized AI Team configuration or shared skill.",
                DiagnosticSeverity.Information));
            return Result(WorkspaceDetectionStatus.NotFound, root, null, null, null, diagnostics);
        }

        if (hasLegacyRoot)
        {
            diagnostics.Add(new WorkspaceDiagnostic(
                "LEGACY_ROOT_DETECTED",
                "Legacy workspace layout detected",
                "The legacy '.ai-collaboration' folder was found. Migration is required before editing this workspace.",
                DiagnosticSeverity.Warning,
                LegacyRootName));
            return Result(WorkspaceDetectionStatus.NeedsMigration, root, legacyRoot, null, null, diagnostics);
        }

        if (!hasCurrentRoot)
        {
            diagnostics.Add(new WorkspaceDiagnostic(
                "SKILL_WITHOUT_WORKSPACE",
                "Shared skill found without workspace data",
                "The collaboration skill exists, but '.ai-team/CONFIG.yaml' is missing.",
                DiagnosticSeverity.Warning,
                SkillRelativePath));
            return Result(WorkspaceDetectionStatus.Partial, root, null, null, null, diagnostics);
        }

        var configPath = Path.Combine(currentRoot, "CONFIG.yaml");
        if (!File.Exists(configPath))
        {
            diagnostics.Add(new WorkspaceDiagnostic(
                "CONFIG_MISSING",
                "Configuration file missing",
                "The '.ai-team' folder exists but CONFIG.yaml was not found.",
                DiagnosticSeverity.Error,
                ".ai-team/CONFIG.yaml"));
            if (!hasSkill)
            {
                diagnostics.Add(new WorkspaceDiagnostic(
                    "SKILL_MISSING",
                    "Shared skill missing",
                    "The project does not contain the expected shared collaboration skill.",
                    DiagnosticSeverity.Warning,
                    SkillRelativePath));
            }
            return Result(WorkspaceDetectionStatus.Partial, root, currentRoot, configPath, null, diagnostics);
        }

        string yaml;
        try
        {
            yaml = await File.ReadAllTextAsync(configPath, cancellationToken);
        }
        catch (UnauthorizedAccessException ex)
        {
            diagnostics.Add(new WorkspaceDiagnostic("CONFIG_ACCESS_DENIED", "Cannot read configuration", ex.Message, DiagnosticSeverity.Error, ".ai-team/CONFIG.yaml"));
            return Result(WorkspaceDetectionStatus.Partial, root, currentRoot, configPath, null, diagnostics);
        }
        catch (IOException ex)
        {
            diagnostics.Add(new WorkspaceDiagnostic("CONFIG_READ_FAILED", "Configuration could not be read", ex.Message, DiagnosticSeverity.Error, ".ai-team/CONFIG.yaml"));
            return Result(WorkspaceDetectionStatus.Partial, root, currentRoot, configPath, null, diagnostics);
        }

        var schemaMatch = SchemaRegex.Match(yaml);
        if (!schemaMatch.Success || !int.TryParse(schemaMatch.Groups["version"].Value, out var schemaVersion))
        {
            diagnostics.Add(new WorkspaceDiagnostic(
                "CONFIG_SCHEMA_UNREADABLE",
                "Configuration schema could not be identified",
                "CONFIG.yaml does not contain a readable top-level schema_version integer. The application will not modify it.",
                DiagnosticSeverity.Error,
                ".ai-team/CONFIG.yaml"));
            return Result(WorkspaceDetectionStatus.Partial, root, currentRoot, configPath, null, diagnostics);
        }

        if (schemaVersion > SupportedSchemaVersion)
        {
            diagnostics.Add(new WorkspaceDiagnostic(
                "SCHEMA_NEWER_THAN_APP",
                "Workspace was created by a newer format",
                $"Workspace schema {schemaVersion} is newer than the format supported by this build ({SupportedSchemaVersion}). Update AI Team Hub before editing it.",
                DiagnosticSeverity.Error,
                ".ai-team/CONFIG.yaml"));
            return Result(WorkspaceDetectionStatus.Conflict, root, currentRoot, configPath, schemaVersion, diagnostics);
        }

        if (schemaVersion < SupportedSchemaVersion)
        {
            diagnostics.Add(new WorkspaceDiagnostic(
                "SCHEMA_MIGRATION_REQUIRED",
                "Workspace migration required",
                $"Workspace schema {schemaVersion} must be migrated to schema {SupportedSchemaVersion}.",
                DiagnosticSeverity.Warning,
                ".ai-team/CONFIG.yaml"));
            return Result(WorkspaceDetectionStatus.NeedsMigration, root, currentRoot, configPath, schemaVersion, diagnostics);
        }

        var statusPath = Path.Combine(currentRoot, "state", "CURRENT-STATUS.md");
        var readmePath = Path.Combine(currentRoot, "README.md");
        if (!File.Exists(statusPath))
        {
            diagnostics.Add(new WorkspaceDiagnostic(
                "CURRENT_STATUS_MISSING",
                "Workspace status file missing",
                "The configuration exists, but '.ai-team/state/CURRENT-STATUS.md' is missing.",
                DiagnosticSeverity.Warning,
                ".ai-team/state/CURRENT-STATUS.md"));
        }
        if (!hasSkill)
        {
            diagnostics.Add(new WorkspaceDiagnostic(
                "SHARED_SKILL_MISSING",
                "Shared collaboration skill missing",
                "The workspace exists, but the shared AI Team skill was not found at the expected path.",
                DiagnosticSeverity.Warning,
                SkillRelativePath));
        }
        if (!File.Exists(readmePath))
        {
            diagnostics.Add(new WorkspaceDiagnostic(
                "WORKSPACE_README_MISSING",
                "Workspace guide missing",
                "The workspace README is missing. Agents may lack project-specific collaboration guidance.",
                DiagnosticSeverity.Information,
                ".ai-team/README.md"));
        }

        var status = diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error || d.Code is "CURRENT_STATUS_MISSING" or "SHARED_SKILL_MISSING")
            ? WorkspaceDetectionStatus.Partial
            : WorkspaceDetectionStatus.Ready;

        if (status == WorkspaceDetectionStatus.Ready)
        {
            diagnostics.Add(new WorkspaceDiagnostic(
                "WORKSPACE_READY",
                "AI Team workspace found",
                "The configuration, status file, and shared collaboration skill were found. This is a marker-level check; task documents and all YAML fields are not fully validated in this phase.",
                DiagnosticSeverity.Information));
        }

        return Result(status, root, currentRoot, configPath, schemaVersion, diagnostics);
    }

    private static WorkspaceDetectionResult InvalidPath(string path, string message) =>
        new(path, WorkspaceDetectionStatus.NotFound, null, null, null,
            [new WorkspaceDiagnostic("INVALID_PROJECT_PATH", "Invalid project path", message, DiagnosticSeverity.Error)]);

    private static WorkspaceDetectionResult Result(
        WorkspaceDetectionStatus status,
        string root,
        string? collaborationRoot,
        string? configPath,
        int? schemaVersion,
        IReadOnlyList<WorkspaceDiagnostic> diagnostics) =>
        new(root, status, collaborationRoot, configPath, schemaVersion, diagnostics);
}
