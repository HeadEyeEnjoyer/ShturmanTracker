using System.Text.Json;

namespace TarkovLiveMap.Services;

static class ExtraQuests
{
    public sealed record Objective(string Text, int? Count, string? Bring, string Kind);

    public sealed record Quest(string Id, string Name, string? Trader, string[] Maps, Objective[] Objectives);

    static readonly Lazy<Dictionary<string, Quest>> All = new(Load);

    public static IReadOnlyDictionary<string, Quest> Quests => All.Value;

    static Dictionary<string, Quest> Load()
    {
        var result = new Dictionary<string, Quest>();
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "Data", "extra-quests.json");
            if (!File.Exists(path)) return result;
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            foreach (var q in doc.RootElement.Arr("quests"))
            {
                if (q.Str("id") is not { } id || q.Str("name") is not { } name) continue;
                var maps = q.Strings("maps").ToArray();
                if (maps.Length == 0) continue;
                var objectives = q.Arr("objectives").Select(o => o.ValueKind == JsonValueKind.String
                        ? new Objective(o.GetString()!, null, null, "visit")
                        : new Objective(o.Str("text") ?? "", (int?)o.Num("count"), o.Str("bring"), o.Str("kind") ?? "plant"))
                    .Where(o => o.Text.Length > 0).ToArray();
                result[id] = new Quest(id, name, q.Str("trader"), maps, objectives);
            }
        }
        catch (Exception e) when (e is IOException or JsonException)
        {
        }
        return result;
    }
}
