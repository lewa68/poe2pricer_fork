using System.Text.Json.Nodes;

namespace Poe2Pricer.Core.PriceCheck;

// The request document of a search, as the fork's rules make it: JSON for POST
// /api/trade2/search/poe2/{league} (StatRules.Query). OnlyType says the search asks for the
// type or the category alone - no stat of the item went into it.
public sealed record PriceQuery(string Json)
{
    public bool OnlyType { get; init; }
}

// What the window's pickers ask the search for, what the trade site names its options by.
// An empty text: the option is not asked for (any currency, any time, any rarity). The status
// is "securable" (instant buyout) unless the window says otherwise.
public sealed record PriceOptions
{
    public string Status { get; init; } = "securable";

    public string Currency { get; init; } = "";

    public string Listed { get; init; } = "";

    public string Rarity { get; init; } = "";

    // The plate's search: the exact base type is asked for, the name and the category are not.
    // Only where the name line is the base: the second line of a unique's name, the only line
    // of whatever has one. A rare's plate shows the rare's own name, and a magic item's one
    // line carries its affixes' words around the base, so neither is searched by base.
    public bool ByBase { get; init; }

    // The picked unique's name: asked for by name on the checked base, unidentified.
    public string Pick { get; init; } = "";
}

// The building of the document - what Exiled Exchange 2's createTradeRequest does: the status
// the listings are asked in, the type or the category of the item, the stat filters with their
// bounds, the equipment filters for the computed values (Armour, DPS, ...) and the flags
// (not corrupted unless the item is). The cheapest listing comes first.
internal static class PriceQueryBuild
{
    // Where the computed values of the "item.*" pseudo rows go in the document: the computed
    // numbers in the equipment's group, the item level and the quality in the type's, the
    // required level in the requirements'.
    private static readonly Dictionary<string, string> Places = new(StringComparer.Ordinal)
    {
        ["item.armour"] = "equipment_filters.filters.ar",
        ["item.evasion_rating"] = "equipment_filters.filters.ev",
        ["item.energy_shield"] = "equipment_filters.filters.es",
        ["item.block"] = "equipment_filters.filters.block",
        ["item.aps"] = "equipment_filters.filters.aps",
        ["item.crit"] = "equipment_filters.filters.crit",
        ["item.reload_time"] = "equipment_filters.filters.reload_time",
        ["item.total_dps"] = "equipment_filters.filters.dps",
        ["item.elemental_dps"] = "equipment_filters.filters.edps",
        ["item.physical_dps"] = "equipment_filters.filters.pdps",
        ["item.spirit"] = "equipment_filters.filters.spirit",
        ["item.runic_ward"] = "equipment_filters.filters.ward",
        ["item.ilvl"] = "type_filters.filters.ilvl",
        ["item.quality"] = "type_filters.filters.quality",
        ["item.req_level"] = "req_filters.filters.lvl",
        ["item.rune_sockets"] = "equipment_filters.filters.rune_sockets",
        ["item.gem_level"] = "misc_filters.filters.gem_level",
    };

