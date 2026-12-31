using System.Text.Json;

namespace AI.TeamHub.App.Services;

public enum AppTheme { System, Light, Dark }

/// <summary>Theme, language and launch preferences, stored locally beside the recent-project list.</summary>
public sealed class UiPreferences
{
    private sealed record State(AppTheme Theme = AppTheme.System, string Language = "en", bool ReopenLastProject = true);

    private readonly string _path = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AI Team Hub", "ui-preferences.json");
    private State _state;

    public UiPreferences() => _state = Load();

    public event Action? Changed;

    public AppTheme Theme => _state.Theme;
    public string Language => _state.Language;
    public bool IsArabic => _state.Language == "ar";
    public bool ReopenLastProject => _state.ReopenLastProject;

    public void SetTheme(AppTheme theme) => Update(_state with { Theme = theme });
    public void SetLanguage(string language) => Update(_state with { Language = language == "ar" ? "ar" : "en" });
    public void SetReopenLastProject(bool value) => Update(_state with { ReopenLastProject = value });

    /// <summary>Returns the text for the current language.</summary>
    public string T(string key) => UiText.Get(key, IsArabic);

    private void Update(State state)
    {
        _state = state;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            File.WriteAllText(_path, JsonSerializer.Serialize(state));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The choice still applies to this session if it cannot be saved.
        }
        Changed?.Invoke();
    }

    private State Load()
    {
        try
        {
            return File.Exists(_path) ? JsonSerializer.Deserialize<State>(File.ReadAllText(_path)) ?? new State() : new State();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return new State();
        }
    }
}
