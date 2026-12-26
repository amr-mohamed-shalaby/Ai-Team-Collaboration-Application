using System.Text.Json;
using AI.TeamHub.Application.Abstractions;
using AI.TeamHub.Domain.Workspaces;

namespace AI.TeamHub.Infrastructure.Persistence;

/// <summary>Stores only recent folder paths and timestamps; no secrets or project content.</summary>
public sealed class JsonRecentProjectStore : IRecentProjectStore
{
    private const int MaximumProjects = 12;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly string _filePath;

    public JsonRecentProjectStore(string? filePath = null)
    {
        _filePath = filePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AI Team Hub",
            "recent-projects.json");
    }

    public async Task<IReadOnlyList<RecentProject>> GetRecentAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (!File.Exists(_filePath)) return Array.Empty<RecentProject>();
            await using var stream = File.OpenRead(_filePath);
            var projects = await JsonSerializer.DeserializeAsync<List<RecentProject>>(stream, JsonOptions, cancellationToken);
            return (projects ?? []).Where(p => Directory.Exists(p.ProjectPath))
                .OrderByDescending(p => p.LastOpenedUtc)
                .Take(MaximumProjects)
                .ToArray();
        }
        catch (JsonException)
        {
            // Corrupt recent history is disposable. The project source-of-truth is untouched.
            return Array.Empty<RecentProject>();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task AddOrUpdateAsync(RecentProject project, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(project);
        await _gate.WaitAsync(cancellationToken);
        try
        {
            List<RecentProject> projects = [];
            if (File.Exists(_filePath))
            {
                try
                {
                    await using var input = File.OpenRead(_filePath);
                    projects = await JsonSerializer.DeserializeAsync<List<RecentProject>>(input, JsonOptions, cancellationToken) ?? [];
                }
                catch (JsonException)
                {
                    projects = [];
                }
            }

            var normalizedPath = Path.GetFullPath(project.ProjectPath);
            projects.RemoveAll(p => string.Equals(Path.GetFullPath(p.ProjectPath), normalizedPath, StringComparison.OrdinalIgnoreCase));
            projects.Insert(0, project with { ProjectPath = normalizedPath });
            projects = projects.Take(MaximumProjects).ToList();

            var directory = Path.GetDirectoryName(_filePath)!;
            Directory.CreateDirectory(directory);
            var tempPath = _filePath + ".tmp-" + Guid.NewGuid().ToString("N");
            try
            {
                await using (var output = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, useAsync: true))
                {
                    await JsonSerializer.SerializeAsync(output, projects, JsonOptions, cancellationToken);
                    await output.FlushAsync(cancellationToken);
                }
                File.Move(tempPath, _filePath, overwrite: true);
            }
            finally
            {
                if (File.Exists(tempPath)) File.Delete(tempPath);
            }
        }
        finally
        {
            _gate.Release();
        }
    }
}
