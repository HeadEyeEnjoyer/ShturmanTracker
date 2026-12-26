using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Threading.Channels;

namespace TarkovLiveMap.Services;

public sealed record PlayerPosition(double X, double Y, double Z, double? Yaw, DateTimeOffset Time, string? MapKey,
    string? Kind = null);

public sealed record LastRaid(string? MapKey, DateTimeOffset? Start, DateTimeOffset End, string? Side, string? Mode, string? Server,
    double? QueueSeconds, double? LoadSeconds, int GroupSize, string? TimeVariant);

public sealed record QuestStatus(string Status, DateTimeOffset Time);

public sealed class GroupMember
{
    public string Aid = "";
    public string? Name, Side;
    public int? Level;
    public bool Ready;
    public Gear? Gear;
}

public sealed class GroupState
{
    public readonly Dictionary<string, GroupMember> Members = new();
    public List<GroupMember> PendingInvite = new();
    public string? PendingLeaderAid;
    public DateTimeOffset? PendingAt;
    public string? LeaderAid, MapKey, Side, TimeVariant;
    public double? EstimateSeconds;
    public DateTimeOffset? EstimateAt;

    public void Clear()
    {
        Members.Clear();
        PendingInvite = new();
        PendingLeaderAid = LeaderAid = MapKey = Side = TimeVariant = null;
        PendingAt = null;
        EstimateSeconds = null;
        EstimateAt = null;
    }

    public void AdoptPendingInvite(string? selfAid, DateTimeOffset now)
    {
        if (Members.Count > 0 || PendingInvite.Count == 0) return;
        if (PendingAt is { } at && now - at > TimeSpan.FromMinutes(10))
        {
            PendingInvite = new();
            return;
        }
        foreach (var m in PendingInvite.Where(m => m.Aid != selfAid)) Members[m.Aid] = m;
        LeaderAid ??= PendingLeaderAid;
        PendingInvite = new();
    }
}

public sealed class ArenaState
{
    public bool Running;
    public DateTimeOffset? Started;
    public string Phase = "offline";
    public string? Session, Version;
    public string? Map, Mode, Queue, Server, MatchId, CurrentKey;
    public int PartySize = 1, Deaths, Rounds;
    public DateTimeOffset? QueueStart, FoundAt, MatchStart;
    public double? QueueSeconds, LoadSeconds;

    public bool Busy => Phase is "matching" or "starting" or "match";

    public void StartSession(string session)
    {
        Session = session;
        Phase = "menu";
        PartySize = 1;
        Queue = null;
        QueueStart = null;
        ResetMatch();
    }

    public void ResetMatch()
    {
        Map = Mode = Server = MatchId = CurrentKey = null;
        Deaths = Rounds = 0;
        FoundAt = MatchStart = null;
        QueueSeconds = LoadSeconds = null;
    }
}

public sealed class LiveState
{
    public bool GameRunning;
    public DateTimeOffset? GameStarted;
    public readonly ArenaState Arena = new();
    public string? UpdateVersion, UpdateUrl;

    public string? ActiveGame
    {
        get
        {
            bool eft = GameRunning && Phase != "offline", arena = Arena.Running;
            if (eft && arena)
            {
                bool eftBusy = Phase is "matching" or "starting" or "raid";
                if (eftBusy != Arena.Busy) return Arena.Busy ? "arena" : "eft";
                return (Arena.Started ?? DateTimeOffset.MinValue) > (GameStarted ?? DateTimeOffset.MinValue) ? "arena" : "eft";
            }
            return arena ? "arena" : eft ? "eft" : null;
        }
    }

    public string Phase = "offline";
    public string? GameMode, GameLanguage, GameVersion, Session, SelfAid;
    public string? MapKey, RaidId, Server, CurrentRaidKey;
    public string? RaidSide;
    public bool InsuranceSeen;
    public DateTimeOffset? SpawnUntil;
    public readonly HashSet<string> KeysDone = new();
    public DateTimeOffset? QueueStart, RaidStart;
    public DateTimeOffset? RaidEnd;
    public double? QueueSeconds, LoadSeconds;
    public LastRaid? LastRaid;
    public readonly List<PlayerPosition> Trail = new();
    public readonly Dictionary<string, QuestStatus> PvpQuests = new(), PveQuests = new();
    public Dictionary<string, QuestStatus> Quests => GameMode == "pve" ? PveQuests : PvpQuests;
    public readonly GroupState Group = new();

