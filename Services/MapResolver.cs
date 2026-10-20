using System.Collections.Concurrent;

namespace TarkovLiveMap.Services;

public static class MapResolver
{
    static readonly ConcurrentDictionary<string, string> ByNameId = new(StringComparer.OrdinalIgnoreCase)
    {
        ["factory4_day"] = "factory",
        ["factory4_night"] = "night-factory",
        ["bigmap"] = "customs",
        ["Woods"] = "woods",
        ["Lighthouse"] = "lighthouse",
        ["Shoreline"] = "shoreline",
        ["RezervBase"] = "reserve",
        ["Interchange"] = "interchange",
        ["TarkovStreets"] = "streets-of-tarkov",
        ["laboratory"] = "the-lab",
        ["laboratory_dark"] = "the-lab-dark",
        ["Sandbox"] = "ground-zero",
        ["Sandbox_high"] = "ground-zero-21",
        ["Sandbox_start"] = "ground-zero-tutorial",
        ["Terminal"] = "terminal",
        ["Labyrinth"] = "the-labyrinth",
        ["Icebreaker"] = "icebreaker",
    };

    static readonly ConcurrentDictionary<string, string> ByScene = new(StringComparer.OrdinalIgnoreCase)
    {
        ["maps/factory_day_preset.bundle"] = "factory",
        ["maps/factory_night_preset.bundle"] = "night-factory",
        ["maps/customs_preset.bundle"] = "customs",
        ["maps/woods_preset.bundle"] = "woods",
        ["maps/lighthouse_preset.bundle"] = "lighthouse",
        ["maps/shoreline_preset.bundle"] = "shoreline",
        ["maps/rezerv_base_preset.bundle"] = "reserve",
        ["maps/shopping_mall.bundle"] = "interchange",
        ["maps/city_preset.bundle"] = "streets-of-tarkov",
        ["maps/laboratory_preset.bundle"] = "the-lab",
        ["maps/laboratory_dark_preset.bundle"] = "the-lab-dark",
        ["maps/sandbox_preset.bundle"] = "ground-zero",
        ["maps/sandbox_high_preset.bundle"] = "ground-zero-21",
        ["maps/sandbox_start_preset.bundle"] = "ground-zero-tutorial",
        ["maps/terminal_preset.bundle"] = "terminal",
        ["maps/labyrinth_preset.bundle"] = "the-labyrinth",
        ["maps/icebreaker.bundle"] = "icebreaker",
    };

    public static void Register(string? nameId, string? scenePath, string key)
    {
        if (!string.IsNullOrEmpty(nameId)) ByNameId[nameId] = key;
        if (!string.IsNullOrEmpty(scenePath)) ByScene[scenePath] = key;
    }

    public static string? FromNameId(string? nameId) =>
        nameId != null && ByNameId.TryGetValue(nameId.Trim(), out var key) ? key : null;

    public static string? FromScene(string? scenePath) =>
        scenePath != null && ByScene.TryGetValue(scenePath.Trim(), out var key) ? key : null;
}
