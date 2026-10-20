namespace TarkovLiveMap.Services;

public sealed class AppOptions
{
    static readonly string DefaultDataDir = DataDir();

    static string DataDir()
    {
        var root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var dir = Path.Combine(root, "Shturman");
        var old = Path.Combine(root, "TarkovLiveMap");
        try
        {
            if (!Directory.Exists(dir) && Directory.Exists(old)) Directory.Move(old, dir);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
        return dir;
    }

    public int Port { get; init; } = 5123;
    public bool Lan { get; init; }
    public bool OpenBrowser { get; init; } = true;
    public string? LogsDir { get; init; }
    public string? ArenaLogsDir { get; init; }
    public string? ScreenshotsDir { get; init; }
    public string CacheDir { get; init; } = Path.Combine(DefaultDataDir, "cache");
    public string DataFolder => Path.GetDirectoryName(CacheDir)!;
    public int? WaitForPid { get; init; }

    public static AppOptions Parse(string[] args)
    {
        int port = 5123;
        int? waitFor = null;
        bool lan = false, browser = true;
        string? logs = null, arenaLogs = null, shots = null, dataDir = null;
        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i].ToLowerInvariant())
            {
                case "--lan": lan = true; break;
                case "--no-browser": browser = false; break;
                case "--port" when i + 1 < args.Length && int.TryParse(args[i + 1], out var p): port = p; i++; break;
                case "--logs" when i + 1 < args.Length: logs = args[++i]; break;
                case "--arena-logs" when i + 1 < args.Length: arenaLogs = args[++i]; break;
                case "--screenshots" when i + 1 < args.Length: shots = args[++i]; break;
                case "--data" when i + 1 < args.Length: dataDir = args[++i]; break;
                case "--wait-for" when i + 1 < args.Length && int.TryParse(args[i + 1], out var pid): waitFor = pid; i++; break;
            }
        }
        return new AppOptions
        {
            Port = port, Lan = lan, OpenBrowser = browser, LogsDir = logs, ArenaLogsDir = arenaLogs, ScreenshotsDir = shots,
            CacheDir = Path.Combine(dataDir ?? DefaultDataDir, "cache"), WaitForPid = waitFor,
        };
    }
}
