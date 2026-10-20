using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TarkovLiveMap.Services;

public sealed class DiscordPresence : BackgroundService
{
    public const string ClientId = "1559594050099609681";

    public static bool Available => ClientId.Length > 0;

    const string DiscordInvite = "https://discord.gg/DBBNZa57jM";

    const int OpHandshake = 0, OpFrame = 1, OpClose = 2, OpPing = 3, OpPong = 4;
    static readonly TimeSpan Resend = TimeSpan.FromMinutes(5);
    static readonly JsonSerializerOptions Json = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    readonly EventHub _hub;
    readonly TarkovData _data;
    readonly UserSettings _settings;
    readonly ILogger<DiscordPresence> _log;
    NamedPipeClientStream? _pipe;
    string _summary = "";

    public DiscordPresence(EventHub hub, TarkovData data, UserSettings settings, ILogger<DiscordPresence> log)
    {
        _hub = hub;
        _data = data;
        _settings = settings;
        _log = log;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!Available) return;
        string? sent = null;
        var sentAt = DateTime.MinValue;
        var nextConnect = DateTime.MinValue;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var activity = _settings.DiscordPresence ? BuildActivity() : null;
                if (activity == null)
                {
                    if (_pipe != null) await SetActivityAsync("null", ct);
                    if (sent != null) _log.LogInformation("Discord status cleared");
                    Disconnect();
                    sent = null;
                }
                else
                {
                    var json = JsonSerializer.Serialize(activity, Json);
                    if ((json != sent || DateTime.UtcNow - sentAt > Resend) && (_pipe != null || DateTime.UtcNow >= nextConnect))
                    {
                        if (_pipe == null && !await ConnectAsync(ct)) nextConnect = DateTime.UtcNow.AddSeconds(20);
                        else
                        {
                            await SetActivityAsync(json, ct);
                            if (json != sent) _log.LogInformation("Discord status: {Status}", _summary);
                            sent = json;
                            sentAt = DateTime.UtcNow;
                        }
                    }
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                if (ex is not (IOException or ObjectDisposedException or TimeoutException or OperationCanceledException))
                    _log.LogWarning("Discord status failed: {Error}", ex.Message);
                Disconnect();
                sent = null;
                nextConnect = DateTime.UtcNow.AddSeconds(20);
            }