    public static PriceQuery Make(ClipboardItem item, IReadOnlyList<StatRow> rows, PriceOptions? options = null)
    {
        var ask = options ?? new PriceOptions();
        var preset = rows.FirstOrDefault()?.Preset ?? Preset.Pseudo;
        var query = new JsonObject();
        query["status"] = new JsonObject { ["option"] = ask.Status is { Length: > 0 } status ? status : "securable" };

        var filters = new JsonObject();
        // What the window's pickers chose, before the preset speaks (the preset's rarity rule
        // is the more specific one and stands over it).
        if (ask.Rarity is { Length: > 0 } rarity)
            Set(filters, "type_filters.filters.rarity.option", rarity);
        if (ask.Currency is { Length: > 0 } currency)
            Set(filters, "trade_filters.filters.price.option", currency);
        if (ask.Listed is { Length: > 0 } listed)
            Set(filters, "trade_filters.filters.indexed.option", listed);
        var andStats = new JsonArray();
        var stats = new JsonArray(new JsonObject { ["type"] = "and", ["filters"] = andStats });
        var asked = 0;

        var unique = item.Rarity == ItemRarity.Unique;
        var category = StatRules.CategoryOf(item.ItemClass);
        if (ask.Pick is { Length: > 0 } pick)
        {
            // The picked unique: asked for by its name on this base - unidentified, as the
            // checked item is.
            query["name"] = pick;
            query["type"] = item.BaseType;
            if (item.Unidentified)
                Set(filters, "misc_filters.filters.identified.option", "false");
        }
        else if (item.Unidentified && unique)
        {
            // The unidentified unique: every unique on this base is the answer until one is
            // picked from the list.
            query["type"] = item.BaseType;
            Set(filters, "type_filters.filters.rarity.option", "unique");
        }
        else if (ask.ByBase && item.Rarity is not (ItemRarity.Rare or ItemRarity.Magic))
        {
            // The plate's search: the exact base - the second line of the item's name when
            // there are two, the only line when there is one. The name and the category are
            // not asked for. A rare's plate shows its own name and a magic item's one line
            // carries its affixes' words around the base (the site would take the whole line
            // for an unknown type), so neither is asked by base.
            query["type"] = item.BaseType;
        }
        else if (item.Rarity == ItemRarity.Gem)
        {
            // A gem is asked for by its name (the search term) in its category, and by its
            // level (the level row comes selected).
            query["term"] = item.BaseType;
            if (category is { Length: > 0 })
                Set(filters, "type_filters.filters.category.option", category);
        }
        else if (item.Rarity == ItemRarity.Currency)
        {
            // The stackable currency - an omen, a rune, a soul core, an orb: its name line
            // is the exact base type the site knows, and nothing else asks along.
            query["type"] = item.BaseType;
        }
        else if (unique)
        {
            // A unique is asked for by its name and its base type, whatever the preset.
            if (item.Name is { Length: > 0 })
                query["name"] = item.Name;
            query["type"] = item.BaseType;
        }
        else if (preset == Preset.Pseudo && category is { Length: > 0 })
        {
            // The Pseudo preset asks for the item's category: the base type may lie, the totals
            // do not, and a magic item's base type cannot be told from its name line at all.
            Set(filters, "type_filters.filters.category.option", category);
        }
        else if (preset == Preset.BaseItem && item.Rarity == ItemRarity.Magic && category is { Length: > 0 })
        {
            // A magic item's base type cannot be told from its name line: the category stands in.
            Set(filters, "type_filters.filters.category.option", category);
        }
        else
        {
            query["type"] = item.BaseType;
        }

        if (!unique && preset == Preset.BaseItem)
        {
            // The Base item preset tells the rarity apart: a magic base without the uniques, a
            // normal base without what chance orbs cannot make of it.
            if (item.Rarity == ItemRarity.Magic)
                Set(filters, "type_filters.filters.rarity.option", "nonunique");
            else if (item.Rarity == ItemRarity.Normal)
                Set(filters, "type_filters.filters.rarity.option", "normal");
        }

        // A buyer does not want a corrupted item unless the one in hand is.
        if (!item.Corrupted)
            Set(filters, "misc_filters.filters.corrupted.option", "false");

        // The exact base preset of a plain item asks for no fractured base: the donor's
        // create-item-filters sets filters.fractured = false for what is not fractured.
        if (!item.IsFractured && preset == Preset.BaseItem)
            Set(filters, "misc_filters.filters.fractured_item.option", "false");

        foreach (var row in rows)
        {
            if (!row.Selected || row.Ids.Count == 0)
                continue;
            if (row.Ids[0].StartsWith("item.", StringComparison.Ordinal))
            {
                if (Places.TryGetValue(row.Ids[0], out var place))
                {
                    // With neither bound set the filter is left out: it would ask the site
                    // for nothing.
                    if (double.IsNaN(row.Min) && double.IsNaN(row.Max))
                        continue;
                    if (!double.IsNaN(row.Min))
                        Set(filters, $"{place}.min", Round(row.Min));
                    if (!double.IsNaN(row.Max))
                        Set(filters, $"{place}.max", Round(row.Max));
                    asked++;
                }
                continue;
            }
            if (row.Ids.Count == 1)
            {
                andStats.Add(StatFilter(row.Ids[0], row));
                asked++;
            }
            else
            {
                // The text meets more than one stat: one of them is enough.
                var group = new JsonArray();
                foreach (var id in row.Ids)
                    group.Add(StatFilter(id, row));
                stats.Add(new JsonObject
                {
                    ["type"] = "count",
                    ["value"] = new JsonObject { ["min"] = 1 },
                    ["filters"] = group,
                });
                asked++;
            }
        }

        if (filters.Count > 0)
            query["filters"] = filters;
        query["stats"] = stats;

        var body = new JsonObject
        {
            ["query"] = query,
            ["sort"] = new JsonObject { ["price"] = "asc" },
        };
        return new PriceQuery(body.ToJsonString()) { OnlyType = asked == 0 };
    }

    // One stat filter: the id and, when the row bounds them, the value's min and max. Without
    // the bounds the site takes any item having the stat.
    private static JsonNode StatFilter(string id, StatRow row)
    {
        var filter = new JsonObject { ["id"] = id };
        if (!double.IsNaN(row.Min) || !double.IsNaN(row.Max))
        {
            var value = new JsonObject();
            if (!double.IsNaN(row.Min))
                value["min"] = Round(row.Min);
            if (!double.IsNaN(row.Max))
                value["max"] = Round(row.Max);
            filter["value"] = value;
        }
        return filter;
    }

    private static double Round(double value) => StatRules.Round(value);

    private static void Set(JsonObject root, string path, JsonNode value)
    {
        var parts = path.Split('.');
        var current = root;
        for (var i = 0; i < parts.Length - 1; i++)
        {
            if (current[parts[i]] is not JsonObject nested)
            {
                nested = new JsonObject();
                current[parts[i]] = nested;
            }
            current = nested;
        }
        current[parts[^1]] = value;
    }
}
