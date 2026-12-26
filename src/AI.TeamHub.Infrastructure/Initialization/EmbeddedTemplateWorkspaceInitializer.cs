using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using AI.TeamHub.Application.Abstractions;
using AI.TeamHub.Domain.Workspaces;

namespace AI.TeamHub.Infrastructure.Initialization;

/// <summary>
/// Initializes the existing AI Team Collaboration Kit template. Existing files are never
/// overwritten. The operation is rolled back for files created by this attempt if a write fails.
/// </summary>
public sealed class EmbeddedTemplateWorkspaceInitializer : IWorkspaceInitializer
{
    private const string ResourceName = "AI.TeamHub.Infrastructure.Templates.ai-team-collaboration-kit-template.zip";
    private const int MaximumTeamNameLength = 100;

    public Task<WorkspaceInitializationPreview> PreviewAsync(string projectPath, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var root = ValidateProjectRoot(projectPath);
        using var archive = OpenTemplate();
        var files = GetTemplateFiles(archive)
            .Select(relative => new WorkspaceInitializationFile(
                relative,
                File.Exists(CombineSafe(root, relative)) || Directory.Exists(CombineSafe(root, relative))))
            .ToList();
        var conflicts = files.Where(f => f.AlreadyExists)
            .Select(f => f.RelativePath)
            .ToList();
        foreach (var file in files)
        {
            try
            {
                EnsureNoReparsePointInExistingPath(Path.GetDirectoryName(CombineSafe(root, file.RelativePath))!, root);
            }
            catch (IOException ex)
            {
                conflicts.Add(file.RelativePath + " (unsafe linked directory: " + ex.Message + ")");
            }
        }
        return Task.FromResult(new WorkspaceInitializationPreview(root, files, conflicts));
    }

