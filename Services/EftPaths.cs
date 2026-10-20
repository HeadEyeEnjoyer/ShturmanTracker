using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace TarkovLiveMap.Services;

public sealed class EftPaths
{
    readonly AppOptions _opts;
    readonly UserSettings _settings;

    public EftPaths(AppOptions opts, UserSettings settings)
    {
        _opts = opts;
        _settings = settings;
    }

    public string? LogsDir { get; private set; }

    public bool CustomLogsDir => _opts.LogsDir != null;

    public static string DefaultScreenshotsDir { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Escape from Tarkov", "Screenshots");

    public bool ScreenshotsFromCommandLine => _opts.ScreenshotsDir != null;

    public string ScreenshotsDir => _opts.ScreenshotsDir ?? _settings.ScreenshotsDir ?? DefaultScreenshotsDir;

    public string? ArenaLogsDir { get; private set; }

    public bool CustomArenaLogsDir => _opts.ArenaLogsDir != null;

    public string? ResolveLogsDir()
    {
        foreach (var dir in Candidates())
        {
            if (!string.IsNullOrWhiteSpace(dir) && Directory.Exists(dir))
                return LogsDir = dir;
        }
        return null;
    }

    public string? ResolveArenaLogsDir()
    {
        foreach (var dir in ArenaCandidates())
        {
            if (!string.IsNullOrWhiteSpace(dir) && Directory.Exists(dir))
                return ArenaLogsDir = dir;
        }
        return null;
    }

    IEnumerable<string?> ArenaCandidates()
    {
        if (_opts.ArenaLogsDir != null)
        {
            yield return _opts.ArenaLogsDir;
            yield break;
        }
        if (_opts.LogsDir != null) yield break;

        foreach (var name in new[] { "EscapeFromTarkovArena_live", "EscapeFromTarkovArena" })
        {
            if (UninstallLocation(name) is { } install) yield return Path.Combine(install, "Logs");
        }
        yield return @"C:\Battlestate Games\Escape from Tarkov Arena\Logs";
    }

    IEnumerable<string?> Candidates()
    {
        if (_opts.LogsDir != null)
        {
            yield return _opts.LogsDir;
            yield break;
        }

        var install = LauncherInstallDir();
        if (install != null)
        {
            yield return Path.Combine(install, "Logs");
            yield return Path.Combine(install, "build", "Logs");
        }
        foreach (var lib in SteamLibraries())
        {
            yield return Path.Combine(lib, "steamapps", "common", "Escape from Tarkov", "build", "Logs");
            yield return Path.Combine(lib, "steamapps", "common", "Escape from Tarkov", "Logs");
        }
        yield return @"C:\Battlestate Games\Escape from Tarkov\Logs";
        yield return @"C:\Battlestate Games\EFT\Logs";
    }

    static string? LauncherInstallDir() => UninstallLocation("EscapeFromTarkov");

    static string? UninstallLocation(string name)
    {
        if (!OperatingSystem.IsWindows()) return null;
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(
                @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\" + name);
            return key?.GetValue("InstallLocation") as string;
        }
        catch
        {
            return null;
        }
    }

    static IEnumerable<string> SteamLibraries()
    {
        if (!OperatingSystem.IsWindows()) return [];
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
            if (key?.GetValue("SteamPath") is not string steam) return [];
            var libs = new List<string> { steam.Replace('/', '\\') };
            var vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
            if (File.Exists(vdf))
            {
                foreach (Match m in Regex.Matches(File.ReadAllText(vdf), @"""path""\s+""(?<p>[^""]+)"""))
                    libs.Add(m.Groups["p"].Value.Replace(@"\\", @"\"));
            }
            return libs.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }
        catch
        {
            return [];
        }
    }
}
