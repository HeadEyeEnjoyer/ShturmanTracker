using System.Text.Json;

namespace TarkovLiveMap.Services;

public sealed class KeyPlan
{
    const int MaxStops = 100;
    const int MaxLength = 64;

    readonly string _path;
    readonly object _gate = new();
    readonly Dictionary<string, string[]> _maps;

    public KeyPlan(AppOptions opts)
    {
        _path = Path.Combine(opts.DataFolder, "keys.json");
        _maps = Load();
    }

    public Dictionary<string, string[]> All()
    {
        lock (_gate) return new Dictionary<string, string[]>(_maps);
    }

    public bool Set(string layout, string[] stops)
    {
        if (layout.Length > MaxLength || stops.Length > MaxStops || stops.Any(s => string.IsNullOrEmpty(s) || s.Length > MaxLength))
            return false;
        lock (_gate)
        {
            if (stops.Length == 0) _maps.Remove(layout);
            else if (_maps.ContainsKey(layout) || _maps.Count < MaxStops) _maps[layout] = stops.Distinct().ToArray();
            else return false;
            Save();
        }
        return true;
    }

    Dictionary<string, string[]> Load()
    {
        try
        {
            return File.Exists(_path) ? JsonSerializer.Deserialize<Dictionary<string, string[]>>(File.ReadAllText(_path)) ?? new() : new();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return new();
        }
    }

    void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            var tmp = _path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(_maps));
            File.Move(tmp, _path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
