using System.Text;
using AI.TeamHub.Application.Abstractions;

namespace AI.TeamHub.Infrastructure.Tasks;

/// <summary>
/// Searches only .ai-team/tasks for explicit Markdown metadata references.
/// It never follows reparse points and fails closed when it cannot complete a safe scan.
/// </summary>
public sealed class MarkdownTaskReferenceScanner : ITaskReferenceScanner
{
    private const int MaximumMarkdownFiles = 5_000;

    public async Task<TaskReferenceScanResult> FindReferencesAsync(
        string projectPath,
        IEnumerable<string> metadataKeys,
        IEnumerable<string> targetValues,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectPath);
        ArgumentNullException.ThrowIfNull(metadataKeys);
        ArgumentNullException.ThrowIfNull(targetValues);

        var projectRoot = Path.GetFullPath(projectPath);
        if (!Directory.Exists(projectRoot))
            return new TaskReferenceScanResult([], $"Project directory does not exist: {projectRoot}");

        var teamRoot = Path.Combine(projectRoot, ".ai-team");
        var taskRoot = Path.Combine(teamRoot, "tasks");
        var teamRootStatus = TryGetAttributes(teamRoot, out var teamRootAttributes, out var teamRootError);
        if (teamRootStatus == PathStatus.Missing)
            return new TaskReferenceScanResult([]);
        if (teamRootStatus == PathStatus.Error)
            return new TaskReferenceScanResult([], teamRootError);
        if ((teamRootAttributes & FileAttributes.ReparsePoint) != 0)
            return new TaskReferenceScanResult([], "The .ai-team directory is a symbolic link or reparse point. Task references were not scanned.");

        var taskRootStatus = TryGetAttributes(taskRoot, out var taskRootAttributes, out var taskRootError);
        if (taskRootStatus == PathStatus.Missing)
            return new TaskReferenceScanResult([]);
        if (taskRootStatus == PathStatus.Error)
            return new TaskReferenceScanResult([], taskRootError);
        if ((taskRootAttributes & FileAttributes.Directory) == 0)
            return new TaskReferenceScanResult([], "The .ai-team/tasks path exists but is not a directory.");
        if ((taskRootAttributes & FileAttributes.ReparsePoint) != 0)
            return new TaskReferenceScanResult([], "The .ai-team/tasks directory is a symbolic link or reparse point. Task references were not scanned.");

        var keys = metadataKeys
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(NormalizeFieldName)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var values = targetValues
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (keys.Count == 0 || values.Count == 0)
            return new TaskReferenceScanResult([]);

        var matches = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var pendingDirectories = new Stack<string>();
        pendingDirectories.Push(taskRoot);
        var scannedFiles = 0;

        try
        {
            while (pendingDirectories.Count > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var currentDirectory = pendingDirectories.Pop();

                foreach (var filePath in Directory.EnumerateFiles(currentDirectory, "*.md", SearchOption.TopDirectoryOnly))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var fileAttributes = File.GetAttributes(filePath);
                    if ((fileAttributes & FileAttributes.ReparsePoint) != 0)
                        return new TaskReferenceScanResult([], $"Task file '{Path.GetRelativePath(projectRoot, filePath)}' is a symbolic link or reparse point. The app will not follow it.");

                    scannedFiles++;
                    if (scannedFiles > MaximumMarkdownFiles)
                        return new TaskReferenceScanResult([], $"The tasks directory contains more than {MaximumMarkdownFiles:N0} Markdown files. Narrow the task directory or review references manually before deleting this item.");

                    if (await FileContainsReferenceAsync(filePath, keys, values, cancellationToken))
                        matches.Add(Path.GetRelativePath(projectRoot, filePath));
                }

                foreach (var directory in Directory.EnumerateDirectories(currentDirectory, "*", SearchOption.TopDirectoryOnly))
                {
                    var attributes = File.GetAttributes(directory);
                    if ((attributes & FileAttributes.ReparsePoint) != 0)
                        return new TaskReferenceScanResult([], $"Task subdirectory '{Path.GetRelativePath(projectRoot, directory)}' is a symbolic link or reparse point. The app will not follow it.");
                    pendingDirectories.Push(directory);
                }
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new TaskReferenceScanResult([], $"Task-reference scan could not be completed: {ex.Message}");
        }

        return new TaskReferenceScanResult(matches.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray());
    }

    private static async Task<bool> FileContainsReferenceAsync(
        string filePath,
        HashSet<string> metadataKeys,
        HashSet<string> targetValues,
        CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(
            filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete,
            bufferSize: 4096,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);

        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            var content = line.Trim();
            if (content.StartsWith("- ", StringComparison.Ordinal))
                content = content[2..].TrimStart();

            var separator = content.IndexOf(':');
            if (separator <= 0) continue;

            var key = NormalizeFieldName(content[..separator]);
            if (!metadataKeys.Contains(key)) continue;

            var value = content[(separator + 1)..].Trim();
            value = StripInlineComment(value).Trim().Trim('"', '\'');
            if (targetValues.Contains(value)) return true;
        }

        return false;
    }

    private static string NormalizeFieldName(string value) =>
        value.Replace('_', ' ').Replace('-', ' ').Trim();

    private static string StripInlineComment(string value)
    {
        var singleQuoted = false;
        var doubleQuoted = false;
        var escaped = false;

        for (var index = 0; index < value.Length; index++)
        {
            var current = value[index];
            if (escaped)
            {
                escaped = false;
                continue;
            }
            if (current == '\\' && doubleQuoted)
            {
                escaped = true;
                continue;
            }
            if (current == '\'' && !doubleQuoted) singleQuoted = !singleQuoted;
            else if (current == '"' && !singleQuoted) doubleQuoted = !doubleQuoted;
            else if (current == '#' && !singleQuoted && !doubleQuoted && (index == 0 || char.IsWhiteSpace(value[index - 1])))
                return value[..index];
        }

        return value;
    }

    private static PathStatus TryGetAttributes(string path, out FileAttributes attributes, out string? error)
    {
        try
        {
            attributes = File.GetAttributes(path);
            error = null;
            return PathStatus.Exists;
        }
        catch (FileNotFoundException)
        {
            attributes = default;
            error = null;
            return PathStatus.Missing;
        }
        catch (DirectoryNotFoundException)
        {
            attributes = default;
            error = null;
            return PathStatus.Missing;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            attributes = default;
            error = ex.Message;
            return PathStatus.Error;
        }
    }

    private enum PathStatus
    {
        Exists,
        Missing,
        Error
    }
}
