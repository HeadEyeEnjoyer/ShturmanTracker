using System.Text.Json;

namespace TarkovLiveMap.Services;

public sealed class RaidRecord
{
    public string Key { get; set; } = "";
    public string MapKey { get; set; } = "";
    public string? Mode { get; set; }
    public DateTimeOffset Start { get; set; }
    public DateTimeOffset? End { get; set; }
    public double? QueueSeconds { get; set; }
    public double? LoadSeconds { get; set; }
    public string? Server { get; set; }
    public string? RaidId { get; set; }
    public int GroupSize { get; set; } = 1;
}

public sealed class ArenaRecord
{
    public string Key { get; set; } = "";
    public DateTimeOffset Start { get; set; }
    public DateTimeOffset? End { get; set; }
    public string? Map { get; set; }
    public string? Mode { get; set; }
    public string? Queue { get; set; }
    public double? QueueSeconds { get; set; }
    public double? LoadSeconds { get; set; }
    public int Deaths { get; set; }
    public int Rounds { get; set; }
    public int PartySize { get; set; } = 1;
    public string? Server { get; set; }
    public string? MatchId { get; set; }
    public bool Completed { get; set; }
}

public sealed record IncomeItem(string Id, int Count);

public sealed class IncomeRecord
{
    public string Key { get; set; } = "";
    public DateTimeOffset Time { get; set; }
    public string Kind { get; set; } = "other";
    public long Roubles { get; set; }
    public List<IncomeItem> Items { get; set; } = new();
    public string? QuestId { get; set; }
    public string? TraderId { get; set; }
    public string? SoldItemId { get; set; }
    public int SoldCount { get; set; }
    public string? Buyer { get; set; }
}

public sealed class HistoryStore : IDisposable
{
    static readonly TimeSpan LongestRaid = TimeSpan.FromMinutes(90);

    sealed class Data
    {
        public List<RaidRecord> Raids { get; set; } = new();
        public List<IncomeRecord> Income { get; set; } = new();
        public Dictionary<string, QuestStatus> Quests { get; set; } = new();
        public Dictionary<string, QuestStatus>? QuestsPve { get; set; }
        public List<ArenaRecord> Arena { get; set; } = new();
    }

    readonly string _path;
    readonly ILogger<HistoryStore> _log;
    readonly object _gate = new();
    readonly Dictionary<string, RaidRecord> _raids = new();
    readonly Dictionary<string, IncomeRecord> _income = new();
    readonly Dictionary<string, QuestStatus> _quests = new(), _questsPve = new();
    readonly Dictionary<string, ArenaRecord> _arena = new();
    readonly Timer _saveTimer;

    public HistoryStore(AppOptions opts, ILogger<HistoryStore> log)
    {
        _log = log;
        _path = Path.Combine(Path.GetDirectoryName(opts.CacheDir)!, "history.json");
        _saveTimer = new Timer(_ => Save(), null, Timeout.Infinite, Timeout.Infinite);
        Load();
    }

    void Load()
    {
        try
        {
            if (!File.Exists(_path)) return;
            var data = JsonSerializer.Deserialize<Data>(File.ReadAllText(_path), EventHub.Json);
            if (data == null) return;
            foreach (var r in Repair(data.Raids)) _raids[r.Key] = r;
            foreach (var i in data.Income) _income[i.Key] = i;
            foreach (var (id, q) in data.Quests ?? new())
                (data.QuestsPve == null && PlayedPve(q.Time) ? _questsPve : _quests)[id] = q;
            foreach (var (id, q) in data.QuestsPve ?? new()) _questsPve[id] = q;
            foreach (var m in data.Arena ?? new()) _arena[m.Key] = m;
        }
        catch (Exception ex)
        {
            var backup = _path + ".defekt";
            try { File.Copy(_path, backup, overwrite: true); } catch { }
            _log.LogWarning("history.json unreadable, copy saved as {Backup}: {Error}", backup, ex.Message);
        }
    }

