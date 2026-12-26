using AI.TeamHub.Domain.Workspaces;

namespace AI.TeamHub.Application.Services;

/// <summary>In-memory selection for the currently opened project. The project files remain the source of truth.</summary>
public sealed class WorkspaceSession
{
    public RecentProject? SelectedProject { get; private set; }
    public WorkspaceDetectionResult? Detection { get; private set; }
    public bool HasReadyWorkspace => SelectedProject is not null && Detection?.Status == WorkspaceDetectionStatus.Ready;

    public event Action? Changed;

    public void SetProject(RecentProject project, WorkspaceDetectionResult detection)
    {
        SelectedProject = project;
        Detection = detection;
        Changed?.Invoke();
    }

    public void Clear()
    {
        SelectedProject = null;
        Detection = null;
        Changed?.Invoke();
    }
}
