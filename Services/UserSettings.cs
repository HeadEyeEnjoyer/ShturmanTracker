using System.Text.Json;

namespace TarkovLiveMap.Services;

public sealed class UserSettings
{
    sealed class State
    {
        public bool DeleteScreenshotsAfterRaid { get; set; }
        public bool DiscordPresence { get; set; } = true;
        public bool DebugOutput { get; set; }
        public string Language { get; set; } = "auto";
        public string? ScreenshotsDir { get; set; }
    }

    public static volatile bool DebugEnabled;

    readonly string _path;
    readonly object _gate = new();
    readonly State _state;

    public UserSettings(AppOptions opts)
    {
        _path = Path.Combine(Path.GetDirectoryName(opts.CacheDir)!, "settings.json");
        _state = Load() ?? new State();
        DebugEnabled = _state.DebugOutput;
    }

    public bool DebugOutput
    {
        get { lock (_gate) return _state.DebugOutput; }
        set
        {
            Change(s => s.DebugOutput = value);
            DebugEnabled = value;
        }
    }

    public bool DeleteScreenshotsAfterRaid
    {
        get { lock (_gate) return _state.DeleteScreenshotsAfterRaid; }
        set => Change(s => s.DeleteScreenshotsAfterRaid = value);
    }

    public bool DiscordPresence
    {
        get { lock (_gate) return _state.DiscordPresence; }
        set => Change(s => s.DiscordPresence = value);
    }

    public string Language
    {
        get { lock (_gate) return _state.Language; }
        set => Change(s => s.Language = value);
    }

    public string? ScreenshotsDir
    {
        get { lock (_gate) return _state.ScreenshotsDir; }
        set => Change(s => s.ScreenshotsDir = string.IsNullOrWhiteSpace(value) ? null : value);
    }

    public object ToJson(EftPaths paths) => new
    {
        deleteScreenshotsAfterRaid = DeleteScreenshotsAfterRaid,
        discordPresence = DiscordPresence,
        discordAvailable = Services.DiscordPresence.Available,
        debugOutput = DebugOutput,
        language = Language,
        screenshotsDir = paths.ScreenshotsDir,
        screenshotsCustom = ScreenshotsDir != null,
        screenshotsDefault = EftPaths.DefaultScreenshotsDir,
        screenshotsLocked = paths.ScreenshotsFromCommandLine,
        screenshotsFound = Directory.Exists(paths.ScreenshotsDir),
    };

    void Change(Action<State> change)
    {
        lock (_gate) change(_state);
        Save();
    }

    State? Load()
    {
        try
        {
            return File.Exists(_path) ? JsonSerializer.Deserialize<State>(File.ReadAllText(_path)) : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    void Save()
    {
        try
        {
            string json;
            lock (_gate) json = JsonSerializer.Serialize(_state);
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            File.WriteAllText(_path, json);
        }
        catch (IOException)
        {
        }
    }
}