    static List<RaidRecord> Repair(List<RaidRecord> raids)
    {
        var result = new List<RaidRecord>();
        var byId = new Dictionary<string, RaidRecord>();
        foreach (var raid in raids.OrderBy(r => r.Start))
        {
            if (raid.End - raid.Start > LongestRaid) raid.End = null;
            if (raid.RaidId != null && !byId.TryAdd(raid.RaidId, raid))
            {
                var first = byId[raid.RaidId];
                if (first.MapKey == raid.MapKey && raid.Start - first.Start < LongestRaid)
                {
                    first.End = raid.End ?? first.End;
                    continue;
                }
                raid.RaidId = raid.Server = null;
            }
            result.Add(raid);
        }
        return result;
    }

    bool PlayedPve(DateTimeOffset time) =>
        _raids.Values.MinBy(r => (r.Start - time).Duration())?.Mode == "pve";

    void Save()
    {
        string json;
        lock (_gate)
        {
            json = JsonSerializer.Serialize(new Data
            {
                Raids = _raids.Values.OrderBy(r => r.Start).ToList(),
                Income = _income.Values.OrderBy(i => i.Time).ToList(),
                Quests = new Dictionary<string, QuestStatus>(_quests),
                QuestsPve = new Dictionary<string, QuestStatus>(_questsPve),
                Arena = _arena.Values.OrderBy(m => m.Start).ToList(),
            }, EventHub.Json);
        }
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            var tmp = _path + ".tmp";
            File.WriteAllText(tmp, json);
            File.Move(tmp, _path, overwrite: true);
        }
        catch (Exception ex)
        {
            _log.LogWarning("history.json not saved: {Error}", ex.Message);
        }
    }

    void ScheduleSave() => _saveTimer.Change(TimeSpan.FromSeconds(2), Timeout.InfiniteTimeSpan);

    public void UpsertRaid(RaidRecord raid)
    {
        lock (_gate)
        {
            if (_raids.TryGetValue(raid.Key, out var existing) && raid.End == null) raid.End = existing.End;
            _raids[raid.Key] = raid;
        }
        ScheduleSave();
    }

    public RaidRecord? Rejoin(string raidId, string mapKey, DateTimeOffset time)
    {
        RaidRecord? raid;
        lock (_gate)
        {
            raid = _raids.Values.Where(r => r.RaidId == raidId && r.MapKey == mapKey && r.Start < time && time - r.Start < LongestRaid)
                .MinBy(r => r.Start);
            if (raid == null) return null;
            raid.End = null;
            _raids.Remove(RaidKey(time, mapKey));
        }
        ScheduleSave();
        return raid;
    }

    public static string RaidKey(DateTimeOffset start, string mapKey) => $"{start:yyyyMMddHHmmss}|{mapKey}";

    public void EndRaid(string key, DateTimeOffset end)
    {
        lock (_gate)
        {
            if (!_raids.TryGetValue(key, out var raid)) return;
            raid.End = end;
        }
        ScheduleSave();
    }

    public void AddIncome(IncomeRecord income)
    {
        bool added;
        lock (_gate) added = _income.TryAdd(income.Key, income);
        if (added) ScheduleSave();
    }

    public void SetQuest(string id, QuestStatus status, bool pve)
    {
        bool changed = false;
        var quests = pve ? _questsPve : _quests;
        lock (_gate)
        {
            if (!quests.TryGetValue(id, out var current) || status.Time >= current.Time && status != current)
            {
                quests[id] = status;
                changed = true;
            }
        }
        if (changed) ScheduleSave();
    }

    public void UpsertArena(ArenaRecord match)
    {
        lock (_gate)
        {
            if (_arena.TryGetValue(match.Key, out var existing) && match.End == null)
            {
                match.End = existing.End;
                match.Completed |= existing.Completed;
            }
            _arena[match.Key] = match;
        }
        ScheduleSave();
    }

    public List<ArenaRecord> ArenaMatches()
    {
        lock (_gate) return _arena.Values.OrderByDescending(m => m.Start).ToList();
    }

    public Dictionary<string, QuestStatus> Quests(bool pve)
    {
        lock (_gate) return new Dictionary<string, QuestStatus>(pve ? _questsPve : _quests);
    }

    public List<RaidRecord> Raids()
    {
        lock (_gate) return _raids.Values.OrderByDescending(r => r.Start).ToList();
    }

    public List<IncomeRecord> Income()
    {
        lock (_gate) return _income.Values.OrderByDescending(i => i.Time).ToList();
    }

    public void Dispose()
    {
        _saveTimer.Dispose();
        Save();
    }
}
