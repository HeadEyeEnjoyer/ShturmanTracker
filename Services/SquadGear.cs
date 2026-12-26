using System.Text.Json;

namespace TarkovLiveMap.Services;

public sealed record GearItem(string Id, string Tpl, string? Parent, string? Slot, bool InGrid, int Count);

public sealed record Gear(DateTimeOffset Time, string Root, GearItem[] Items);

public static class SquadGear
{
    const int MaxItems = 2000, MaxDepth = 6, FewRounds = 30, FewShells = 15;
    static readonly string[] Weapons = { "FirstPrimaryWeapon", "SecondPrimaryWeapon", "Holster", "Scabbard" };
    static readonly string[] Worn = { "Headwear", "Earpiece", "FaceCover", "Eyewear", "ArmorVest", "TacticalVest", "Backpack", "ArmBand" };
    static readonly string[] Bags = { "TacticalVest", "Pockets", "Backpack", "SecuredContainer" };
    static readonly HashSet<string> NotLost = new() { "SecuredContainer", "Scabbard", "ArmBand" };
    static readonly HashSet<string> ShellCalibers = new() { "Caliber12g", "Caliber20g", "Caliber23x75", "Caliber40x46", "Caliber40mmRU" };

    public static Gear? Read(JsonElement profile, DateTimeOffset time)
    {
        if (profile.Prop("PlayerVisualRepresentation")?.Prop("Equipment") is not { } equipment) return null;
        if (equipment.Str("Id") is not { } root) return null;
        var items = new List<GearItem>();
        foreach (var i in equipment.Arr("Items").Take(MaxItems))
        {
            if (i.Str("_id") is not { } id || i.Str("_tpl") is not { } tpl || id == root) continue;
            var count = (int)Math.Clamp(i.Prop("upd")?.Num("StackObjectsCount") ?? 1, 1, 100_000_000);
            items.Add(new GearItem(id, tpl, i.Str("parentId"), i.Str("slotId"),
                i.Prop("location") is { ValueKind: JsonValueKind.Object }, count));
        }
        return items.Count > 0 ? new Gear(time, root, items.ToArray()) : null;
    }

    public static object View(Gear gear, TarkovData data, string? lang)
    {
        var children = gear.Items.ToLookup(i => i.Parent);
        var slots = new Dictionary<string, GearItem>();
        foreach (var i in children[gear.Root])
        {
            if (i.Slot != null) slots.TryAdd(i.Slot, i);
        }

        IEnumerable<GearItem> Tree(GearItem item, int depth = 0) => depth > MaxDepth * 2
            ? new[] { item }
            : children[item.Id].SelectMany(c => Tree(c, depth + 1)).Prepend(item);

        GearItem? LoadedAmmo(GearItem item) => children[item.Id].FirstOrDefault(c => c.Slot == "cartridges");

        object[] Contents(GearItem bag, Func<GearItem, bool> include, int depth = 0) => children[bag.Id].Where(include)
            .GroupBy(i =>
            {
                var nested = children[i.Id].Any(c => c.InGrid);
                return nested ? i.Id : $"{i.Tpl}|{LoadedAmmo(i)?.Tpl}";
            })
            .Select(g =>
            {
                var first = g.First();
                var ammo = LoadedAmmo(first);
                var nested = depth < MaxDepth ? Contents(first, c => c.InGrid, depth + 1) : Array.Empty<object>();
                return new
                {
                    Value = g.Sum(i => Tree(i).Sum(x => data.ItemValue(x.Tpl) * x.Count)),
                    Item = (object)new
                    {
                        name = data.ItemName(first.Tpl, lang),
                        shortName = data.ItemShortName(first.Tpl, lang),
                        icon = data.ItemDetails(first.Tpl) is { Caliber: not null, Penetration: null, Image: { } weapon } ? weapon : data.ItemIcon(first.Tpl),
                        count = g.Sum(i => (long)i.Count),
                        ammo = ammo != null ? data.ItemShortName(ammo.Tpl, lang) : null,
                        rounds = ammo != null ? children[first.Id].Where(c => c.Slot == "cartridges").Sum(c => c.Count) : (int?)null,
                        items = nested.Length > 0 ? nested : null,
                    },
                };
            })
            .OrderByDescending(x => x.Value).Select(x => x.Item).ToArray();

