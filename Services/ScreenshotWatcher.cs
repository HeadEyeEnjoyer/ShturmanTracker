using System.Globalization;
using System.Text.RegularExpressions;

namespace TarkovLiveMap.Services;

public sealed class ScreenshotWatcher : BackgroundService
{
    static readonly Regex NameRx = new(@"^\d{4}-\d{2}-\d{2}\[\d{2}-\d{2}\]_?(?<pos>.+) \(\d+\)\.png$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    const string Num = @"-?\d+(?:\.\d+)?";
    static readonly Regex PositionRx = new(
        $@"(?<x>{Num}), (?<y>{Num}), (?<z>{Num})_?(?<rx>{Num}), (?<ry>{Num}), (?<rz>{Num}), (?<rw>{Num})",
        RegexOptions.Compiled);

    static readonly Regex TakenRx = new(@"^(?<d>\d{4}-\d{2}-\d{2})\[(?<h>\d{2})-(?<m>\d{2})\]", RegexOptions.Compiled);

    readonly EventHub _hub;
    readonly EftPaths _paths;
    readonly UserSettings _settings;
    readonly ILogger<ScreenshotWatcher> _log;
    readonly HashSet<string> _seen = new(StringComparer.OrdinalIgnoreCase);

    public ScreenshotWatcher(EventHub hub, EftPaths paths, UserSettings settings, ILogger<ScreenshotWatcher> log)
    {
        _hub = hub;
        _paths = paths;
        _settings = settings;
        _log = log;
        _hub.RaidEnded += (start, end) => _ = Task.Run(() => CleanUpAsync(start, end));
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        FileSystemWatcher? watcher = null;
        try
        {
            while (!ct.IsCancellationRequested)
            {
                var dir = _paths.ScreenshotsDir;
                if (watcher != null && (!string.Equals(watcher.Path, dir, StringComparison.OrdinalIgnoreCase) || !Directory.Exists(dir)))
                {
                    watcher.Dispose();
                    watcher = null;
                }
                if (watcher == null && Directory.Exists(dir))
                {
                    watcher = new FileSystemWatcher(dir, "*.png")
                    {
                        NotifyFilter = NotifyFilters.FileName,
                        IncludeSubdirectories = false,
                    };
                    watcher.Created += (_, e) => OnScreenshot(e.FullPath);
                    watcher.Renamed += (_, e) => OnScreenshot(e.FullPath);
                    watcher.EnableRaisingEvents = true;
                    _log.LogInformation("Screenshots: {Dir}", dir);
                }
                await Task.Delay(TimeSpan.FromSeconds(3), ct);
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            watcher?.Dispose();
        }
    }

    void OnScreenshot(string path)
    {
        var name = Path.GetFileName(path);
        lock (_seen)
        {
            if (!_seen.Add(name)) return;
        }
        var parsed = Parse(name);
        if (parsed == null) return;

        var mapKey = _hub.Read(s => s.Phase is "matching" or "starting" or "raid" ? s.MapKey : null);
        var (x, y, z, yaw) = parsed.Value;
        _hub.AddPosition(new PlayerPosition(x, y, z, yaw, DateTimeOffset.Now, mapKey));
        _log.LogInformation("Position from screenshot: {Map} x {X:0.0} y {Y:0.0} z {Z:0.0}", mapKey ?? "no raid", x, y, z);
    }

    async Task CleanUpAsync(DateTimeOffset start, DateTimeOffset end)
    {
        try
        {
            if (!_settings.DeleteScreenshotsAfterRaid) return;
            var dir = _paths.ScreenshotsDir;
            if (!Directory.Exists(dir)) return;
            await Task.Delay(TimeSpan.FromSeconds(5));

            var from = start.LocalDateTime.AddMinutes(-1);
            var to = end.LocalDateTime.AddMinutes(1);
            var files = Directory.EnumerateFiles(dir, "*.png")
                .Where(f =>
                {
                    var name = Path.GetFileName(f);
                    return Parse(name) != null && TakenAt(name) is { } t && t >= from && t <= to;
                })
                .ToList();
            if (files.Count == 0) return;

            var moved = RecycleBin.Move(files);
            _log.LogInformation("{Count} raid screenshots moved to the recycle bin", moved);
            if (moved > 0)
                _hub.Feed("info", "shotsDeleted", DateTimeOffset.Now, live: true, new Dictionary<string, object?> { ["n"] = moved });
        }
        catch (Exception ex)
        {
            _log.LogWarning("Screenshots not deleted: {Error}", ex.Message);
        }
    }

    static DateTime? TakenAt(string fileName)
    {
        var m = TakenRx.Match(fileName);
        if (!m.Success) return null;
        return DateTime.TryParseExact($"{m.Groups["d"].Value} {m.Groups["h"].Value}:{m.Groups["m"].Value}", "yyyy-MM-dd HH:mm",
            CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t : null;
    }

    public static (double X, double Y, double Z, double? Yaw)? Parse(string fileName)
    {
        var name = NameRx.Match(fileName);
        if (!name.Success) return null;
        var m = PositionRx.Match(name.Groups["pos"].Value);
        if (!m.Success) return null;

        double G(string group) => double.Parse(m.Groups[group].Value, CultureInfo.InvariantCulture);
        return (G("x"), G("y"), G("z"), Yaw(G("rx"), G("ry"), G("rz"), G("rw")));
    }

    static double Yaw(double rx, double ry, double rz, double rw)
    {
        double x = rx, z = ry, y = rz, w = rw;
        var sinY = 2 * (w * z + x * y);
        var cosY = 1 - 2 * (y * y + z * z);
        return Math.Atan2(sinY, cosY) * 180 / Math.PI;
    }
}
