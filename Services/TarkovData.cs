using System.Collections.Concurrent;
using System.Runtime;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TarkovLiveMap.Services;

public sealed record ItemDetails(string? Image, string? Caliber, int? Penetration, int? ArmorClass);

sealed record ItemInfo(string? Name, string? Short, long Price, string? Category, string? Icon, ItemDetails Details);

sealed record BringOption(string Id, string? Name, string? Icon);

sealed class BringNeed
{
    public string Kind { get; init; } = "";
    public int Count { get; set; }
    public BringOption[] Options { get; init; } = [];
}

sealed record MapEntry(string Key, string Layout, string Name, string? NameId, string? ScenePath, int? RaidDuration,
    JsonElement Config, JsonElement Api);

sealed class ModeData
{
    public required JsonDocument Maps { get; init; }
    public required JsonDocument Tasks { get; init; }
    public required Dictionary<string, ItemInfo> Items { get; init; }
    public required Dictionary<string, string?> Categories { get; init; }
    public required Dictionary<string, string?> Traders { get; init; }
    public DateTime Loaded { get; } = DateTime.UtcNow;
}

public sealed class TarkovData
{
    const string ConfigUrl = "https://raw.githubusercontent.com/the-hideout/tarkov-dev/main/src/data/maps.json";
    const string ApiBase = "https://json.tarkov.dev/";
    static readonly TimeSpan MaxAge = TimeSpan.FromHours(6);
    static readonly HashSet<string> SupportedLanguages =
        ["en", "de", "ru", "fr", "es", "it", "ja", "ko", "pl", "pt", "sk", "tr", "zh", "cs", "hu", "ro"];
    static readonly Dictionary<string, string> EftLanguageCodes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ge"] = "de", ["ch"] = "zh", ["cz"] = "cs", ["jp"] = "ja", ["kr"] = "ko",
        ["po"] = "pt", ["tu"] = "tr", ["es-mx"] = "es",
    };
    static readonly JsonSerializerOptions OutputJson = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    readonly HttpClient _http;
    readonly ILogger<TarkovData> _log;
    readonly string _cacheDir;
    readonly SemaphoreSlim _gate = new(1, 1);
    readonly Dictionary<string, ModeData> _modes = new();
    readonly ConcurrentDictionary<string, Dictionary<string, string>> _languages = new();
    readonly ConcurrentDictionary<string, List<MapEntry>> _entries = new();
    readonly ConcurrentDictionary<string, string> _mapJson = new();
    readonly ConcurrentDictionary<string, string> _mapNames = new();
    JsonDocument? _config;
    DateTime _configLoaded;
    DateTime _refreshRequested = DateTime.MinValue;
    volatile string _defaultLanguage = "en";

    public event Action? NamesLoaded;

    public string Status { get; private set; } = "idle";
    public string? LastError { get; private set; }

    public TarkovData(AppOptions opts, ILogger<TarkovData> log)
    {
        _log = log;
        _cacheDir = opts.CacheDir;
        Directory.CreateDirectory(Path.Combine(_cacheDir, "svg"));
        _http = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("Shturman/1.0");
    }

    public static string NormalizeMode(string? mode) =>
        string.Equals(mode, "pve", StringComparison.OrdinalIgnoreCase) ? "pve" : "regular";

    public static string NormalizeLanguage(string? lang)
    {
        if (string.IsNullOrWhiteSpace(lang)) return "en";
        var code = EftLanguageCodes.TryGetValue(lang, out var mapped) ? mapped : lang.ToLowerInvariant();
        return SupportedLanguages.Contains(code) ? code : "en";
    }

    public void SetDefaultLanguage(string? gameLanguage) => _defaultLanguage = NormalizeLanguage(gameLanguage);

    string ResolveLanguage(string? lang) =>
        string.IsNullOrWhiteSpace(lang) || lang == "auto" ? _defaultLanguage : NormalizeLanguage(lang);

    Dictionary<string, string>? Translations(string? lang) =>
        _languages.TryGetValue(ResolveLanguage(lang), out var t) ? t
        : _languages.TryGetValue(_defaultLanguage, out t) ? t
        : _languages.TryGetValue("en", out t) ? t : null;

    public string MapName(string key, string? lang = null) =>
        _mapNames.TryGetValue($"{ResolveLanguage(lang)}|{key}", out var name) ? name
        : _mapNames.TryGetValue($"{_defaultLanguage}|{key}", out name) ? name
        : _mapNames.TryGetValue($"en|{key}", out name) ? name
        : string.Join(' ', key.Split('-').Select(p => p.Length > 0 ? char.ToUpperInvariant(p[0]) + p[1..] : p));

    public string? TaskName(string id, string? lang = null) =>
        Translations(lang)?.GetValueOrDefault($"{id} name") ?? ExtraQuests.Quests.GetValueOrDefault(id)?.Name;

    public string? ItemName(string id, string? lang = null) => Translations(lang)?.GetValueOrDefault($"{id} Name");

    public string? ItemShortName(string id, string? lang = null) => Translations(lang)?.GetValueOrDefault($"{id} ShortName");

    public string? TraderName(string id, string? lang = null) => Translations(lang)?.GetValueOrDefault($"{id} Nickname");

    public bool? HasTask(string id) =>
        ExtraQuests.Quests.ContainsKey(id) ? true : Translations(null) is { } t ? t.ContainsKey($"{id} name") : null;

    public int? RaidMinutes(string key) =>
        _entries.Values.SelectMany(list => list).FirstOrDefault(e => e.Key == key)?.RaidDuration;

    ItemInfo? DefaultItem(string id)
    {
        lock (_modes)
        {
            return _modes.TryGetValue("regular", out var md) && md.Items.TryGetValue(id, out var it) ? it : null;
        }
    }

    public long ItemValue(string id) => DefaultItem(id)?.Price ?? 0;

    public string? ItemIcon(string id) => DefaultItem(id)?.Icon;

    public ItemDetails? ItemDetails(string id) => DefaultItem(id)?.Details;

    public bool ItemsLoaded
    {
        get { lock (_modes) return _modes.ContainsKey("regular"); }
    }

    public async Task WarmupAsync(CancellationToken ct = default) => await GetEntriesAsync(null, null, ct);

    public async Task RefreshAsync(CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            _refreshRequested = DateTime.UtcNow;
            _config = null;
            _modes.Clear();
            _languages.Clear();
            _entries.Clear();
            _mapJson.Clear();
        }
        finally
        {
            _gate.Release();
        }
        await WarmupAsync(ct);
    }

    public async Task<IReadOnlyList<object>> GetMapListAsync(string? mode, string? lang, CancellationToken ct)
    {
        var (entries, _, _) = await GetEntriesAsync(mode, lang, ct);
        return entries.Select(e => (object)new
        {
            key = e.Key,
            name = e.Name,
            raidDuration = e.RaidDuration,
            hasSvg = e.Config.Str("svgPath") != null,
            hasTiles = e.Config.Str("tilePath") != null,
        }).ToList();
    }

    public async Task<string?> GetMapJsonAsync(string key, string? mode, string? lang, CancellationToken ct)
    {
        var (entries, md, translations) = await GetEntriesAsync(mode, lang, ct);
        var entry = entries.FirstOrDefault(e => e.Key == key);
        if (entry == null) return null;
        var cacheKey = $"{NormalizeMode(mode)}|{ResolveLanguage(lang)}|{md.Loaded.Ticks}|{key}";
        return _mapJson.GetOrAdd(cacheKey, _ => BuildMapJson(entry, md, translations));
    }

    public async Task<string?> GetSvgFileAsync(string key, CancellationToken ct)
    {
        var config = await EnsureConfigAsync(ct);
        string? url = null;
        foreach (var group in config.RootElement.EnumerateArray())
        {
            foreach (var cfg in group.Arr("maps"))
            {
                if (cfg.Str("projection") != "interactive") continue;
                if (group.Str("normalizedName") == key || cfg.Strings("altMaps").Contains(key)) url = cfg.Str("svgPath");
            }
        }
        if (url == null) return null;

        var file = Path.Combine(_cacheDir, "svg", Path.GetFileName(new Uri(url).AbsolutePath));
        if (!IsFresh(file, TimeSpan.FromDays(7)))
        {
            try
            {
                await DownloadAsync(url, file, ct);
            }
            catch (Exception ex) when (File.Exists(file))
            {
                _log.LogWarning("SVG {Url} not updated, using cache: {Error}", url, ex.Message);
            }
        }
        return file;
    }

    async Task<(List<MapEntry> Entries, ModeData Mode, Dictionary<string, string> Translations)> GetEntriesAsync(
        string? mode, string? lang, CancellationToken ct)
    {
        var m = NormalizeMode(mode);
        var l = ResolveLanguage(lang);
        var config = await EnsureConfigAsync(ct);
        var md = await EnsureModeAsync(m, ct);
        var translations = await EnsureLanguageAsync(l, ct);
        var entries = _entries.GetOrAdd($"{m}|{l}|{md.Loaded.Ticks}", _ => BuildEntries(config, md, translations));
        var added = false;
        foreach (var e in entries)
        {
            if (!_mapNames.TryAdd($"{l}|{e.Key}", e.Name)) _mapNames[$"{l}|{e.Key}"] = e.Name;
            else added = true;
        }
        if (added) NamesLoaded?.Invoke();
        return (entries, md, translations);
    }

    async Task<JsonDocument> EnsureConfigAsync(CancellationToken ct)
    {
        if (_config != null && DateTime.UtcNow - _configLoaded < MaxAge) return _config;
        await _gate.WaitAsync(ct);
        try
        {
            if (_config == null || DateTime.UtcNow - _configLoaded >= MaxAge)
            {
                _config = await LoadDocumentAsync(ConfigUrl, "maps-config.json", ct);
                _configLoaded = DateTime.UtcNow;
                _entries.Clear();
            }
            return _config;
        }
        finally
        {
            _gate.Release();
        }
    }

    async Task<ModeData> EnsureModeAsync(string mode, CancellationToken ct)
    {
        lock (_modes)
        {
            if (_modes.TryGetValue(mode, out var cached) && DateTime.UtcNow - cached.Loaded < MaxAge) return cached;
        }
        await _gate.WaitAsync(ct);
        try
        {
            lock (_modes)
            {
                if (_modes.TryGetValue(mode, out var cached) && DateTime.UtcNow - cached.Loaded < MaxAge) return cached;
            }
            Status = "loading";
            _log.LogInformation("Loading tarkov.dev data ({Mode})...", mode);
            var maps = await LoadDocumentAsync($"{ApiBase}{mode}/maps", $"{mode}_maps.json", ct);
            var tasks = await LoadDocumentAsync($"{ApiBase}{mode}/tasks", $"{mode}_tasks.json", ct);
            Dictionary<string, ItemInfo> items;
            Dictionary<string, string?> categories;
            using (var itemsDoc = await LoadDocumentAsync($"{ApiBase}{mode}/items", $"{mode}_items.json", ct))
            {
                (items, categories) = ParseItems(itemsDoc.RootElement.Prop("data") ?? default);
            }
            var traders = new Dictionary<string, string?>();
            try
            {
                using var tradersDoc = await LoadDocumentAsync($"{ApiBase}{mode}/traders", $"{mode}_traders.json", ct);
                if (tradersDoc.RootElement.Prop("data") is { ValueKind: JsonValueKind.Object } data)
                {
                    foreach (var t in data.EnumerateObject()) traders[t.Name] = t.Value.Str("name");
                }
            }
            catch (Exception ex)
            {
                _log.LogWarning("Trader data unavailable: {Error}", ex.Message);
            }

            var md = new ModeData { Maps = maps, Tasks = tasks, Items = items, Categories = categories, Traders = traders };
            lock (_modes) _modes[mode] = md;
            _entries.Clear();
            _mapJson.Clear();
            Status = "ready";
            LastError = null;
            _ = Task.Run(ReleaseMemoryAsync, CancellationToken.None);
            return md;
        }
        catch (Exception ex)
        {
            Status = "error";
            LastError = ex.Message;
            throw;
        }
        finally
        {
            _gate.Release();
        }
    }

    async Task<Dictionary<string, string>> EnsureLanguageAsync(string lang, CancellationToken ct)
    {
        if (_languages.TryGetValue(lang, out var cached)) return cached;
        await _gate.WaitAsync(ct);
        try
        {
            if (_languages.TryGetValue(lang, out cached)) return cached;
            var dict = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var l in lang == "en" ? new[] { "en" } : new[] { "en", lang })
            {
                foreach (var source in new[] { "maps", "items", "tasks", "traders" })
                {
                    try
                    {
                        using var doc = await LoadDocumentAsync($"{ApiBase}regular/{source}_{l}", $"regular_{source}_{l}.json", ct);
                        foreach (var p in doc.RootElement.Obj("data"))
                        {
                            if (p.Value.ValueKind == JsonValueKind.String) dict[p.Name] = p.Value.GetString()!;
                        }
                    }
                    catch (Exception ex) when (l != "en" || source == "traders")
                    {
                        _log.LogWarning("Translation {Source}_{Lang} missing: {Error}", source, l, ex.Message);
                    }
                }
            }
            _languages[lang] = dict;
            return dict;
        }
        finally
        {
            _gate.Release();
        }
    }

    static async Task ReleaseMemoryAsync()
    {
        await Task.Delay(TimeSpan.FromSeconds(10));
        GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
    }

    bool IsFresh(string path, TimeSpan maxAge)
    {
        if (!File.Exists(path)) return false;
        var written = File.GetLastWriteTimeUtc(path);
        return DateTime.UtcNow - written < maxAge && written > _refreshRequested;
    }

    async Task<JsonDocument> LoadDocumentAsync(string url, string fileName, CancellationToken ct)
    {
        var path = Path.Combine(_cacheDir, fileName);
        if (!IsFresh(path, MaxAge))
        {
            try
            {
                await DownloadAsync(url, path, ct);
            }
            catch (Exception ex) when (File.Exists(path))
            {
                _log.LogWarning("{File} not updated, using cache: {Error}", fileName, ex.Message);
            }
        }
        await using var fs = File.OpenRead(path);
        return await JsonDocument.ParseAsync(fs, cancellationToken: ct);
    }

    async Task DownloadAsync(string url, string path, CancellationToken ct)
    {
        using var response = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();
        var tmp = path + ".tmp";
        await using (var fs = File.Create(tmp))
        {
            await response.Content.CopyToAsync(fs, ct);
        }
        File.Move(tmp, path, overwrite: true);
    }

    static (Dictionary<string, ItemInfo>, Dictionary<string, string?>) ParseItems(JsonElement data)
    {
        var items = new Dictionary<string, ItemInfo>(StringComparer.Ordinal);
        foreach (var p in data.Obj("items"))
        {
            var it = p.Value;
            var price = it.Num("avg24hPrice") ?? 0;
            if (price <= 0) price = it.Arr("sellToTrader").Select(s => s.Num("priceRUB") ?? 0).DefaultIfEmpty(0).Max();
            if (price <= 0) price = it.Num("basePrice") ?? 0;
            items[p.Name] = new ItemInfo(it.Str("name"), it.Str("shortName"), (long)price,
                it.Strings("handbookCategories").FirstOrDefault(), it.Str("iconLink"), ParseDetails(data, it));
        }
        var categories = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var p in data.Obj("handbookCategories")) categories[p.Name] = p.Value.Str("name");
        return (items, categories);
    }

    static ItemDetails ParseDetails(JsonElement data, JsonElement item)
    {
        var properties = item.Prop("properties") ?? default;
        var image = item.Str("baseImageLink");
        if (properties.Str("defaultPreset") is { } preset)
            image = data.Prop("items")?.Prop(preset)?.Str("baseImageLink") ?? image;
        var caliber = properties.Str("caliber");
        return new ItemDetails(image, caliber != null ? string.Intern(caliber) : null,
            (int?)properties.Num("penetrationPower"), (int?)properties.Num("class"));
    }

    List<MapEntry> BuildEntries(JsonDocument config, ModeData md, Dictionary<string, string> tr)
    {
        var apiMaps = new Dictionary<string, JsonElement>();
        foreach (var p in (md.Maps.RootElement.Prop("data") ?? default).Obj("maps"))
        {
            var key = p.Value.Str("normalizedName");
            if (key == null) continue;
            apiMaps[key] = p.Value;
            MapResolver.Register(p.Value.Str("nameId"), p.Value.Str("scenePath"), key);
        }

        var list = new List<MapEntry>();
        foreach (var group in config.RootElement.EnumerateArray())
        {
            foreach (var cfg in group.Arr("maps"))
            {
                if (cfg.Str("projection") != "interactive") continue;
                var keys = new List<string>();
                if (group.Str("normalizedName") is { } baseKey) keys.Add(baseKey);
                keys.AddRange(cfg.Strings("altMaps"));
                foreach (var key in keys)
                {
                    if (!apiMaps.TryGetValue(key, out var api)) continue;
                    list.Add(new MapEntry(key, keys[0], T(tr, api.Str("name")) ?? key, api.Str("nameId"), api.Str("scenePath"),
                        (int?)api.Num("raidDuration"), cfg, api));
                }
            }
        }
        return list.OrderBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    static string? T(Dictionary<string, string> tr, string? key) =>
        key == null ? null : tr.TryGetValue(key, out var value) ? value : key;

    static double R(double v) => Math.Round(v, 2);

    static double[]? P(JsonElement? p) =>
        p is { ValueKind: JsonValueKind.Object } v
            ? [R(v.Num("x") ?? 0), R(v.Num("y") ?? 0), R(v.Num("z") ?? 0)]
            : null;

    static double[][]? Outline(JsonElement e, string name)
    {
        var points = e.Arr(name).Select(v => new[] { R(v.Num("x") ?? 0), R(v.Num("z") ?? 0) }).ToArray();
        return points.Length > 0 ? points : null;
    }

    string BuildMapJson(MapEntry entry, ModeData md, Dictionary<string, string> tr)
    {
        string? Tr(string? key) => T(tr, key);
        var api = entry.Api;
        var root = md.Maps.RootElement.Prop("data") ?? default;
        var mapId = api.Str("id");

        var b = entry.Config.Arr("bounds").Select(c => c.EnumerateArray().Select(v => v.GetDouble()).ToArray()).ToArray();
        bool InBounds(double[]? p) =>
            p != null && (b.Length != 2 ||
                          (p[0] >= Math.Min(b[0][0], b[1][0]) && p[0] <= Math.Max(b[0][0], b[1][0]) &&
                           p[2] >= Math.Min(b[0][1], b[1][1]) && p[2] <= Math.Max(b[0][1], b[1][1])));

        var items = new Dictionary<string, object>();
        var lootCategories = new Dictionary<string, string>();
        void UseItem(string id)
        {
            if (items.ContainsKey(id) || !md.Items.TryGetValue(id, out var it)) return;
            items[id] = new { n = Tr(it.Name), s = Tr(it.Short), p = it.Price, c = it.Category, i = it.Icon };
            if (it.Category != null && !lootCategories.ContainsKey(it.Category))
                lootCategories[it.Category] = Tr(md.Categories.GetValueOrDefault(it.Category)) ?? it.Category;
        }
        string? ItemLabel(string? id)
        {
            if (id == null) return null;
            UseItem(id);
            return md.Items.TryGetValue(id, out var it) ? Tr(it.Name) : id;
        }

        var switchNames = api.Arr("switches").Where(s => s.Str("id") != null)
            .GroupBy(s => s.Str("id")!).ToDictionary(g => g.Key, g => Tr(g.First().Str("name")) ?? "");
        var extractNames = api.Arr("extracts").Where(x => x.Str("id") != null)
            .GroupBy(x => x.Str("id")!).ToDictionary(g => g.Key, g => Tr(g.First().Str("name")) ?? "");

        var extracts = api.Arr("extracts").Select(x => new
        {
            name = Tr(x.Str("name")),
            faction = x.Str("faction") is "pmc" or "scav" ? x.Str("faction") : "shared",
            pos = P(x.Prop("position")),
            outline = Outline(x, "outline"),
            top = x.Num("top"),
            bottom = x.Num("bottom"),
            switches = x.Strings("switches").Select(s => switchNames.GetValueOrDefault(s)).Where(n => !string.IsNullOrEmpty(n)).ToArray(),
            transferItem = x.Prop("transferItem") is { } ti && ti.Str("item") is { } tid
                ? $"{(int)(ti.Num("count") ?? 1)}× {ItemLabel(tid)}"
                : null,
        }).Where(x => x.pos != null).ToList();

        var transits = api.Arr("transits").Select(t => new
        {
            name = Tr(t.Str("description")),
            pos = P(t.Prop("position")),
            outline = Outline(t, "outline"),
            top = t.Num("top"),
            bottom = t.Num("bottom"),
        }).Where(t => t.pos != null).ToList();

        var mobs = root.Obj("mobs").ToDictionary(p => p.Name,
            p => (Name: Tr(p.Value.Str("name")) ?? p.Name, Id: p.Value.Str("normalizedName") ?? p.Name));
        (string Name, string Id) Mob(string? id) =>
            id != null && mobs.TryGetValue(id, out var mob) ? mob : (id ?? "?", id ?? "?");

        var bosses = api.Arr("bosses").Select(bs =>
        {
            var mob = Mob(bs.Str("mob"));
            var counts = bs.Arr("escorts").ToList();
            return new
            {
                name = mob.Name,
                id = mob.Id,
                chance = bs.Num("spawnChance"),
                spawnKeys = bs.Arr("spawnLocations").Select(l => l.Str("spawnKey")).Where(k => k != null).ToArray(),
                locations = bs.Arr("spawnLocations").Select(l => new { name = Tr(l.Str("name")), chance = l.Num("chance") }).ToArray(),
                escorts = counts.Select(es =>
                {
                    var amounts = es.Arr("amount").Select(a => (int)(a.Num("count") ?? 0)).ToList();
                    var amount = amounts.Count == 0 ? "" : amounts.Min() == amounts.Max() ? $"{amounts.Min()}" : $"{amounts.Min()}–{amounts.Max()}";
                    return new { name = Mob(es.Str("mob")).Name, amount };
                }).ToArray(),
            };
        }).ToList();

        var spawns = new List<object>();
        foreach (var s in api.Arr("spawns"))
        {
            var pos = P(s.Prop("position"));
            if (!InBounds(pos)) continue;
            var sides = s.Strings("sides").ToHashSet();
            var categories = s.Strings("categories").ToHashSet();
            var zone = s.Str("zoneName");
            string? type = null;
            string[]? bossNames = null;
            if (categories.Contains("boss"))
            {
                var matching = bosses.Where(x => zone != null && x.spawnKeys.Contains(zone)).GroupBy(x => x.id).Select(g => g.First()).ToList();
                if (matching.Count > 0)
                {
                    type = "boss";
                    bossNames = matching.Select(x => $"{x.name} ({Math.Round((x.chance ?? 0) * 100)}%)").ToArray();
                }
                else if (categories.Contains("bot") && sides.Contains("scav"))
                {
                    type = "scav";
                }
            }
            else if (categories.Contains("player"))
            {
                if (sides.Contains("pmc") || sides.Contains("all")) type = "pmc";
            }
            else if (categories.Contains("sniper"))
            {
                type = "sniper";
            }
            else if (sides.Contains("scav") && (categories.Contains("bot") || categories.Contains("all")))
            {
                type = "scav";
            }
            if (type != null) spawns.Add(new { type, pos, zone = Tr(zone), bosses = bossNames });
        }

        var containerDefs = root.Obj("lootContainers").ToDictionary(p => p.Name,
            p => (Name: Tr(p.Value.Str("name")) ?? p.Name, Id: p.Value.Str("normalizedName") ?? p.Name));
        var containerTypes = new Dictionary<string, string>();
        var containers = new List<object>();
        foreach (var c in api.Arr("lootContainers"))
        {
            var pos = P(c.Prop("position"));
            if (!InBounds(pos) || c.Str("lootContainer") is not { } cid || !containerDefs.TryGetValue(cid, out var def)) continue;
            containerTypes[def.Id] = def.Name;
            containers.Add(new { t = def.Id, pos });
        }

        var loose = new List<object>();
        foreach (var l in api.Arr("lootLoose"))
        {
            var pos = P(l.Prop("position"));
            if (!InBounds(pos)) continue;
            var ids = l.Strings("items").Where(md.Items.ContainsKey).Distinct().ToArray();
            if (ids.Length == 0) continue;
            foreach (var id in ids) UseItem(id);
            loose.Add(new { pos, items = ids });
        }

        var locks = api.Arr("locks").Select(l =>
        {
            var key = l.Str("key");
            if (key != null) UseItem(key);
            return new { type = l.Str("lockType"), key, power = l.Bool("needsPower"), pos = P(l.Prop("position")) };
        }).Where(l => l.pos != null).ToList();

        var hazards = HazardAreas.Merge(api.Arr("hazards")
            .Select(h => (h, pos: P(h.Prop("position"))))
            .Where(x => x.pos != null)
            .Select(x => new HazardAreas.Raw(x.h.Str("hazardType") ?? "hazard", x.pos!, Outline(x.h, "outline"),
                x.h.Num("top"), x.h.Num("bottom"))));

        var switches = api.Arr("switches").Select(s => new
        {
            name = Tr(s.Str("name")),
            type = s.Str("switchType"),
            pos = P(s.Prop("position")),
            activates = s.Arr("activates").Select(a =>
                a.Str("extract") is { } ex && extractNames.TryGetValue(ex, out var en) ? en
                : a.Str("switch") is { } sw && switchNames.TryGetValue(sw, out var sn) ? sn
                : null).Where(n => !string.IsNullOrEmpty(n)).ToArray(),
        }).Where(s => s.pos != null).ToList();

        var weaponDefs = root.Obj("stationaryWeapons").ToDictionary(p => p.Name, p => Tr(p.Value.Str("name")) ?? p.Name);
        var weapons = api.Arr("stationaryWeapons").Select(w => new
        {
            name = w.Str("stationaryWeapon") is { } wid && weaponDefs.TryGetValue(wid, out var wn) ? wn : null,
            pos = P(w.Prop("position")),
        }).Where(w => w.pos != null).ToList();

        var btrStops = api.Arr("btrStops").Select(s => new
        {
            name = Tr(s.Str("name")),
            pos = new[] { R(s.Num("x") ?? 0), R(s.Num("y") ?? 0), R(s.Num("z") ?? 0) },
        }).ToList();

        var artillery = (api.Prop("artillery")?.Arr("zones") ?? Enumerable.Empty<JsonElement>()).Select(z => new
        {
            pos = P(z.Prop("position")),
            outline = Outline(z, "outline"),
        }).Where(z => z.pos != null).ToList();

        var tasksData = md.Tasks.RootElement.Prop("data") ?? default;
        var questItems = tasksData.Obj("questItems")
            .ToDictionary(p => p.Name, p => new BringOption(p.Name, Tr(p.Value.Str("name")), p.Value.Str("iconLink")));

        BringOption Option(string id) =>
            md.Items.TryGetValue(id, out var it) ? new BringOption(id, Tr(it.Name), it.Icon)
            : questItems.TryGetValue(id, out var q) ? q
            : new BringOption(id, id, null);

        void AddNeed(List<BringNeed> needs, string kind, int count, IEnumerable<string> ids)
        {
            var options = ids.Distinct().Select(Option).ToArray();
            if (options.Length == 0) return;
            var key = string.Join(',', options.Select(x => x.Id));
            var existing = needs.FirstOrDefault(n => n.Kind == kind && string.Join(',', n.Options.Select(x => x.Id)) == key);
            if (existing == null) needs.Add(new BringNeed { Kind = kind, Count = Math.Max(1, count), Options = options });
            else if (kind is not ("wear" or "weapon")) existing.Count += Math.Max(1, count);
        }

        var quests = new List<object>();
        var seen = new HashSet<string>();
        foreach (var tp in tasksData.Obj("tasks"))
        {
            var task = tp.Value;
            var objectives = new List<object>();
            var bring = new List<BringNeed>();
            foreach (var o in task.Arr("objectives"))
            {
                var zones = o.Arr("zones").Where(z => z.Str("map") == mapId).Select(z => new
                {
                    pos = P(z.Prop("position")),
                    outline = Outline(z, "outline"),
                    top = z.Num("top"),
                    bottom = z.Num("bottom"),
                }).Where(z => z.pos != null).ToArray();
                var points = o.Arr("possibleLocations").Where(l => l.Str("map") == mapId)
                    .SelectMany(l => l.Arr("positions")).Select(x => P(x)).Where(x => x != null).ToArray();
                var onMap = zones.Length > 0 || points.Length > 0 || o.Strings("maps").Contains(mapId!);
                if (!onMap) continue;

                var count = (int)(o.Num("count") ?? 1);
                switch (o.Str("type"))
                {
                    case "mark" when o.Str("markerItem") is { } marker: AddNeed(bring, "mark", count, [marker]); break;
                    case "plantItem": AddNeed(bring, "plant", count, o.Strings("items")); break;
                    case "plantQuestItem" when o.Str("questItem") is { } planted: AddNeed(bring, "quest", count, [planted]); break;
                    case "useItem": AddNeed(bring, "use", count, o.Strings("useAny")); break;
                }
                var wearing = o.Arr("wearing").Where(g => g.ValueKind == JsonValueKind.Array)
                    .SelectMany(g => g.EnumerateArray()).Select(x => x.Str("id")).OfType<string>().ToList();
                if (wearing.Count > 0) AddNeed(bring, "wear", 1, wearing);
                var requiredWeapons = o.Strings("usingWeapon").ToList();
                if (requiredWeapons.Count is > 0 and <= 3) AddNeed(bring, "weapon", 1, requiredWeapons);

                objectives.Add(new
                {
                    id = o.Str("id"),
                    desc = Tr(o.Str("description")),
                    type = o.Str("type"),
                    optional = o.Bool("optional"),
                    count = o.Num("count"),
                    fir = o.Bool("foundInRaid"),
                    item = o.Str("questItem") is { } qi && questItems.TryGetValue(qi, out var questItem) ? questItem.Name : null,
                    items = o.Strings("items").Take(3).Select(ItemLabel).ToArray(),
                    zones,
                    points,
                });
            }
            if (objectives.Count == 0) continue;
            seen.Add(task.Str("id") ?? tp.Name);
            var keys = task.Arr("neededKeys").Where(k => k.Str("map") == mapId)
                .SelectMany(k => k.Strings("keys")).Distinct().Select(ItemLabel).ToArray();
            quests.Add(new
            {
                id = task.Str("id") ?? tp.Name,
                name = Tr(task.Str("name")),
                trader = task.Str("trader") is { } tid ? Tr(md.Traders.GetValueOrDefault(tid)) : null,
                kappa = task.Bool("kappaRequired"),
                lightkeeper = task.Bool("lightkeeperRequired"),
                level = task.Num("minPlayerLevel"),
                wiki = task.Str("wikiLink"),
                keys,
                bring,
                objectives,
            });
        }

        foreach (var extra in ExtraQuests.Quests.Values.Where(q => q.Maps.Contains(entry.Key) && !seen.Contains(q.Id)))
        {
            var bring = new List<BringNeed>();
            foreach (var o in extra.Objectives.Where(o => o.Bring != null)) AddNeed(bring, o.Kind, o.Count ?? 1, [o.Bring!]);
            quests.Add(new
            {
                id = extra.Id,
                name = extra.Name,
                trader = extra.Trader != null ? Tr(md.Traders.GetValueOrDefault(extra.Trader)) : null,
                kappa = false,
                lightkeeper = false,
                level = (double?)null,
                wiki = (string?)null,
                keys = Array.Empty<string>(),
                bring,
                objectives = extra.Objectives.Select((o, i) => new
                {
                    id = $"{extra.Id}-{i}",
                    desc = o.Text,
                    type = o.Bring != null ? "plantItem" : "visit",
                    optional = false,
                    count = (double?)o.Count,
                    fir = false,
                    item = (string?)null,
                    items = o.Bring != null ? new[] { ItemLabel(o.Bring) } : Array.Empty<string?>(),
                    zones = Array.Empty<object>(),
                    points = Array.Empty<double[]>(),
                }).ToArray(),
            });
        }

        var result = new
        {
            key = entry.Key,
            layout = entry.Layout,
            name = entry.Name,
            nameId = entry.NameId,
            raidDuration = entry.RaidDuration,
            players = api.Prop("players"),
            description = Tr(api.Str("description")),
            accessKeys = api.Strings("accessKeys").Select(ItemLabel).ToArray(),
            config = entry.Config,
            extracts,
            transits,
            spawns,
            bosses = bosses.Select(x => new { x.name, x.id, x.chance, x.locations, x.escorts }).ToList(),
            containers,
            containerTypes,
            loose,
            locks,
            hazards,
            switches,
            weapons,
            btrStops,
            artillery,
            quests,
            items,
            lootCategories,
        };
        return JsonSerializer.Serialize(result, OutputJson);
    }
}
