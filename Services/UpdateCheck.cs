using System.Text.Json;

namespace TarkovLiveMap.Services;

public sealed class UpdateCheck : BackgroundService
{
    public const string Repo = "HeadEyeEnjoyer/ShturmanTracker";

    static readonly TimeSpan Interval = TimeSpan.FromHours(6);

    readonly EventHub _hub;
    readonly ILogger<UpdateCheck> _log;
    readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(15) };
    string? _announced;

    public UpdateCheck(EventHub hub, ILogger<UpdateCheck> log)
    {
        _hub = hub;
        _log = log;
        _http.DefaultRequestHeaders.UserAgent.ParseAdd($"Shturman/{Current.ToString(3)}");
        _http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
    }

    public static Version Current { get; } = typeof(UpdateCheck).Assembly.GetName().Version ?? new Version(0, 0, 0);

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (Repo.Length == 0) return;
        try { await Task.Delay(TimeSpan.FromSeconds(10), ct); }
        catch (OperationCanceledException) { return; }
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await CheckAsync(ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _log.LogInformation("Update check failed: {Error}", ex.Message);
            }
            try { await Task.Delay(Interval, ct); }
            catch (OperationCanceledException) { break; }
        }
    }

    async Task CheckAsync(CancellationToken ct)
    {
        using var res = await _http.GetAsync($"https://api.github.com/repos/{Repo}/releases/latest", ct);
        if (!res.IsSuccessStatusCode)
        {
            _log.LogInformation("Update check: GitHub answered {Status}", (int)res.StatusCode);
            return;
        }
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct));
        var tag = doc.RootElement.TryGetProperty("tag_name", out var t) ? t.GetString() ?? "" : "";
        var url = doc.RootElement.TryGetProperty("html_url", out var u) ? u.GetString() : null;
        if (url == null || !url.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase)) url = $"https://github.com/{Repo}/releases/latest";
        if (!Version.TryParse(tag.TrimStart('v', 'V'), out var latest)) return;
        if (Normalize(latest) <= Normalize(Current))
        {
            _log.LogInformation("Shturman is up to date ({Version})", Current.ToString(3));
            return;
        }

        var shown = latest.ToString(latest.Build >= 0 ? 3 : 2);
        _hub.Update(s =>
        {
            s.UpdateVersion = shown;
            s.UpdateUrl = url;
        });
        if (_announced == shown) return;
        _announced = shown;
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine($"  Update available: Shturman {shown}  ·  {url}");
        Console.ResetColor();
    }

    static Version Normalize(Version v) => new(v.Major, v.Minor, Math.Max(0, v.Build), Math.Max(0, v.Revision));
}
