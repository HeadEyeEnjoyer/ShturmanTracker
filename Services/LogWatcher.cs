using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace TarkovLiveMap.Services;

public sealed class LogWatcher : BackgroundService
{
    static readonly Regex HeaderRx = new(
        @"^﻿?(?<time>\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}\.\d{3})[^|\r\n]*\|(?<ver>[^|\r\n]*)\|(?<level>[^|\r\n]*)\|(?<type>[^|\r\n]*)\|",
        RegexOptions.Multiline | RegexOptions.Compiled);
    static readonly Regex FileRx = new(@"\s(?<kind>application|push-notifications|backend|output)_\d+\.log$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    static readonly Regex SessionRx = new(
        @"^log_(?<y>\d{4})\.(?<mo>\d{1,2})\.(?<d>\d{1,2})_(?<h>\d{1,2})-(?<mi>\d{1,2})-(?<s>\d{1,2})",
        RegexOptions.Compiled);
    static readonly Regex SceneRx = new(@"scene preset path:(?<scene>maps/\S+?\.bundle)", RegexOptions.Compiled);
    static readonly Regex RealTimeRx = new(@"real:(?<t>[\d.,]+)", RegexOptions.Compiled);
    static readonly Regex LocationRx = new(@"Location: (?<v>[^,']+)", RegexOptions.Compiled);
    static readonly Regex ShortIdRx = new(@"shortId: (?<v>[A-Za-z0-9]+)", RegexOptions.Compiled);
    static readonly Regex SidRx = new(@"Sid: (?<v>[^,']+)", RegexOptions.Compiled);
    static readonly Regex ServerCodeRx = new(@"^(?<c>[a-z]{2})-(?<city>[a-z]+)", RegexOptions.Compiled);
    static readonly Regex LanguageRx = new(@"""Language"":\s*""(?<v>[^""]+)""", RegexOptions.Compiled);
    static readonly Regex NotificationRx = new(@"^Got notification \| (?<v>\w+)", RegexOptions.Compiled);
    static readonly Regex NicknameRx = new(@"""Nickname"":\s*""(?<v>[^""]+)""", RegexOptions.Compiled);
    static readonly Regex AccountIdRx = new(@"AccountId:(?<v>\d+)", RegexOptions.Compiled);
    static readonly Regex GroupIdRx = new(@"^Matching with group id:\s*(?<v>\S*)", RegexOptions.Compiled);
    static readonly Regex GameTimerRx = new(@"^GameTimer utcNow:\S+ \S+ start:\S+ \S+ escape:(?<esc>\S+ \S+)", RegexOptions.Compiled);
    static readonly Regex PositionRx = new(
        @"^Reason:\w+, Position:\((?<x>-?[\d.]+), (?<y>-?[\d.]+), (?<z>-?[\d.]+)\)", RegexOptions.Compiled);
    static readonly TimeSpan SpawnWindow = TimeSpan.FromSeconds(5);
    const string RoubleTpl = "5449016a4bdc2d6f028b456f";

    readonly EventHub _hub;
    readonly TarkovData _data;
    readonly EftPaths _paths;
    readonly HistoryStore _history;
    readonly ILogger<LogWatcher> _log;
    bool _live;
    bool _wasRunning;
    DateTimeOffset _lastEntry;

    public LogWatcher(EventHub hub, TarkovData data, EftPaths paths, HistoryStore history, ILogger<LogWatcher> log)
    {
        _hub = hub;
        _data = data;
        _paths = paths;
        _history = history;
        _log = log;
    }

    internal sealed class FileTail(string path)
    {
        public readonly string Path = path;
        public long Offset;
        public readonly StringBuilder Pending = new();
        public readonly Decoder Decoder = new UTF8Encoding(false).GetDecoder();
        public DateTime LastData = DateTime.UtcNow;
    }