    public void StartSession(string session)
    {
        Session = session;
        Phase = "menu";
        MapKey = RaidId = Server = CurrentRaidKey = null;
        RaidSide = null;
        SpawnUntil = null;
        InsuranceSeen = false;
        LastRaid = null;
        QueueStart = RaidStart = RaidEnd = null;
        QueueSeconds = LoadSeconds = null;
        Trail.Clear();
        Group.Clear();
    }

    public void LeaveRaid(DateTimeOffset end)
    {
        LastRaid = new LastRaid(MapKey, RaidStart, end, RaidSide, GameMode, Server, QueueSeconds, LoadSeconds, Group.Members.Count + 1, Group.TimeVariant);
        RaidId = Server = CurrentRaidKey = RaidSide = null;
        SpawnUntil = null;
        QueueStart = null;
        QueueSeconds = LoadSeconds = null;
    }
}

sealed class FeedItem
{
    public long Id;
    public DateTimeOffset Time;
    public string Kind = "info";
    public string Key = "";
    public Dictionary<string, object?>? Args;
    public string? QuestId, ItemId, MapKey, TraderId;
    public bool Live;
}

public sealed class EventHub
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    const int MaxFeed = 150;
    const int MaxTrail = 500;
    static readonly DateTimeOffset Started = DateTimeOffset.Now;

    readonly object _gate = new();
    readonly Dictionary<int, (Channel<string> Channel, string? Lang)> _subscribers = new();
    readonly List<FeedItem> _feed = new();
    readonly LiveState _state = new();
    readonly TarkovData _data;
    readonly EftPaths _paths;
    readonly KeyPlan _keys;
    readonly ILogger<EventHub> _log;
    Dictionary<string, JsonElement>? _english;
    int _nextSubscriber;
    long _nextFeedId;

    public EventHub(TarkovData data, EftPaths paths, KeyPlan keys, ILogger<EventHub> log)
    {
        _data = data;
        _paths = paths;
        _keys = keys;
        _log = log;
        _data.NamesLoaded += BroadcastState;
    }

    public event Action<DateTimeOffset, DateTimeOffset>? RaidEnded;

    public void RaiseRaidEnded(DateTimeOffset start, DateTimeOffset end) => RaidEnded?.Invoke(start, end);

    public (int Id, ChannelReader<string> Reader) Subscribe(string? lang)
    {
        var channel = Channel.CreateBounded<string>(new BoundedChannelOptions(200)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
        });
        lock (_gate)
        {
            var id = ++_nextSubscriber;
            _subscribers[id] = (channel, lang);
            return (id, channel.Reader);
        }
    }

    public int Subscribers
    {
        get { lock (_gate) return _subscribers.Count; }
    }

    public void Unsubscribe(int id)
    {
        lock (_gate)
        {
            if (_subscribers.Remove(id, out var sub)) sub.Channel.Writer.TryComplete();
        }
    }

    public static string Format(string evt, object payload) =>
        $"event: {evt}\ndata: {JsonSerializer.Serialize(payload, Json)}\n\n";

    void Broadcast(string evt, Func<string?, object> payload)
    {
        (Channel<string> Channel, string? Lang)[] targets;
        lock (_gate)
        {
            if (_subscribers.Count == 0) return;
            targets = _subscribers.Values.ToArray();
        }
        var messages = new Dictionary<string, string>();
        foreach (var (channel, lang) in targets)
        {
            if (!messages.TryGetValue(lang ?? "", out var message))
                messages[lang ?? ""] = message = Format(evt, payload(lang));
            channel.Writer.TryWrite(message);
        }
    }

    public void BroadcastState() => Broadcast("state", Snapshot);

    public T Read<T>(Func<LiveState, T> read)
    {
        lock (_gate) return read(_state);
    }

    public void Update(Action<LiveState> change, bool broadcast = true)
    {
        lock (_gate) change(_state);
        if (broadcast) BroadcastState();
    }

    public void Feed(string kind, string key, DateTimeOffset time, bool live, Dictionary<string, object?>? args = null,
        string? questId = null, string? itemId = null, string? mapKey = null, string? traderId = null)
    {
        var item = new FeedItem
        {
            Kind = kind, Key = key, Args = args, Time = time, Live = live,
            QuestId = questId, ItemId = itemId, MapKey = mapKey, TraderId = traderId,
        };
        lock (_gate)
        {
            item.Id = ++_nextFeedId;
            _feed.Add(item);
            if (_feed.Count > MaxFeed) _feed.RemoveRange(0, _feed.Count - MaxFeed);
        }
        if (!live) return;
        BroadcastState();
        if (_log.IsEnabled(LogLevel.Information)) _log.LogInformation("{Event}", ConsoleText(item));
    }

    string ConsoleText(FeedItem item)
    {
        var args = Render(item, "en");
        var key = item.Key == "fleaSold"
            ? "flea" + (args.GetValueOrDefault("price") != null ? "Price" : "") + (args.GetValueOrDefault("buyer") != null ? "Buyer" : "")
            : item.Key;
        var count = args.GetValueOrDefault("n") is { } n ? Convert.ToDouble(n, CultureInfo.InvariantCulture) : (double?)null;
        var template = EnglishText("feed." + key, count);
        if (template == null) return $"{item.Kind}: {item.Key}";
        return Regex.Replace(template, @"\{(\w+)\}", m =>
            args.TryGetValue(m.Groups[1].Value, out var v) && v != null ? ConsoleValue(m.Groups[1].Value, v) : "?");
    }

    static string ConsoleValue(string name, object value)
    {
        if (name is "queue" or "dur" && value is IConvertible)
        {
            var t = TimeSpan.FromSeconds(Math.Max(0, Convert.ToDouble(value, CultureInfo.InvariantCulture)));
            return t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss");
        }
        if (name == "price" && value is IConvertible) return Convert.ToInt64(value, CultureInfo.InvariantCulture).ToString("N0", CultureInfo.InvariantCulture) + " RUB";
        return Convert.ToString(value, CultureInfo.InvariantCulture) ?? "?";
    }

    string? EnglishText(string key, double? count)
    {
        if (_english == null)
        {
            try
            {
                var path = Path.Combine(AppContext.BaseDirectory, "wwwroot", "lang", "en.json");
                _english = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(File.ReadAllText(path)) ?? new();
            }
            catch (Exception)
            {
                _english = new();
            }
        }
        if (!_english.TryGetValue(key, out var text)) return null;
        if (text.ValueKind == JsonValueKind.String) return text.GetString();
        if (text.ValueKind != JsonValueKind.Object) return null;
        var form = count == 1 && text.TryGetProperty("one", out var one) ? one : text.TryGetProperty("other", out var other) ? other : default;
        return form.ValueKind == JsonValueKind.String ? form.GetString() : null;
    }

    public void AddPosition(PlayerPosition position, bool broadcast = true)
    {
        lock (_gate)
        {
            _state.Trail.Add(position);
            if (_state.Trail.Count > MaxTrail) _state.Trail.RemoveRange(0, _state.Trail.Count - MaxTrail);
        }
        if (broadcast) Broadcast("position", _ => position);
    }

    public void ClearTrail() => Update(s => s.Trail.Clear());

    Dictionary<string, object?> Render(FeedItem item, string? lang)
    {
        var args = item.Args != null ? new Dictionary<string, object?>(item.Args) : new Dictionary<string, object?>();
        if (item.MapKey != null) args["map"] = _data.MapName(item.MapKey, lang);
        if (item.QuestId != null) args["quest"] = _data.TaskName(item.QuestId, lang);
        if (item.ItemId != null) args["item"] = _data.ItemName(item.ItemId, lang);
        if (item.TraderId != null) args["trader"] = _data.TraderName(item.TraderId, lang);
        return args;
    }

    public object Squad(string? lang)
    {
        var (members, leader) = Read(s => (s.Group.Members.Values
            .Select(m => (m.Aid, m.Name, m.Level, m.Side, m.Ready, m.Gear)).ToArray(), s.Group.LeaderAid));
        return members.Select(m => new
        {
            name = m.Name, level = m.Level, side = m.Side, ready = m.Ready, leader = m.Aid == leader,
            gear = m.Gear != null ? SquadGear.View(m.Gear, _data, lang) : null,
        }).ToArray();
    }

    public object Snapshot(string? lang)
    {
        lock (_gate)
        {
            var s = _state;
            var screenshotsDir = _paths.ScreenshotsDir;
            var a = s.Arena;
            return new
            {
                now = DateTimeOffset.Now,
                started = Started,
                version = UpdateCheck.Current.ToString(3),
                update = s.UpdateVersion != null ? new { version = s.UpdateVersion, url = s.UpdateUrl } : null,
                game = s.ActiveGame,
                arena = new
                {
                    running = a.Running,
                    phase = a.Phase,
                    version = a.Version,
                    map = a.Map,
                    mapName = ArenaNames.Map(a.Map),
                    mode = a.Mode,
                    modeName = ArenaNames.Mode(a.Mode),
                    queue = a.Queue,
                    server = a.Server,
                    matchId = a.MatchId,
                    partySize = a.PartySize,
                    deaths = a.Deaths,
                    rounds = a.Rounds,
                    queueStart = a.QueueStart,
                    queueSeconds = a.QueueSeconds,
                    loadSeconds = a.LoadSeconds,
                    matchStart = a.MatchStart,
                },
                gameRunning = s.GameRunning,
                phase = s.Phase,
                gameMode = s.GameMode,
                gameLanguage = s.GameLanguage,
                gameLang = s.GameLanguage != null ? TarkovData.NormalizeLanguage(s.GameLanguage) : null,
                gameVersion = s.GameVersion,
                session = s.Session,
                mapKey = s.MapKey,
                mapName = s.MapKey != null ? _data.MapName(s.MapKey, lang) : null,
                raidSide = s.RaidSide,
                queueStart = s.QueueStart,
                queueSeconds = s.QueueSeconds,
                loadSeconds = s.LoadSeconds,
                raidStart = s.RaidStart,
                raidEnd = s.RaidEnd,
                raidId = s.RaidId,
                server = s.Server,
                lastRaid = s.LastRaid is { } r ? new
                {
                    mapKey = r.MapKey,
                    mapName = r.MapKey != null ? _data.MapName(r.MapKey, lang) : null,
                    end = r.End,
                    duration = r.Start.HasValue ? (r.End - r.Start.Value).TotalSeconds : (double?)null,
                    side = r.Side,
                    mode = r.Mode,
                    server = r.Server,
                    queueSeconds = r.QueueSeconds,
                    loadSeconds = r.LoadSeconds,
                    groupSize = r.GroupSize,
                    timeVariant = r.TimeVariant,
                } : null,
                trail = s.Trail.ToArray(),
                keys = _keys.All(),
                keysDone = s.KeysDone.ToArray(),
                quests = new Dictionary<string, QuestStatus>(s.Quests),
                unknownQuests = s.Quests.Count(q => q.Value.Status == "started" && _data.HasTask(q.Key) == false),
                group = new
                {
                    members = s.Group.Members.Values.Select(m => new
                    {
                        name = m.Name, level = m.Level, side = m.Side, ready = m.Ready,
                        leader = m.Aid == s.Group.LeaderAid, gear = m.Gear?.Time,
                    }).ToArray(),
                    selfLeader = s.Group.LeaderAid != null && s.Group.LeaderAid == s.SelfAid,
                    mapKey = s.Group.MapKey,
                    side = s.Group.Side,
                    timeVariant = s.Group.TimeVariant,
                    estimateSeconds = s.Group.EstimateSeconds,
                    estimateAt = s.Group.EstimateAt,
                },
                feed = _feed.OrderByDescending(f => f.Time).ThenByDescending(f => f.Id).Take(60).Select(f => new
                {
                    id = f.Id, time = f.Time, kind = f.Kind, key = f.Key, args = Render(f, lang), mapKey = f.MapKey, live = f.Live,
                }).ToArray(),
                logsDir = _paths.LogsDir,
                arenaLogsDir = _paths.ArenaLogsDir,
                screenshotsDir = screenshotsDir,
                screenshotsFound = Directory.Exists(screenshotsDir),
                dataStatus = _data.Status,
                dataError = _data.LastError,
            };
        }
    }
}