        object? Slot(string slot)
        {
            if (!slots.TryGetValue(slot, out var item)) return null;
            var plate = children[item.Id].Where(c => c.Slot is "Front_plate").Select(c => data.ItemDetails(c.Tpl)?.ArmorClass).FirstOrDefault(c => c > 0);
            return new
            {
                slot,
                name = data.ItemName(item.Tpl, lang),
                shortName = data.ItemShortName(item.Tpl, lang),
                icon = data.ItemIcon(item.Tpl),
                image = data.ItemDetails(item.Tpl)?.Image,
                armorClass = slot == "Headwear" ? data.ItemDetails(item.Tpl)?.ArmorClass : plate,
            };
        }

        var weapon = Weapons.Take(3).Select(s => slots.GetValueOrDefault(s)).FirstOrDefault(i => i != null);
        var caliber = weapon != null ? data.ItemDetails(weapon.Tpl)?.Caliber : null;
        var ammunition = gear.Items.Where(i => data.ItemDetails(i.Tpl)?.Penetration > 0)
            .GroupBy(i => i.Tpl)
            .Select(g => new { Tpl = g.Key, Details = data.ItemDetails(g.Key)!, Count = g.Sum(i => i.Count) })
            .OrderByDescending(a => a.Details.Caliber == caliber).ThenByDescending(a => a.Count).ToList();
        var rounds = caliber != null ? ammunition.Where(a => a.Details.Caliber == caliber).Sum(a => a.Count) : (int?)null;

        var supply = Weapons.Take(3).Select(s => slots.GetValueOrDefault(s))
            .Select(i => i != null ? data.ItemDetails(i.Tpl)?.Caliber : null).OfType<string>()
            .Select(c => (Rounds: ammunition.Where(a => a.Details.Caliber == c).Sum(a => a.Count), Few: ShellCalibers.Contains(c) ? FewShells : FewRounds))
            .ToArray();

        var armored = slots.TryGetValue("ArmorVest", out _)
            || slots.TryGetValue("TacticalVest", out var rig)
            && children[rig.Id].Any(c => c.Slot != null && (c.Slot.EndsWith("_plate", StringComparison.OrdinalIgnoreCase)
                || c.Slot.StartsWith("soft_armor", StringComparison.OrdinalIgnoreCase)));
        var helmet = slots.TryGetValue("Headwear", out var head) && data.ItemDetails(head.Tpl)?.ArmorClass > 0;
        var warnings = new List<string>();
        if (data.ItemsLoaded)
        {
            if (weapon == null) warnings.Add("weapon");
            else if (supply.Length > 0 && supply.All(s => s.Rounds == 0)) warnings.Add("noAmmo");
            else if (supply.Length > 0 && supply.All(s => s.Rounds < s.Few)) warnings.Add("fewAmmo");
            if (!armored) warnings.Add("armor");
            if (!helmet) warnings.Add("helmet");
            if (!slots.ContainsKey("Backpack")) warnings.Add("backpack");
        }

        var bags = new List<object>();
        foreach (var name in Bags)
        {
            if (!slots.TryGetValue(name, out var bag)) continue;
            bags.Add(new { slot = name, name = data.ItemName(bag.Tpl, lang), icon = data.ItemIcon(bag.Tpl), items = Contents(bag, c => c.InGrid) });
            if (name != "Pockets") continue;
            var special = Contents(bag, c => c.Slot?.StartsWith("SpecialSlot", StringComparison.Ordinal) == true);
            if (special.Length > 0) bags.Add(new { slot = "Special", items = special });
        }

        return new
        {
            time = gear.Time,
            value = slots.Where(s => !NotLost.Contains(s.Key))
                .Sum(s => Tree(s.Value).Where(i => i.Slot?.StartsWith("SpecialSlot", StringComparison.Ordinal) != true && (s.Key != "Pockets" || i != s.Value))
                    .Sum(i => data.ItemValue(i.Tpl) * i.Count)),
            rounds,
            ammo = ammunition.Take(6).Select(a => new
            {
                name = data.ItemName(a.Tpl, lang), shortName = data.ItemShortName(a.Tpl, lang), icon = data.ItemIcon(a.Tpl),
                count = a.Count, penetration = a.Details.Penetration,
            }),
            warnings,
            weapons = Weapons.Select(Slot).Where(s => s != null),
            worn = Worn.Select(Slot).Where(s => s != null),
            bags,
        };
    }
}