    internal sealed record Entry(DateTimeOffset Time, string Version, string Type, string Message);

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        string? logsDir = null, session = null;
        var tails = new Dictionary<string, FileTail>(StringComparer.OrdinalIgnoreCase);
        var (pvp, pve) = (_history.Quests(false), _history.Quests(true));
        _hub.Update(s =>
        {
            foreach (var (id, q) in pvp) s.PvpQuests[id] = q;
            foreach (var (id, q) in pve) s.PveQuests[id] = q;
        }, broadcast: false);
        var nextDirLookup = DateTime.MinValue;
        var nextProcessCheck = DateTime.MinValue;

        while (!ct.IsCancellationRequested)
        {
            try
            {
                if (logsDir == null && DateTime.UtcNow >= nextDirLookup)
                {
                    logsDir = _paths.ResolveLogsDir();
                    nextDirLookup = DateTime.UtcNow.AddSeconds(15);
                    if (logsDir != null) _log.LogInformation("EFT logs: {Dir}", logsDir);
                }

                if (logsDir != null && Directory.Exists(logsDir))
                {
                    var sessions = Directory.EnumerateDirectories(logsDir, "log_*").OrderBy(SessionTime).ToList();
                    var newest = sessions.LastOrDefault();

                    if (session == null && newest != null)
                    {
                        _live = false;
                        foreach (var dir in sessions.Where(d => d != newest)) ReadWholeSession(dir);
                    }

                    if (newest != null && !string.Equals(newest, session, StringComparison.OrdinalIgnoreCase))
                    {
                        CloseOpenRaid();
                        _live = session != null;
                        session = newest;
                        tails.Clear();
                        _hub.Update(s => s.StartSession(Path.GetFileName(newest)), _live);
                        _log.LogInformation("EFT session: {Session}", Path.GetFileName(newest));
                    }

                    if (session != null)
                    {
                        PollSession(session, tails);
                        _live = true;
                    }
                }

                if (DateTime.UtcNow >= nextProcessCheck)
                {
                    CheckGameRunning(session);
                    nextProcessCheck = DateTime.UtcNow.AddSeconds(3);
                }
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Reading EFT logs failed");
            }

            try { await Task.Delay(500, ct); }
            catch (OperationCanceledException) { break; }
        }
    }

    void ReadWholeSession(string dir)
    {
        _hub.Update(s => s.StartSession(Path.GetFileName(dir)), broadcast: false);
        var entries = new List<Entry>();
        foreach (var file in LogFiles(dir).Where(f => !IsOutputLog(f)))
        {
            var tail = new FileTail(file);
            ReadNew(tail);
            entries.AddRange(TakeEntries(tail, flushAll: true));
        }
        foreach (var entry in entries.OrderBy(e => e.Time)) Handle(entry);
        CloseOpenRaid();
    }

    void CloseOpenRaid()
    {
        if (_hub.Read(s => s.CurrentRaidKey) is { } key) _history.EndRaid(key, _lastEntry);
    }

    void PollSession(string dir, Dictionary<string, FileTail> tails)
    {
        var entries = new List<Entry>();
        foreach (var file in LogFiles(dir))
        {
            if (!tails.TryGetValue(file, out var tail)) tails[file] = tail = new FileTail(file);
            ReadNew(tail);
            entries.AddRange(TakeEntries(tail, flushAll: !_live));
        }
        foreach (var entry in entries.OrderBy(e => e.Time)) Handle(entry);
    }

    internal static DateTime SessionTime(string dir)
    {
        var m = SessionRx.Match(Path.GetFileName(dir));
        if (m.Success)
        {
            int G(string name) => int.Parse(m.Groups[name].Value, CultureInfo.InvariantCulture);
            try
            {
                return new DateTime(G("y"), G("mo"), G("d"), G("h"), G("mi"), G("s"));
            }
            catch (ArgumentOutOfRangeException)
            {
            }
        }
        return Directory.GetCreationTime(dir);
    }

    static IEnumerable<string> LogFiles(string dir) =>
        Directory.EnumerateFiles(dir, "*.log")
            .Where(f => FileRx.IsMatch(Path.GetFileName(f)))
            .OrderBy(f => f, StringComparer.Ordinal);

    static bool IsOutputLog(string file) => FileRx.Match(Path.GetFileName(file)).Groups["kind"].Value == "output";

    internal static void ReadNew(FileTail tail)
    {
        try
        {
            using var fs = new FileStream(tail.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (fs.Length < tail.Offset)
            {
                tail.Offset = 0;
                tail.Pending.Clear();
                tail.Decoder.Reset();
            }
            if (fs.Length == tail.Offset) return;

            fs.Seek(tail.Offset, SeekOrigin.Begin);
            var buffer = new byte[Math.Min(fs.Length - tail.Offset, 16 * 1024 * 1024)];
            int read = 0, n;
            while (read < buffer.Length && (n = fs.Read(buffer, read, buffer.Length - read)) > 0) read += n;
            tail.Offset += read;

            var chars = new char[tail.Decoder.GetCharCount(buffer, 0, read)];
            tail.Decoder.GetChars(buffer, 0, read, chars, 0);
            tail.Pending.Append(chars);
            tail.LastData = DateTime.UtcNow;
        }
        catch (IOException)
        {
        }
    }

    internal static List<Entry> TakeEntries(FileTail tail, bool flushAll)
    {
        var entries = new List<Entry>();
        if (tail.Pending.Length == 0) return entries;

        var text = tail.Pending.ToString();
        var headers = HeaderRx.Matches(text);
        var idle = DateTime.UtcNow - tail.LastData > TimeSpan.FromSeconds(2);
        if (headers.Count == 0)
        {
            if (flushAll || idle) tail.Pending.Clear();
            return entries;
        }

        int complete = headers.Count - 1;
        if (flushAll || idle || (text.EndsWith('\n') && BracesBalanced(text, headers[^1].Index)))
            complete = headers.Count;

        for (int i = 0; i < complete; i++)
        {
            var header = headers[i];
            int bodyStart = header.Index + header.Length;
            int end = i + 1 < headers.Count ? headers[i + 1].Index : text.Length;
            var message = text[bodyStart..end].TrimEnd('\r', '\n');
            if (DateTime.TryParseExact(header.Groups["time"].Value, "yyyy-MM-dd HH:mm:ss.fff",
                    CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var time))
            {
                entries.Add(new Entry(new DateTimeOffset(time), header.Groups["ver"].Value,
                    header.Groups["type"].Value, message));
            }
        }

        int keepFrom = complete < headers.Count ? headers[complete].Index : text.Length;
        tail.Pending.Remove(0, keepFrom);
        return entries;
    }

    static bool BracesBalanced(string text, int start)
    {
        int depth = 0;
        for (int i = start; i < text.Length; i++)
        {
            if (text[i] == '{') depth++;
            else if (text[i] == '}') depth--;
        }
        return depth <= 0;
    }

    void Handle(Entry e)
    {
        _lastEntry = e.Time;
        try
        {
            switch (e.Type)
            {
                case "application": HandleApplication(e); break;
                case "push-notifications": HandlePush(e); break;
                case "backend": HandleBackend(e); break;
                case "output": HandleOutput(e); break;
            }
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "EFT log line not readable: {Line}", e.Message);
        }
    }

    void HandleBackend(Entry e)
    {
        if (e.Message.StartsWith("---> Request", StringComparison.Ordinal)
            && e.Message.Contains("/client/insurance/items/list/cost", StringComparison.Ordinal))
        {
            _hub.Update(s => s.InsuranceSeen = true, broadcast: false);
        }
    }

    void HandleOutput(Entry e)
    {
        if (!e.Message.StartsWith("GameTimer utcNow:", StringComparison.Ordinal)) return;
        var m = GameTimerRx.Match(e.Message);
        if (!m.Success || !DateTime.TryParseExact(m.Groups["esc"].Value, ["M/d/yyyy H:mm:ss", "M/d/yyyy h:mm:ss tt"],
                CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var escape))
            return;
        _hub.Update(s => s.RaidEnd = new DateTimeOffset(escape, TimeSpan.Zero), _live);
    }

    void HandleApplication(Entry e)
    {
        var msg = e.Message;

        if (msg.StartsWith("Session mode:", StringComparison.Ordinal))
        {
            var mode = msg["Session mode:".Length..].Trim();
            _hub.Update(s =>
            {
                s.GameMode = mode.Equals("pve", StringComparison.OrdinalIgnoreCase) ? "pve" : "regular";
                s.GameVersion = e.Version;
            }, _live);
        }
        else if (msg.StartsWith("Game settings:", StringComparison.Ordinal))
        {
            var m = LanguageRx.Match(msg);
            if (!m.Success) return;
            var lang = m.Groups["v"].Value;
            _data.SetDefaultLanguage(lang);
            _hub.Update(s => s.GameLanguage = lang, _live);
        }
        else if (msg.StartsWith("Matching with group id", StringComparison.Ordinal))
        {
            var groupId = GroupIdRx.Match(msg).Groups["v"].Value;
            string? side = null;
            int party = 1;
            _hub.Update(s =>
            {
                s.Phase = "matching";
                s.QueueStart = e.Time;
                s.QueueSeconds = s.LoadSeconds = null;
                s.MapKey = s.RaidId = s.Server = null;
                s.RaidStart = s.RaidEnd = null;
                s.Trail.Clear();
                if (string.IsNullOrEmpty(groupId)) s.Group.Clear();
                else s.Group.AdoptPendingInvite(s.SelfAid, e.Time);
                s.Group.EstimateSeconds = null;
                s.Group.EstimateAt = null;
                s.RaidSide = s.Group.Side is { } groupSide
                    ? groupSide.Equals("Savage", StringComparison.OrdinalIgnoreCase) ? "scav" : "pmc"
                    : s.InsuranceSeen ? "pmc" : "scav";
                side = s.RaidSide;
                party = s.Group.Members.Count + 1;
            }, _live);
            if (_live) _log.LogInformation("Searching for raid ({Side}, {Party})", side == "scav" ? "Scav" : "PMC",
                party > 1 ? $"group of {party}" : "solo");
        }
        else if (msg.StartsWith("scene preset path:", StringComparison.Ordinal))
        {
            var key = MapResolver.FromScene(SceneRx.Match(msg).Groups["scene"].Value);
            if (key == null) return;
            _hub.Update(s =>
            {
                s.MapKey = key;
                s.RaidId = s.Server = null;
                if (s.Phase is "menu" or "offline")
                {
                    s.Phase = "matching";
                    s.QueueStart ??= e.Time;
                }
            }, _live);
        }
        else if (msg.StartsWith("LocationLoaded:", StringComparison.Ordinal))
        {
            var seconds = RealSeconds(msg);
            _hub.Update(s => s.LoadSeconds = seconds, _live);
        }
        else if (msg.StartsWith("MatchingCompleted:", StringComparison.Ordinal))
        {
            var seconds = RealSeconds(msg);
            string? mapKey = null;
            _hub.Update(s =>
            {
                s.QueueSeconds = seconds;
                s.Phase = "starting";
                mapKey = s.MapKey;
            }, _live);
            _hub.Feed("match", "match", e.Time, _live, Args(("queue", seconds)), mapKey: mapKey);
        }
        else if (msg.StartsWith("TRACE-NetworkGameCreate profileStatus", StringComparison.Ordinal))
        {
            var key = MapResolver.FromNameId(LocationRx.Match(msg).Groups["v"].Value);
            var raidId = ShortIdRx.Match(msg) is { Success: true } id ? id.Groups["v"].Value : null;
            var server = ServerName(SidRx.Match(msg).Groups["v"].Value);
            _hub.Update(s =>
            {
                if (key != null) s.MapKey = key;
                s.RaidId = raidId;
                s.Server = server;
                if (s.Phase != "raid") s.Phase = "starting";
            }, _live);
        }
        else if (msg.StartsWith("GameStarting", StringComparison.Ordinal))
        {
            _hub.Update(s => { if (s.Phase != "raid") s.Phase = "starting"; }, _live);
        }
        else if (msg.StartsWith("GameStarted", StringComparison.Ordinal))
        {
            string? mapKey = null;
            RaidRecord? raid = null;
            _hub.Update(s =>
            {
                s.Phase = "raid";
                s.InsuranceSeen = false;
                mapKey = s.MapKey;
                if (s.RaidId != null && s.MapKey != null && _history.Rejoin(s.RaidId, s.MapKey, e.Time) is { } known)
                {
                    s.RaidStart = known.Start;
                    s.CurrentRaidKey = known.Key;
                    return;
                }
                s.RaidStart = e.Time;
                s.SpawnUntil = e.Time + SpawnWindow;
                s.KeysDone.Clear();
                s.Trail.Clear();
                if (s.MapKey == null) return;
                raid = new RaidRecord
                {
                    Key = HistoryStore.RaidKey(e.Time, s.MapKey),
                    MapKey = s.MapKey,
                    Mode = s.GameMode,
                    Start = e.Time,
                    QueueSeconds = s.QueueSeconds,
                    LoadSeconds = s.LoadSeconds,
                    Server = s.Server,
                    RaidId = s.RaidId,
                    GroupSize = s.Group.Members.Count + 1,
                };
                s.CurrentRaidKey = raid.Key;
            }, _live);
            if (raid != null) _history.UpsertRaid(raid);
            _hub.Feed("raid", "raid", e.Time, _live, mapKey: mapKey);
        }
        else if (msg.StartsWith("Reason:", StringComparison.Ordinal))
        {
            var m = PositionRx.Match(msg);
            if (!m.Success) return;
            double G(string name) => double.Parse(m.Groups[name].Value, CultureInfo.InvariantCulture);
            var (x, y, z) = (G("x"), G("y"), G("z"));
            string? mapKey = null;
            bool spawn = false;
            _hub.Update(s =>
            {
                if (s.Phase != "raid") return;
                mapKey = s.MapKey;
                spawn = e.Time <= s.SpawnUntil;
                s.SpawnUntil = null;
            }, broadcast: false);
            if (mapKey == null || !spawn) return;
            _hub.AddPosition(new PlayerPosition(x, y, z, null, e.Time, mapKey, "spawn"), _live);
            if (_live) _log.LogInformation("Spawn from log: {Map} x {X:0.0} y {Y:0.0} z {Z:0.0}", mapKey, x, y, z);
        }
        else if (msg.StartsWith("Network game matching cancelled", StringComparison.Ordinal)
                 || msg.StartsWith("Network game matching aborted", StringComparison.Ordinal))
        {
            string? mapKey = null;
            bool wasSearching = false;
            _hub.Update(s =>
            {
                wasSearching = s.Phase is "matching" or "starting";
                mapKey = s.MapKey;
                s.Phase = "menu";
                s.QueueStart = null;
            }, _live);
            if (wasSearching) _hub.Feed("cancel", "cancel", e.Time, _live, mapKey: mapKey);
        }
        else if (msg.StartsWith("PrepareSelectedProfileLocally", StringComparison.Ordinal)
                 || msg.StartsWith("SelectProfile", StringComparison.Ordinal))
        {
            string? mapKey = null, raidKey = null;
            DateTimeOffset? raidStart = null;
            bool raidEnded = false;
            var selfAid = AccountIdRx.Match(msg) is { Success: true } a ? a.Groups["v"].Value : null;
            _hub.Update(s =>
            {
                if (selfAid != null) s.SelfAid = selfAid;
                if (s.Phase == "raid" || s.CurrentRaidKey != null)
                {
                    raidEnded = true;
                    mapKey = s.MapKey;
                    raidStart = s.RaidStart;
                    raidKey = s.CurrentRaidKey;
                    s.LeaveRaid(e.Time);
                }
                if (s.Phase != "matching") s.Phase = "menu";
            }, broadcast: false);
            if (_live && !raidEnded) _hub.BroadcastState();
            if (raidEnded)
            {
                if (raidKey != null) _history.EndRaid(raidKey, e.Time);
                var duration = raidStart.HasValue ? (e.Time - raidStart.Value).TotalSeconds : (double?)null;
                _hub.Feed("raidEnd", duration != null ? "raidEnd" : "raidEndShort", e.Time, _live,
                    Args(("dur", duration)), mapKey: mapKey);
                if (_live && raidStart.HasValue) _hub.RaiseRaidEnded(raidStart.Value, e.Time);
            }
        }
    }

    void HandlePush(Entry e)
    {
        var m = NotificationRx.Match(e.Message);
        if (!m.Success) return;
        var brace = e.Message.IndexOf('{');
        if (brace < 0) return;
        var json = e.Message[brace..];
        var name = m.Groups["v"].Value;
        if (name == "ChatMessageReceived")
        {
            HandleChatMessage(e, json);
            return;
        }
        if (!name.StartsWith("GroupMatch", StringComparison.Ordinal)) return;

        try
        {
            using var doc = JsonDocument.Parse(json);
            HandleGroup(e, name, doc.RootElement);
        }
        catch (JsonException)
        {
        }
    }

    static void AddMember(LiveState s, GroupMember member)
    {
        if (member.Aid == s.SelfAid) return;
        if (s.Group.Members.TryGetValue(member.Aid, out var known)) member.Gear ??= known.Gear;
        s.Group.Members[member.Aid] = member;
    }

    static GroupMember ReadMember(JsonElement p) => new()
    {
        Aid = p.Prop("aid") is { } aid ? aid.GetRawText().Trim('"') : p.Str("_id") ?? "",
        Name = p.Prop("Info")?.Str("Nickname") ?? p.Str("Nickname"),
        Level = (int?)p.Prop("Info")?.Num("Level"),
        Side = p.Prop("Info")?.Str("Side"),
    };

    static string? AidOf(JsonElement root, string property = "aid") =>
        root.Prop(property) is { } v ? v.GetRawText().Trim('"') : null;

    void HandleGroup(Entry e, string name, JsonElement root)
    {
        switch (name)
        {
            case "GroupMatchInviteSend":
            {
                var members = root.Arr("members").Select(ReadMember).ToList();
                var from = AidOf(root, "from");
                var inviter = members.FirstOrDefault(x => x.Aid == from)?.Name ?? members.FirstOrDefault()?.Name;
                _hub.Update(s =>
                {
                    s.Group.PendingInvite = members;
                    s.Group.PendingLeaderAid = from;
                    s.Group.PendingAt = e.Time;
                }, _live);
                _hub.Feed("group", "groupInvite", e.Time, _live, Args(("name", inviter)));
                break;
            }
            case "GroupMatchInviteAccept":
            {
                var member = ReadMember(root);
                member.Gear = SquadGear.Read(root, e.Time);
                _hub.Update(s =>
                {
                    s.Group.AdoptPendingInvite(s.SelfAid, e.Time);
                    if (s.Group.Members.Count == 0) s.Group.LeaderAid ??= s.SelfAid;
                    AddMember(s, member);
                }, _live);
                _hub.Feed("group", "groupJoin", e.Time, _live, Args(("name", member.Name)));
                break;
            }
            case "GroupMatchInviteDecline":
                _hub.Feed("group", "groupDecline", e.Time, _live, Args(("name", root.Str("Nickname"))));
                break;
            case "GroupMatchRaidReady":
            {
                if (root.Prop("extendedProfile") is not { } profile) break;
                var member = ReadMember(profile);
                member.Ready = true;
                member.Gear = SquadGear.Read(profile, e.Time);
                _hub.Update(s =>
                {
                    s.Group.AdoptPendingInvite(s.SelfAid, e.Time);
                    AddMember(s, member);
                }, _live);
                break;
            }
            case "GroupMatchRaidNotReady":
            {
                var aid = AidOf(root);
                _hub.Update(s => { if (aid != null && s.Group.Members.TryGetValue(aid, out var x)) x.Ready = false; }, _live);
                break;
            }
            case "GroupMatchUserLeave":
            {
                var aid = AidOf(root);
                string? leaver = root.Str("Nickname");
                _hub.Update(s =>
                {
                    if (aid != null && aid == s.SelfAid) s.Group.Clear();
                    else if (aid != null && s.Group.Members.Remove(aid, out var x)) leaver ??= x.Name;
                }, _live);
                _hub.Feed("group", "groupLeave", e.Time, _live, Args(("name", leaver)));
                break;
            }
            case "GroupMatchWasRemoved":
                _hub.Update(s => s.Group.Clear(), _live);
                _hub.Feed("group", "groupDisband", e.Time, _live);
                break;
            case "GroupMatchLeaderChanged":
            {
                var owner = AidOf(root, "owner");
                _hub.Update(s =>
                {
                    s.Group.AdoptPendingInvite(s.SelfAid, e.Time);
                    s.Group.LeaderAid = owner;
                }, _live);
                break;
            }
            case "GroupMatchRaidSettings":
            {
                if (root.Prop("raidSettings") is not { } settings) break;
                var mapKey = MapResolver.FromNameId(settings.Str("location"));
                _hub.Update(s =>
                {
                    s.Group.AdoptPendingInvite(s.SelfAid, e.Time);
                    s.Group.MapKey = mapKey;
                    s.Group.Side = settings.Str("side");
                    s.Group.TimeVariant = settings.Str("timeVariant");
                }, _live);
                break;
            }
            case "GroupMatchStartGame":
            {
                var estimate = root.Num("estimate");
                _hub.Update(s =>
                {
                    s.Group.AdoptPendingInvite(s.SelfAid, e.Time);
                    s.Group.EstimateSeconds = estimate;
                    s.Group.EstimateAt = e.Time;
                }, _live);
                break;
            }
        }
    }

    static List<IncomeItem> ReadItems(JsonElement msg, out long roubles)
    {
        var items = new List<IncomeItem>();
        roubles = 0;
        if (msg.Prop("items") is not { } container) return items;
        foreach (var i in container.Arr("data"))
        {
            var tpl = i.Str("_tpl");
            if (tpl == null) continue;
            var count = (int)(i.Prop("upd")?.Num("StackObjectsCount") ?? 1);
            if (tpl == RoubleTpl) roubles += count;
            else items.Add(new IncomeItem(tpl, count));
        }
        return items;
    }

    void HandleChatMessage(Entry e, string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.Prop("message") is not { } msg) return;
            var type = (int)(msg.Num("type") ?? -1);
            var template = (msg.Str("templateId") ?? "").Split(' ');

            if (template.Length >= 2 && template[0].Length == 24 && type is 10 or 11 or 12)
            {
                var status = template[1] switch
                {
                    "description" => "started",
                    "successMessageText" => "completed",
                    "failMessageText" => "failed",
                    _ => null,
                };
                if (status == null) return;
                var questId = template[0];
                var repeatableTrader = template.Length >= 3 && template[2].Length == 24 ? template[2] : null;

                if (repeatableTrader == null)
                {
                    var quest = new QuestStatus(status, e.Time);
                    _history.SetQuest(questId, quest, _hub.Read(s => s.GameMode) == "pve");
                    _hub.Update(s =>
                    {
                        if (!s.Quests.TryGetValue(questId, out var known) || known.Time <= e.Time) s.Quests[questId] = quest;
                    }, _live);
                }
                var key = (repeatableTrader != null ? "repeatable" : "quest") + status switch
                {
                    "started" => "Started",
                    "completed" => "Completed",
                    _ => "Failed",
                };
                _hub.Feed("quest", key, e.Time, _live, questId: questId, traderId: repeatableTrader);

                if (status == "completed")
                {
                    var rewards = ReadItems(msg, out var rewardRoubles);
                    if (rewardRoubles > 0 || rewards.Count > 0)
                    {
                        _history.AddIncome(new IncomeRecord
                        {
                            Key = $"quest|{questId}|{e.Time:O}", Time = e.Time, Kind = "quest",
                            Roubles = rewardRoubles, Items = rewards,
                            QuestId = repeatableTrader == null ? questId : null,
                            TraderId = repeatableTrader,
                        });
                    }
                }
                return;
            }

            if (type == 4 && msg.Prop("systemData") is { } data && data.Str("soldItem") is { } itemId)
            {
                var count = (int)(data.Num("itemCount") ?? 1);
                var buyer = data.Str("buyerNickname");
                ReadItems(msg, out var roubles);
                _hub.Feed("flea", "fleaSold", e.Time, _live,
                    Args(("count", count), ("price", roubles > 0 ? roubles : null), ("buyer", buyer)), itemId: itemId);
                _history.AddIncome(new IncomeRecord
                {
                    Key = $"flea|{e.Time:O}|{itemId}|{count}", Time = e.Time, Kind = "flea",
                    Roubles = roubles, SoldItemId = itemId, SoldCount = count, Buyer = buyer,
                });
                return;
            }

            if (type is 7 or 8 or 13)
            {
                var items = ReadItems(msg, out var roubles);
                if (roubles == 0 && items.Count == 0) return;
                var kind = type == 8 ? "insurance" : "other";
                _history.AddIncome(new IncomeRecord
                {
                    Key = $"{kind}|{e.Time:O}|{msg.Str("templateId")}", Time = e.Time, Kind = kind,
                    Roubles = roubles, Items = items,
                });
                if (type == 8) _hub.Feed("income", "insurance", e.Time, _live, Args(("n", items.Count)));
            }
        }
        catch (JsonException)
        {
        }
    }

    void CheckGameRunning(string? session)
    {
        var (running, started) = ProcessRunning("EscapeFromTarkov", session, _paths.CustomLogsDir);

        bool changed = false;
        if (!running && _hub.Read(s => s.Phase == "raid")) CloseOpenRaid();
        _hub.Update(s =>
        {
            changed = s.GameRunning != running || (!running && s.Phase != "offline");
            s.GameRunning = running;
            s.GameStarted = running ? started : null;
            if (!running) s.Phase = "offline";
            else if (s.Phase == "offline") s.Phase = "menu";
        }, broadcast: false);
        if (!changed) return;
        _hub.BroadcastState();
        if (running != _wasRunning) _log.LogInformation(running ? "EFT started" : "EFT closed");
        _wasRunning = running;
    }

    internal static (bool Running, DateTimeOffset? Started) ProcessRunning(string processName, string? session, bool customLogs)
    {
        bool running = false, processKnown = false;
        DateTimeOffset? started = null;
        try
        {
            var processes = Process.GetProcessesByName(processName);
            running = processes.Length > 0;
            processKnown = true;
            foreach (var p in processes)
            {
                try { started ??= new DateTimeOffset(p.StartTime); }
                catch { }
                p.Dispose();
            }
        }
        catch
        {
        }
        if (!running && session != null && (!processKnown || customLogs))
        {
            try
            {
                running = Directory.EnumerateFiles(session)
                    .Any(f => DateTime.UtcNow - File.GetLastWriteTimeUtc(f) < TimeSpan.FromSeconds(90));
            }
            catch (IOException)
            {
            }
        }
        if (running && started == null && session != null) started = new DateTimeOffset(SessionTime(session));
        return (running, started);
    }

    static double? RealSeconds(string msg)
    {
        var m = RealTimeRx.Match(msg);
        return m.Success && double.TryParse(m.Groups["t"].Value.Replace(',', '.'), NumberStyles.Float,
            CultureInfo.InvariantCulture, out var v) ? v : null;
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