            try { await Task.Delay(3000, ct); }
            catch (OperationCanceledException) { break; }
        }
        Disconnect();
    }

    object? BuildActivity()
    {
        var s = _hub.Read(st => new
        {
            st.GameRunning, st.Phase, st.MapKey, st.GameMode, st.QueueStart, st.RaidStart, st.RaidEnd, st.RaidSide,
            Party = st.Group.Members.Count, GroupMap = st.Group.MapKey, Game = st.ActiveGame,
        });
        if (s.Game == "arena") return BuildArenaActivity();
        if (!s.GameRunning || s.Phase == "offline") return null;

        const string lang = "en";
        var mapKey = s.MapKey ?? (s.Phase is "matching" or "starting" ? s.GroupMap : null);
        var map = mapKey != null ? _data.MapName(mapKey, lang) : null;
        var pve = s.GameMode == "pve" ? "PvE" : null;
        var party = s.Party > 0 ? ServerText.PresenceText("group", n: s.Party + 1) : ServerText.PresenceText("solo");
        var side = s.RaidSide switch { "scav" => "Scav", "pmc" => "PMC", _ => null };
        string T(string key) => ServerText.PresenceText(map != null ? key + "Map" : key, map);

        string details;
        string? state = string.Join(" · ", new[] { side, party, pve }.Where(p => p != null));
        long? start = null, end = null;
        switch (s.Phase)
        {
            case "matching":
                details = T("search");
                start = s.QueueStart?.ToUnixTimeMilliseconds();
                break;
            case "starting":
                details = T("load");
                break;
            case "raid":
                details = T("raid");
                start = s.RaidStart?.ToUnixTimeMilliseconds();
                if (s.RaidEnd is { } raidEnd) end = raidEnd.ToUnixTimeMilliseconds();
                else if (start != null && mapKey != null && _data.RaidMinutes(mapKey) is { } minutes)
                    end = start + minutes * 60_000L;
                break;
            default:
                details = ServerText.PresenceText("menu");
                state = pve;
                break;
        }
        return Activity(details, state, start, end);
    }

    object? BuildArenaActivity()
    {
        var a = _hub.Read(st => new
        {
            st.Arena.Phase, st.Arena.Map, st.Arena.Mode, st.Arena.PartySize, st.Arena.QueueStart, st.Arena.MatchStart,
        });
        var map = ArenaNames.Map(a.Map);
        var party = a.PartySize > 1 ? ServerText.PresenceText("group", n: a.PartySize) : ServerText.PresenceText("solo");
        var state = string.Join(" · ", new[] { ArenaNames.Mode(a.Mode), party }.Where(p => p != null));
        return a.Phase switch
        {
            "matching" => Activity("Arena · Searching for match", party, a.QueueStart?.ToUnixTimeMilliseconds(), null),
            "starting" => Activity(map != null ? $"Arena · Loading {map}" : "Arena · Match loading", state, null, null),
            "match" => Activity(map != null ? $"Arena · {map}" : "Arena · In match", state, a.MatchStart?.ToUnixTimeMilliseconds(), null),
            "offline" => null,
            _ => Activity("Arena · In menu", null, null, null),
        };
    }

    object Activity(string details, string? state, long? start, long? end)
    {
        _summary = string.IsNullOrEmpty(state) ? details : $"{details} | {state}";
        return new
        {
            details,
            state = string.IsNullOrEmpty(state) ? null : state,
            timestamps = start != null ? new { start, end } : null,
            assets = new { large_image = "logo", large_text = "Shturman Tracker" },
            buttons = DiscordInvite.Length > 0 ? new[] { new { label = "Join Shturman Discord", url = DiscordInvite } } : null,
            instance = false,
        };
    }

    async Task<bool> ConnectAsync(CancellationToken ct)
    {
        for (var i = 0; i < 10; i++)
        {
            var pipe = new NamedPipeClientStream(".", $"discord-ipc-{i}", PipeDirection.InOut, PipeOptions.Asynchronous);
            try
            {
                await pipe.ConnectAsync(500, ct);
                await WriteFrameAsync(pipe, OpHandshake, $$"""{"v":1,"client_id":"{{ClientId}}"}""", ct);
                var (op, body) = await ReadFrameAsync(pipe, ct);
                if (op == OpFrame && body.Contains("\"READY\""))
                {
                    _pipe = pipe;
                    _log.LogInformation("Discord connected");
                    return true;
                }
                _log.LogWarning("Discord refused: {Body}", body);
            }
            catch (Exception ex) when (ex is IOException or TimeoutException or UnauthorizedAccessException
                                           or OperationCanceledException && !ct.IsCancellationRequested)
            {
            }
            await pipe.DisposeAsync();
        }
        return false;
    }

    async Task SetActivityAsync(string activityJson, CancellationToken ct)
    {
        var pipe = _pipe ?? throw new InvalidOperationException();
        var payload = $$"""{"cmd":"SET_ACTIVITY","args":{"pid":{{Environment.ProcessId}},"activity":{{activityJson}}},"nonce":"{{Guid.NewGuid():N}}"}""";
        await WriteFrameAsync(pipe, OpFrame, payload, ct);
        while (true)
        {
            var (op, body) = await ReadFrameAsync(pipe, ct);
            if (op == OpPing) await WriteFrameAsync(pipe, OpPong, body, ct);
            else if (op == OpClose) throw new IOException(body);
            else if (op == OpFrame) return;
        }
    }

    static async Task WriteFrameAsync(Stream pipe, int op, string json, CancellationToken ct)
    {
        var body = Encoding.UTF8.GetBytes(json);
        var frame = new byte[8 + body.Length];
        BitConverter.GetBytes(op).CopyTo(frame, 0);
        BitConverter.GetBytes(body.Length).CopyTo(frame, 4);
        body.CopyTo(frame, 8);
        await pipe.WriteAsync(frame, ct);
        await pipe.FlushAsync(ct);
    }

    static async Task<(int Op, string Body)> ReadFrameAsync(Stream pipe, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        var header = new byte[8];
        await pipe.ReadExactlyAsync(header, timeout.Token);
        var length = BitConverter.ToInt32(header, 4);
        if (length is < 0 or > 1 << 20) throw new IOException("Discord frame length");
        var body = new byte[length];
        await pipe.ReadExactlyAsync(body, timeout.Token);
        return (BitConverter.ToInt32(header, 0), Encoding.UTF8.GetString(body));
    }

    void Disconnect()
    {
        _pipe?.Dispose();
        _pipe = null;
    }
}