    public async Task<WorkspaceInitializationResult> InitializeAsync(
        string projectPath,
        string teamName,
        CancellationToken cancellationToken = default)
    {
        var root = ValidateProjectRoot(projectPath);
        var normalizedTeamName = ValidateTeamName(teamName);
        var preview = await PreviewAsync(root, cancellationToken);
        if (!preview.CanInitialize)
        {
            return new WorkspaceInitializationResult(
                false,
                Array.Empty<string>(),
                ["Initialization was stopped because existing files would be overwritten: " + string.Join(", ", preview.Conflicts)]);
        }

        var createdFiles = new List<string>();
        var createdDirectories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var diagnostics = new List<string>();
        using var archive = OpenTemplate();

        try
        {
            foreach (var entry in archive.Entries.Where(e => !string.IsNullOrWhiteSpace(e.Name)))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var relative = NormalizeAndValidateRelativePath(entry.FullName);
                var destination = CombineSafe(root, relative);
                if (File.Exists(destination) || Directory.Exists(destination))
                    throw new IOException($"A file or directory appeared after preview and would be overwritten: {relative}");

                var parent = Path.GetDirectoryName(destination)!;
                EnsureNoReparsePointInExistingPath(parent, root);
                CreateDirectoriesTracking(parent, root, createdDirectories);

                await using var source = entry.Open();
                await using var memory = new MemoryStream();
                await source.CopyToAsync(memory, cancellationToken);
                var bytes = memory.ToArray();

                if (relative.Equals(".ai-team/CONFIG.yaml", StringComparison.OrdinalIgnoreCase))
                {
                    var yaml = Encoding.UTF8.GetString(bytes);
                    yaml = Regex.Replace(
                        yaml,
                        @"(?m)^team_name:\s*.*$",
                        "team_name: \"" + EscapeYamlString(normalizedTeamName) + "\"");
                    bytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(yaml);
                }

                // Write beside the destination, then move into place. The final move is a
                // no-overwrite operation and is atomic on the same volume.
                var temporaryPath = destination + ".aiteamhub-" + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    await using (var output = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
                    {
                        await output.WriteAsync(bytes, cancellationToken);
                        await output.FlushAsync(cancellationToken);
                    }
                    File.Move(temporaryPath, destination);
                    createdFiles.Add(relative);
                }
                finally
                {
                    if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
                }
            }

            return new WorkspaceInitializationResult(true, createdFiles, diagnostics);
        }
        catch (Exception ex)
        {
            diagnostics.Add("Initialization failed and was rolled back where possible: " + ex.Message);
            foreach (var relative in createdFiles.AsEnumerable().Reverse())
            {
                try
                {
                    var fullPath = CombineSafe(root, relative);
                    if (File.Exists(fullPath)) File.Delete(fullPath);
                }
                catch (Exception rollbackException)
                {
                    diagnostics.Add($"Could not remove '{relative}' during rollback: {rollbackException.Message}");
                }
            }

            foreach (var directory in createdDirectories.OrderByDescending(p => p.Length))
            {
                try
                {
                    if (Directory.Exists(directory) && !Directory.EnumerateFileSystemEntries(directory).Any()) Directory.Delete(directory);
                }
                catch (Exception rollbackException)
                {
                    diagnostics.Add($"Could not remove directory '{directory}' during rollback: {rollbackException.Message}");
                }
            }

            return new WorkspaceInitializationResult(false, createdFiles.ToArray(), diagnostics);
        }
    }

    private static string ValidateProjectRoot(string projectPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectPath);
        var root = Path.GetFullPath(projectPath.Trim());
        if (!Directory.Exists(root)) throw new DirectoryNotFoundException($"Project folder does not exist: {root}");
        return root;
    }

    private static string ValidateTeamName(string teamName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(teamName);
        var value = teamName.Trim();
        if (value.Length > MaximumTeamNameLength) throw new ArgumentOutOfRangeException(nameof(teamName), $"Team name must be {MaximumTeamNameLength} characters or fewer.");
        if (value.Any(char.IsControl)) throw new ArgumentException("Team name cannot contain control characters.", nameof(teamName));
        return value;
    }

    private static string EscapeYamlString(string value) => value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal);

    private static ZipArchive OpenTemplate()
    {
        var stream = typeof(EmbeddedTemplateWorkspaceInitializer).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException("The embedded AI Team Collaboration Kit template was not found.");
        return new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: false);
    }

    private static IEnumerable<string> GetTemplateFiles(ZipArchive archive) =>
        archive.Entries.Where(e => !string.IsNullOrWhiteSpace(e.Name))
            .Select(e => NormalizeAndValidateRelativePath(e.FullName))
            .Distinct(StringComparer.OrdinalIgnoreCase);

    private static string NormalizeAndValidateRelativePath(string entryName)
    {
        if (string.IsNullOrWhiteSpace(entryName) || entryName.StartsWith('/') || entryName.StartsWith('\\') || Path.IsPathRooted(entryName))
            throw new InvalidDataException($"Unsafe template path: {entryName}");
        var normalized = entryName.Replace('\\', '/');
        var segments = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0 || segments.Any(segment => segment is "." or ".." || segment.Contains(':')))
            throw new InvalidDataException($"Unsafe template path: {entryName}");
        if (!(normalized.StartsWith(".ai-team/", StringComparison.Ordinal) || normalized.StartsWith(".agents/", StringComparison.Ordinal)))
            throw new InvalidDataException($"Unexpected template path: {entryName}");
        return normalized;
    }

    private static string CombineSafe(string root, string relative)
    {
        var destination = Path.GetFullPath(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar)));
        var prefix = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!destination.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Template path escapes project root: {relative}");
        return destination;
    }


    private static void EnsureNoReparsePointInExistingPath(string directory, string root)
    {
        var current = Path.GetFullPath(directory);
        var normalizedRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar);
        while (current.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase))
        {
            if (Directory.Exists(current) && (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                throw new IOException($"Refusing to write through a symbolic link or junction: {current}");
            if (string.Equals(current, normalizedRoot, StringComparison.OrdinalIgnoreCase)) break;
            var parent = Directory.GetParent(current)?.FullName;
            if (parent is null) break;
            current = parent;
        }
    }

    private static void CreateDirectoriesTracking(string directory, string root, ISet<string> createdDirectories)
    {
        var missing = new Stack<string>();
        var current = directory;
        var normalizedRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar);
        while (!Directory.Exists(current))
        {
            if (!current.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Template directory escaped the selected project root.");
            missing.Push(current);
            var parent = Directory.GetParent(current)?.FullName;
            if (parent is null) break;
            current = parent;
        }
        while (missing.Count > 0)
        {
            var path = missing.Pop();
            Directory.CreateDirectory(path);
            createdDirectories.Add(path);
        }
    }
}
