using System.Text.RegularExpressions;

namespace TarkovLiveMap.Services;

public static class ArenaNames
{
    static readonly Regex WordRx = new(@"(?<=[a-z])(?=[A-Z0-9])|(?<=[0-9])(?=[A-Za-z])", RegexOptions.Compiled);

    public static string? Map(string? id) => id == null ? null : WordRx.Replace(id, " ");

    public static string? Mode(string? id) => id;
}

public sealed class ArenaWatcher : BackgroundService
{
    static readonly Regex FileRx = new(@"\slifecycle_\d+\.log$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    static readonly Regex RcidRx = new(@"rcid:Arena_(?<m>[A-Za-z0-9]+)", RegexOptions.Compiled);
    static readonly Regex ServerFoundRx = new(
        @"sid: (?<sid>\S+).*?shortId: (?<id>\S+).*?map: (?<map>\S+).*?mode: (?<mode>\S+)", RegexOptions.Compiled);
    static readonly Regex MapIdRx = new(@"^Arena_(?<m>[A-Za-z0-9]+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    static readonly Regex PartyRx = new(@"Party size: (?<n>\d+)", RegexOptions.Compiled);
    static readonly Regex QueueRx = new(@"^Trying to match via (?<q>.+)$", RegexOptions.Compiled);
    static readonly Regex ServerCodeRx = new(@"^(?<c>[A-Za-z]{2})-(?<city>[A-Za-z]+)", RegexOptions.Compiled);

    readonly EventHub _hub;
    readonly EftPaths _paths;
    readonly HistoryStore _history;
    readonly ILogger<ArenaWatcher> _log;
    bool _live;
    bool _feed;
    DateTimeOffset? _lastEntry;
    bool _wasRunning;

    public ArenaWatcher(EventHub hub, EftPaths paths, HistoryStore history, ILogger<ArenaWatcher> log)
    {
        _hub = hub;
        _paths = paths;
        _history = history;
        _log = log;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        string? logsDir = null, session = null;
        var tails = new Dictionary<string, LogWatcher.FileTail>(StringComparer.OrdinalIgnoreCase);
        var nextDirLookup = DateTime.MinValue;
        var nextProcessCheck = DateTime.MinValue;

        while (!ct.IsCancellationRequested)
        {
            try
            {
                if (logsDir == null && DateTime.UtcNow >= nextDirLookup)
                {
                    logsDir = _paths.ResolveArenaLogsDir();
                    nextDirLookup = DateTime.UtcNow.AddSeconds(30);
                    if (logsDir != null) _log.LogInformation("Arena logs: {Dir}", logsDir);
                }

                if (logsDir != null && Directory.Exists(logsDir))
                {
                    var sessions = Directory.EnumerateDirectories(logsDir, "log_*").OrderBy(LogWatcher.SessionTime).ToList();
                    var newest = sessions.LastOrDefault();

                    if (session == null && newest != null)
                    {
                        _live = _feed = false;
                        foreach (var dir in sessions.Where(d => d != newest)) ReadWholeSession(dir);
                    }

                    if (newest != null && !string.Equals(newest, session, StringComparison.OrdinalIgnoreCase))
                    {
                        if (session != null) CloseOpenMatch();
                        _live = session != null;
                        _feed = true;
                        session = newest;
                        tails.Clear();
                        _hub.Update(s => s.Arena.StartSession(Path.GetFileName(newest)), _live);
                    }

                    if (session != null)
                    {
                        PollSession(session, tails);
                        _live = true;
                    }
                }

                if (DateTime.UtcNow >= nextProcessCheck)
                {
                    CheckRunning(session);
                    nextProcessCheck = DateTime.UtcNow.AddSeconds(3);
                }
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Reading Arena logs failed");
            }

            try { await Task.Delay(500, ct); }
            catch (OperationCanceledException) { break; }
        }
    }

    void ReadWholeSession(string dir)
    {
        _hub.Update(s => s.Arena.StartSession(Path.GetFileName(dir)), broadcast: false);
        foreach (var file in LogFiles(dir))
        {
            var tail = new LogWatcher.FileTail(file);
            LogWatcher.ReadNew(tail);
            foreach (var entry in LogWatcher.TakeEntries(tail, flushAll: true)) Handle(entry);
        }
        CloseOpenMatch();
    }

    void PollSession(string dir, Dictionary<string, LogWatcher.FileTail> tails)
    {
        foreach (var file in LogFiles(dir))
        {
            if (!tails.TryGetValue(file, out var tail)) tails[file] = tail = new LogWatcher.FileTail(file);
            LogWatcher.ReadNew(tail);
            foreach (var entry in LogWatcher.TakeEntries(tail, flushAll: !_live)) Handle(entry);
        }
    }

    static IEnumerable<string> LogFiles(string dir) =>
        Directory.EnumerateFiles(dir, "*.log")
            .Where(f => FileRx.IsMatch(Path.GetFileName(f)))
            .OrderBy(f => f, StringComparer.Ordinal);

    void Handle(LogWatcher.Entry e)
    {
        if (e.Type != "lifecycle") return;
        _lastEntry = e.Time;
        try
        {
            HandleLifecycle(e, e.Message.Trim());
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "Arena log line not readable: {Line}", e.Message);
        }
    }

    void HandleLifecycle(LogWatcher.Entry e, string msg)
    {
        if (msg == "ApplicationState: Matching")
        {
            BeginQueue(e, partySize: null);
        }
        else if (msg == "Matching solo")
        {
            BeginQueue(e, partySize: 1);
        }
        else if (msg.StartsWith("Matching with group id", StringComparison.Ordinal))
        {
            var m = PartyRx.Match(msg);
            BeginQueue(e, m.Success ? int.Parse(m.Groups["n"].Value) : null);
        }
        else if (QueueRx.Match(msg) is { Success: true } queue)
        {
            var name = queue.Groups["q"].Value.Trim();
            _hub.Update(s => s.Arena.Queue = name, _live);
        }
        else if (msg == "MatchingProgressState: GameFound")
        {
            double? waited = null;
            _hub.Update(s =>
            {
                var a = s.Arena;
                a.QueueStart ??= e.Time;
                a.Phase = "starting";
                a.FoundAt = e.Time;
                a.QueueSeconds ??= (e.Time - a.QueueStart.Value).TotalSeconds;
                waited = a.QueueSeconds;
            }, _live);
            Feed("match", "arenaFound", e.Time, Args(("queue", waited)));
        }
        else if (msg.StartsWith("Loading scene preset", StringComparison.Ordinal))
        {
            if (RcidRx.Match(msg) is not { Success: true } m) return;
            var map = m.Groups["m"].Value;
            _hub.Update(s => s.Arena.Map = map, _live);
        }
        else if (msg.StartsWith("Server found.", StringComparison.Ordinal))
        {
            if (ServerFoundRx.Match(msg) is not { Success: true } m) return;
            var server = ServerName(m.Groups["sid"].Value);
            var mode = m.Groups["mode"].Value;
            var matchId = m.Groups["id"].Value;
            var mapId = MapIdRx.Match(m.Groups["map"].Value) is { Success: true } id ? id.Groups["m"].Value : null;
            _hub.Update(s =>
            {
                var a = s.Arena;
                a.Server = server;
                a.Mode = mode;
                a.MatchId = matchId;
                if (a.Map == null && !string.IsNullOrEmpty(mapId)) a.Map = char.ToUpperInvariant(mapId[0]) + mapId[1..];
            }, _live);
        }
        else if (msg == "GameplayState: Running")
        {
            StartMatch(e);
        }
        else if (msg == "GameplayState: Dead")
        {
            _hub.Update(s => { if (s.Arena.Phase == "match") s.Arena.Deaths++; }, _live);
        }
        else if (msg == "GameplayState: Finished")
        {
            _hub.Update(s => { if (s.Arena.Phase == "match") s.Arena.Rounds++; }, _live);
        }
        else if (msg == "GameplayState: MatchEnd" || msg.StartsWith("Selecting Profile", StringComparison.Ordinal))
        {
            EndMatch(e.Time, completed: true);
        }
        else if (msg.StartsWith("Matching cancelled", StringComparison.Ordinal)
                 || msg == "RegularMatchingOperation: CancellationRequested")
        {
            CancelQueue(e);
        }
        else if (msg.StartsWith("Cancel matching (rematch)", StringComparison.Ordinal))
        {
            _hub.Update(s =>
            {
                s.Arena.ResetMatch();
                s.Arena.Phase = "matching";
            }, _live);
        }
        else if (msg is "ApplicationState: Idle" or "IdleState: Menu")
        {
            var phase = _hub.Read(s => s.Arena.Phase);
            if (phase == "match") EndMatch(e.Time, completed: false);
            else if (phase is "matching" or "starting") CancelQueue(e);
            else if (phase != "menu") _hub.Update(s => s.Arena.Phase = "menu", _live);
        }
    }

    void BeginQueue(LogWatcher.Entry e, int? partySize)
    {
        bool started = false;
        int party = 1;
        _hub.Update(s =>
        {
            var a = s.Arena;
            if (a.Phase is not ("matching" or "starting"))
            {
                a.ResetMatch();
                a.QueueStart = e.Time;
                a.Queue = null;
                started = true;
            }
            a.Phase = "matching";
            a.Version = e.Version;
            if (partySize != null) a.PartySize = partySize.Value;
            party = a.PartySize;
        }, _live);
        if (_live && started) _log.LogInformation("Arena: searching for match");
        else if (_live && partySize != null) _log.LogInformation("Arena: party size {Party}", party);
    }

    void CancelQueue(LogWatcher.Entry e)
    {
        bool wasSearching = false;
        _hub.Update(s =>
        {
            var a = s.Arena;
            wasSearching = a.Phase is "matching" or "starting";
            if (!wasSearching) return;
            a.Phase = "menu";
            a.QueueStart = null;
            a.ResetMatch();
        }, _live);
        if (wasSearching) Feed("cancel", "arenaCancel", e.Time);
    }

    void StartMatch(LogWatcher.Entry e)
    {
        ArenaRecord? match = null;
        _hub.Update(s =>
        {
            var a = s.Arena;
            if (a.Phase == "match") return;
            a.Phase = "match";
            a.MatchStart = e.Time;
            if (a.FoundAt is { } found) a.LoadSeconds = (e.Time - found).TotalSeconds;
            a.CurrentKey = $"{e.Time:yyyyMMddHHmmss}|{a.MatchId ?? a.Map ?? "arena"}";
            match = Record(a);
        }, _live);
        if (match == null) return;
        _history.UpsertArena(match);
        Feed("raid", "arenaMatch", e.Time, Args(("map", ArenaNames.Map(match.Map))));
    }

    void EndMatch(DateTimeOffset time, bool completed)
    {
        ArenaRecord? match = null;
        _hub.Update(s =>
        {
            var a = s.Arena;
            if (a.Phase != "match") return;
            match = Record(a);
            match.End = time;
            match.Completed = completed;
            a.Phase = "menu";
            a.QueueStart = null;
            a.ResetMatch();
        }, _live);
        if (match == null) return;
        _history.UpsertArena(match);
        Feed("raidEnd", "arenaEnd", time, Args(("map", ArenaNames.Map(match.Map)), ("dur", (time - match.Start).TotalSeconds)));
    }

    void CloseOpenMatch()
    {
        if (_lastEntry is { } last) EndMatch(last, completed: false);
        _hub.Update(s =>
        {
            if (s.Arena.Phase is "matching" or "starting")
            {
                s.Arena.Phase = "menu";
                s.Arena.QueueStart = null;
                s.Arena.ResetMatch();
            }
        }, broadcast: false);
    }

    static ArenaRecord Record(ArenaState a) => new()
    {
        Key = a.CurrentKey ?? "",
        Start = a.MatchStart ?? DateTimeOffset.Now,
        Map = a.Map,
        Mode = a.Mode,
        Queue = a.Queue,
        QueueSeconds = a.QueueSeconds,
        LoadSeconds = a.LoadSeconds,
        Deaths = a.Deaths,
        Rounds = a.Rounds,
        PartySize = a.PartySize,
        Server = a.Server,
        MatchId = a.MatchId,
    };

    void CheckRunning(string? session)
    {
        var (running, started) = LogWatcher.ProcessRunning("EscapeFromTarkovArena", session, _paths.CustomArenaLogsDir);
        if (!running && _hub.Read(s => s.Arena.Phase == "match") && _lastEntry is { } last) EndMatch(last, completed: false);

        bool changed = false;
        _hub.Update(s =>
        {
            var a = s.Arena;
            changed = a.Running != running || (!running && a.Phase != "offline") || (running && a.Phase == "offline");
            a.Running = running;
            a.Started = running ? started : null;
            if (!running)
            {
                a.Phase = "offline";
                a.QueueStart = null;
                a.ResetMatch();
            }
            else if (a.Phase == "offline") a.Phase = "menu";
        }, broadcast: false);
        if (!changed) return;
        _hub.BroadcastState();
        if (running != _wasRunning) _log.LogInformation(running ? "Arena started" : "Arena closed");
        _wasRunning = running;
    }

    void Feed(string kind, string key, DateTimeOffset time, Dictionary<string, object?>? args = null)
    {
        if (_feed) _hub.Feed(kind, key, time, _live, args);
    }

    static string? ServerName(string sid)
    {
        if (string.IsNullOrWhiteSpace(sid)) return null;
        var host = sid.Split('_')[0];
        var m = ServerCodeRx.Match(host);
        return m.Success ? $"{m.Groups["c"].Value.ToUpperInvariant()}-{m.Groups["city"].Value.ToUpperInvariant()} ({host})" : host;
    }

    static Dictionary<string, object?> Args(params (string Key, object? Value)[] values) =>
        values.ToDictionary(v => v.Key, v => v.Value);
}
