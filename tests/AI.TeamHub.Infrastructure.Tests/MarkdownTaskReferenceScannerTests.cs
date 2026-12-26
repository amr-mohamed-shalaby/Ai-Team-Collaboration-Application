using Xunit;
using AI.TeamHub.Infrastructure.Tasks;

namespace AI.TeamHub.Infrastructure.Tests;

public sealed class MarkdownTaskReferenceScannerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "AI-Team-Hub-TaskScanTests", Guid.NewGuid().ToString("N"));
    private readonly MarkdownTaskReferenceScanner _scanner = new();

    public MarkdownTaskReferenceScannerTests() => Directory.CreateDirectory(_root);

    [Fact]
    public async Task FindReferencesAsync_FindsNormalizedMetadataKeysAndQuotedValues()
    {
        var nested = Path.Combine(_root, ".ai-team", "tasks", "backend", "auth");
        Directory.CreateDirectory(nested);
        var taskPath = Path.Combine(nested, "TASK-001.md");
        await File.WriteAllTextAsync(taskPath, """
            # Authentication task
            - Owner_endpoint_ID: "codex-main" # primary implementer
            Reviewer: 'review-agent' # independent reviewer
            role_id: developer
            Model_profile_ID: deepseek-flash
            """);

        var result = await _scanner.FindReferencesAsync(
            _root,
            ["owner endpoint id", "reviewer", "role-id", "model profile id"],
            ["CODEX-MAIN", "review-agent", "developer", "deepseek-flash"]);

        Assert.True(result.Succeeded, result.Error);
        Assert.Contains(Path.Combine(".ai-team", "tasks", "backend", "auth", "TASK-001.md"), result.ReferencingFiles);
    }

    [Fact]
    public async Task FindReferencesAsync_MissingTasksDirectoryIsSuccessfulAndEmpty()
    {
        Directory.CreateDirectory(Path.Combine(_root, ".ai-team"));

        var result = await _scanner.FindReferencesAsync(_root, ["owner endpoint id"], ["codex-main"]);

        Assert.True(result.Succeeded, result.Error);
        Assert.Empty(result.ReferencingFiles);
    }

    [Fact]
    public async Task FindReferencesAsync_DoesNotMatchSameValueUnderUnrelatedMetadataKey()
    {
        var tasks = Path.Combine(_root, ".ai-team", "tasks");
        Directory.CreateDirectory(tasks);
        await File.WriteAllTextAsync(Path.Combine(tasks, "TASK-002.md"), """
            - Description: codex-main is mentioned in this narrative.
            - Owner endpoint ID: someone-else
            """);

        var result = await _scanner.FindReferencesAsync(_root, ["owner endpoint id"], ["codex-main"]);

        Assert.True(result.Succeeded, result.Error);
        Assert.Empty(result.ReferencingFiles);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
        }
        catch
        {
            // Temporary-directory cleanup must not hide test results.
        }
    }
}
