using System.Globalization;
using System.Text.RegularExpressions;

namespace Poe2Pricer.Core.PriceCheck;

public enum Preset
{
    // The "Pseudo" preset of the price check window (as Exiled Exchange 2): the trade site is
    // asked for the item's category with the pseudo totals of its mods.
    Pseudo,

    // The "Base item" preset: the item's base type with its exact mods.
    BaseItem,
}

// One line of the item's stats in the price check window: the trade ids the line goes into the
// search by (empty: the site does not know the text, the line cannot be searched), the group of
// the stat, the text as the window shows it, the value it holds, where the line comes from,
// whether the search takes it (Selected), whether the window hides it (Hidden, and why), and
// the bounds the search takes for it - Min below the value, Max above it; Max is NaN when the
// bound is unset, so listings with better rolls are not cut off.
public sealed record StatRow(
    IReadOnlyList<string> Ids,
    string Type,
    string Text,
    double Value,
    string Source,
    bool Selected,
    bool Hidden,
    string? HiddenWhy,
    double Min,
    double Max,
    Preset? Preset = null,
    // The label the window shows left of the line: "P1"/"S7" for a prefix/suffix with its
    // tier, "I"/"E"/"R" for an implicit, an enchant and a rune; empty for the pseudo rows.
    string TierLabel = "",
    // The tier's own roll fork ("48–55"), as the game showed it on the line; empty when the
    // game did not.
    string RollRange = "");

// Which of an item's lines go into a search, with which bounds - the port of Exiled Exchange
// 2's stat rules (filters/create-stat-filters.ts, filters/pseudo/*) to PoE2, cut to what the
// fork's price check needs. The item's category decides the pseudo rows of the computed values
// (Armour, DPS, ...); the pseudo rules of the trade site's own pseudo stats total Life,
// Resistances and Attributes from the mods and take those mods' own lines away; what is left
// shows as the item's lines, a line pre-selected when its mod is of the top two tiers.
public static class StatRules
{
    // The texts of the rules - the trade site's own PoE2 texts. PoE2 has no paired
    // resistances and no paired attributes, so the rules are single and the all-one of each.
    private const string FireRes = "#% to Fire Resistance";
    private const string ColdRes = "#% to Cold Resistance";
    private const string LightningRes = "#% to Lightning Resistance";
    private const string AllEleRes = "#% to all Elemental Resistances";
    private const string ChaosRes = "#% to Chaos Resistance";
    private const string Strength = "# to Strength";
    private const string Dexterity = "# to Dexterity";
    private const string Intelligence = "# to Intelligence";
    private const string AllAttributes = "# to all Attributes";
    private const string Life = "# to maximum Life";
    private const string Mana = "# to maximum Mana";
    private const string EnergyShieldFlat = "# to maximum Energy Shield";
    private const string EnergyShieldIncr = "#% increased maximum Energy Shield";
    private const string MoveSpeed = "#% increased Movement Speed";

    // What the window is told about a hidden line, in the donor's words.
    private const string HideAllRes = "hide_total_all_res";
    private const string HideChaosFromRunes = "hide_crafted_chaos";
    private const string HideEleRes = "hide_ele_res";
    private const string HideAttrSame = "hide_attr_same_2nd_n_3rd";
    private const string HideAttrSmallest = "hide_attr_smallest_total";
    private const string HideEleDps = "hide_ele_dps";
    private const string HidePhysDps = "hide_phys_dps";

    // The item's class as the trade site's category ("Rings" → "accessory.ring"); null: the
    // fork does not know the class.
    internal static readonly Dictionary<string, string> Categories = new(StringComparer.Ordinal)
    {
        ["Body Armours"] = "armour.chest",
        ["Boots"] = "armour.boots",
        ["Gloves"] = "armour.gloves",
        ["Helmets"] = "armour.helmet",
        ["Shields"] = "armour.shield",
        ["Foci"] = "armour.focus",
        ["Quivers"] = "armour.quiver",
        ["Rings"] = "accessory.ring",
        ["Amulets"] = "accessory.amulet",
        ["Belts"] = "accessory.belt",
        ["Jewels"] = "jewel",
        ["Talismans"] = "weapon.talisman",
        ["Bows"] = "weapon.bow",
        ["Crossbows"] = "weapon.crossbow",
        ["Quarterstaves"] = "weapon.staff",
        ["Staves"] = "weapon.staff",
        ["Wands"] = "weapon.wand",
        ["Sceptres"] = "weapon.sceptre",
        ["Flails"] = "weapon.flail",
        ["Spears"] = "weapon.spear",
        ["Traps"] = "weapon.trap",
        ["One Hand Maces"] = "weapon.onemace",
        ["Two Hand Maces"] = "weapon.twomace",
        ["One Hand Swords"] = "weapon.onesword",
        ["Two Hand Swords"] = "weapon.twosword",
        ["One Hand Axes"] = "weapon.oneaxe",
        ["Two Hand Axes"] = "weapon.twoaxe",
        ["Daggers"] = "weapon.dagger",
        ["Rune Daggers"] = "weapon.runedagger",
        ["Fishing Rods"] = "weapon.rod",
        ["Flasks"] = "flask",
        ["Charms"] = "flask.charm",
        ["Waystones"] = "map.waystone",
        ["Skill Gems"] = "gem.activegem",
        ["Support Gems"] = "gem.supportgem",
        ["Tablets"] = "map.tablet",
        ["Tablet"] = "map.tablet",
    };

    private static readonly HashSet<string> WeaponCategories =
    [
        "weapon.bow", "weapon.crossbow", "weapon.staff", "weapon.wand", "weapon.sceptre",
        "weapon.flail", "weapon.spear", "weapon.trap", "weapon.onemace", "weapon.twomace",
        "weapon.onesword", "weapon.twosword", "weapon.oneaxe", "weapon.twoaxe",
        "weapon.dagger", "weapon.runedagger", "weapon.rod",
    ];

    private static readonly HashSet<string> ArmourCategories =
        ["armour.chest", "armour.boots", "armour.gloves", "armour.helmet", "armour.shield", "armour.focus", "armour.quiver"];

    // The weapons whose physical damage is what is paid for.
    private static readonly HashSet<string> PhysicalDamageWeapons =
    [
        "weapon.bow", "weapon.crossbow", "weapon.staff", "weapon.spear", "weapon.flail",
        "weapon.trap", "weapon.onemace", "weapon.twomace", "weapon.onesword",
        "weapon.twosword", "weapon.oneaxe", "weapon.twoaxe",
    ];

    // The computed values of the properties stand for these mods no more: the lines stay in
    // the list next to the DPS row - the buyer ticks what he wants (FORK.md).
    private static readonly string[] WeaponStats =
    [
        "Adds # to # Physical Damage",
        "#% increased Physical Damage",
        "#% increased Attack Speed",
        "#% to Critical Hit Chance",
        "Adds # to # Fire Damage",
        "Adds # to # Cold Damage",
        "Adds # to # Lightning Damage",
    ];

    private static readonly string[] ArmourStats =
    [
        "#% increased Armour",
        "#% increased Evasion Rating",
        "#% increased Energy Shield",
        "# to maximum Energy Shield",
        "#% increased Block chance",
        "#% increased Armour and Evasion",
        "#% increased Armour and Energy Shield",
        "#% increased Evasion and Energy Shield",
        "#% increased Armour, Evasion and Energy Shield",
    ];

    // The groups the trade ids of a line are taken by: the group of the mod first, then the
    // groups a mod of another kind may fall back to.
    private static readonly IReadOnlyList<string> ImplicitTypes = ["implicit"];
    private static readonly IReadOnlyList<string> ExplicitTypes = ["explicit", "crafted", "desecrated"];
    private static readonly IReadOnlyList<string> FracturedTypes = ["fractured", "explicit"];
    private static readonly IReadOnlyList<string> DesecratedTypes = ["desecrated", "explicit"];
    private static readonly IReadOnlyList<string> CraftedTypes = ["crafted", "explicit"];
    private static readonly IReadOnlyList<string> EnchantTypes = ["enchant"];
    private static readonly IReadOnlyList<string> RuneTypes = ["rune", "explicit"];

    public static IReadOnlyList<StatRow> Rows(ClipboardItem item, TradeStats stats, int searchRange) =>
        Build(item, stats, searchRange, Preset.Pseudo);

    public static IReadOnlyList<StatRow> WithPreset(ClipboardItem item, TradeStats stats, int searchRange, Preset preset) =>
        Build(item, stats, searchRange, preset);

    // The bounds of every line taken anew: the tolerance changed, the values stay.
    public static IReadOnlyList<StatRow> WithRange(IReadOnlyList<StatRow> rows, int searchRange) =>
        rows.Select(row => row with { Min = Lower(row.Value, searchRange), Max = double.NaN }).ToArray();

    // The request document of a search: the rows taken (the selected ones) become its filters,
    // the options the window's pickers chose stand in the document's head.
    public static PriceQuery Query(ClipboardItem item, IReadOnlyList<StatRow> rows, PriceOptions? options = null) =>
        PriceQueryBuild.Make(item, rows, options);

    internal static string? CategoryOf(string itemClass) =>
        Categories.TryGetValue(itemClass, out var category) ? category : null;

    private static IReadOnlyList<StatRow> Build(ClipboardItem item, TradeStats stats, int range, Preset preset)
    {
        var rows = new List<StatRow>();
        var consumed = new HashSet<string>(StringComparer.Ordinal);
        if (preset == Preset.Pseudo)
        {
            rows.AddRange(Properties(item, range));
            // A unique is not asked for by its totals: its own lines are what it is paid for,
            // and every one of them stays in the list.
            if (item.Rarity != ItemRarity.Unique)
                rows.AddRange(PseudoRules(item, stats, range, consumed));
        }
        rows.AddRange(Mods(item, stats, range, preset, consumed));
        if (item.Rarity == ItemRarity.Unique)
        {
            // The unique's own lines go into the search by themselves (the head's numbers do
            // not: nobody filters a unique by its item level).
            rows = rows.Select(row => row.Type is "explicit" or "fractured" or "desecrated" or "crafted"
                ? row with { Selected = true }
                : row).ToList();
        }
        return rows;
    }

    // The computed values of the item: the Armour and the block of a shield, the DPS of a
    // weapon - pseudo rows of the trade site's "item.*" filters, not of its stat list.
    // The socket count a base normally has: two-handers and chest armour take two runes,
    // everything else takes one. A socket above the norm is the base's worth.
    private static readonly HashSet<string> TwoSocketCategories =
    [
        "weapon.bow", "weapon.crossbow", "weapon.twomace", "weapon.twosword", "weapon.twoaxe",
        "weapon.staff", "armour.chest",
    ];

    private static IEnumerable<StatRow> Properties(ClipboardItem item, int range)
    {
        // The head's own numbers are filter rows too: the item level, the required level, the
        // quality and the rune sockets (a socket above the base's norm comes taken by
        // itself).
        if (item.GemLevel > 0)
            yield return Property("item.gem_level", "Gem Level", item.GemLevel, selected: true, range);
        if (item.ItemLevel > 0)
            yield return Property("item.ilvl", "Item Level", item.ItemLevel, selected: false, range);
        if (item.RequiredLevel is { } req)
            yield return Property("item.req_level", "Req Level", req, selected: false, range);
        if (item.Quality > 0)
            yield return Property("item.quality", "Quality", item.Quality, selected: false, range);
        if (item.Sockets > 0)
        {
            var socketCategory = CategoryOf(item.ItemClass);
            var norm = socketCategory is not null && TwoSocketCategories.Contains(socketCategory) ? 2 : 1;
            yield return Property("item.rune_sockets", "Sockets", item.Sockets, selected: item.Sockets > norm, range);
        }
        var category = CategoryOf(item.ItemClass);
        // A unique's base defences and damage are what its name says they are: they ask in no
        // search and take no row.
        var computed = item.Rarity != ItemRarity.Unique;
        if (computed && category is not null && ArmourCategories.Contains(category))
        {
            if (item.Armour is { } armour)
                yield return Property("item.armour", "Armour", armour, selected: true, range);
            if (item.Evasion is { } evasion)
                yield return Property("item.evasion_rating", "Evasion Rating", evasion, selected: true, range);
            if (item.EnergyShield is { } shield)
                yield return Property("item.energy_shield", "Energy Shield", shield, selected: true, range);
            if (item.Ward is { } ward)
                yield return Property("item.runic_ward", "Runic Ward", ward, selected: true, range);
            if (item.BlockChance is { } block)
                yield return Property("item.block", "Block", block, selected: false, range);
        }
        if (!computed || category is null || !WeaponCategories.Contains(category))
            yield break;

        var physical = item.Damage.Where(damage => damage.Kind == "physical").ToArray();
        var elemental = item.Damage.Where(damage => damage.Kind is "fire" or "cold" or "lightning").ToArray();
        if (item.AttacksPerSecond is { } perSecond)
            yield return Property("item.aps", "Attacks per Second", perSecond, selected: false, range);
        if (item.CriticalHitChance is { } crit)
            yield return Property("item.crit", "Critical Hit Chance", crit, selected: false, range);
        if (physical.Length + elemental.Length == 0 || item.AttacksPerSecond is not { } speed)
            yield break;

        double Per(ItemDamage[] kinds) => kinds.Average(damage => (damage.Min + damage.Max) / 2) * speed;
        var physicalDps = physical.Length > 0 ? Per(physical) : 0;
        var elementalDps = elemental.Length > 0 ? Per(elemental) : 0;
        var total = physicalDps + elementalDps;
        if (elemental.Length > 0 && total > 0)
        {
            // The total and the elemental DPS stand together, as the donor puts them: a weapon
            // without elemental damage shows only its physical DPS.
            yield return Property("item.total_dps", "Total DPS", total, selected: true, range);
            var share = elementalDps / total;
            yield return Property("item.elemental_dps", "Elemental DPS", elementalDps, share >= 0.15, range,
                hidden: share < 0.15, why: HideEleDps);
        }
        if (physical.Length > 0 && total > 0)
        {
            var share = physicalDps / total;
            var wanted = category is not null && PhysicalDamageWeapons.Contains(category);
            yield return Property("item.physical_dps", "Physical DPS", physicalDps, wanted && share >= 0.67, range,
                hidden: share < 0.67, why: HidePhysDps);
        }
    }

    // The pseudo totals of the trade site's own pseudo stats: the rules say which mods each
    // total is made of; a rule takes the mods it counts away from the window's own lines
    // (consumed), fired or not, as the donor does.
    private static IEnumerable<StatRow> PseudoRules(ClipboardItem item, TradeStats stats, int range, HashSet<string> consumed)
    {
        var feeding = ModsOf(item).ToList();
        var byKey = feeding
            .GroupBy(source => StatMatcher.Key(source.Mod.Text), StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);

        double Sum(string text)
        {
            consumed.Add(StatMatcher.Key(text));
            return byKey.TryGetValue(StatMatcher.Key(text), out var found) ? found.Sum(source => source.Value) : 0;
        }

        bool Any(string text)
        {
            consumed.Add(StatMatcher.Key(text));
            return byKey.ContainsKey(StatMatcher.Key(text));
        }

        IReadOnlyList<(ItemMod Mod, string From)> Sources(string text) =>
            byKey.TryGetValue(StatMatcher.Key(text), out var found)
                ? found.Select(source => (source.Mod, source.From)).ToList()
                : [];

        var fire = Sum(FireRes);
        var cold = Sum(ColdRes);
        var lightning = Sum(LightningRes);
        var allEle = Sum(AllEleRes);
        var chaos = Sum(ChaosRes);
        var strength = Sum(Strength);
        var dexterity = Sum(Dexterity);
        var intelligence = Sum(Intelligence);
        var allAttrs = Sum(AllAttributes);
        var life = Sum(Life);
        var mana = Sum(Mana);
        var esFlat = Sum(EnergyShieldFlat);
        var esIncr = Sum(EnergyShieldIncr);
        var moveSpeed = Sum(MoveSpeed);

        var rows = new List<StatRow>();

        // "#% total to all Elemental Resistances": what a +x% to all three would give at least -
        // hidden, the totals say it better.
        var allRes = allEle + Math.Min(Math.Min(fire, cold), lightning);
        if (allRes != 0)
            rows.Add(Pseudo("pseudo.pseudo_total_all_elemental_resistances", "+#% total to all Elemental Resistances", allRes, selected: false, range, hidden: true, why: HideAllRes));

        // "#% total Elemental Resistance": every point of Fire, Cold and Lightning together,
        // an "all Elemental" counting thrice. Pre-selected: what a buyer looks at first.
        if (fire + cold + lightning + allEle != 0)
            rows.Add(Pseudo("pseudo.pseudo_total_elemental_resistance", "+#% total Elemental Resistance", fire + cold + lightning + 3 * allEle, selected: true, range));

        // "#% total to X Resistance": hidden unless it is the largest of the three, which is
        // the only one kept - the largest carries the whole story of the item's resistances.
        var elements = new List<(string Id, string Text, double Value)>
        {
            ("pseudo.pseudo_total_fire_resistance", "+#% total to Fire Resistance", fire + allEle),
            ("pseudo.pseudo_total_cold_resistance", "+#% total to Cold Resistance", cold + allEle),
            ("pseudo.pseudo_total_lightning_resistance", "+#% total to Lightning Resistance", lightning + allEle),
        };
        var kept = elements.OrderByDescending(element => element.Value).ToList();
        (string Id, string Text, double Value)? largest = null;
        if (kept.Count > 0 && !(kept.Count > 1 && kept[0].Value == kept[1].Value))
            largest = kept[0];
        foreach (var element in elements.Where(element => element.Value != 0 && largest is { } top && element.Id == top.Id && element.Text == top.Text && element.Value == top.Value))
            rows.Add(Pseudo(element.Id, element.Text, element.Value, selected: false, range, hidden: true, why: HideEleRes));

        // "#% total to Chaos Resistance": from runes alone it is the runecraft's doing, not the
        // item's - hidden; else pre-selected.
        if (chaos != 0)
        {
            var runesOnly = Sources(ChaosRes).All(source => source.From == "Rune") && Sources(ChaosRes).Count > 0;
            rows.Add(Pseudo("pseudo.pseudo_total_chaos_resistance", "+#% total to Chaos Resistance", chaos,
                selected: !runesOnly, range, hidden: runesOnly, why: runesOnly ? HideChaosFromRunes : null));
        }

        // "+# total to all Attributes" and the three of one attribute each: all three equal and
        // the total stands for them; else the total goes away, and the smallest of the three is
        // hidden - with the middle one too when it is as small.
        var allAttrsRow = allAttrs != 0
            ? Pseudo("pseudo.pseudo_total_all_attributes", "+# total to all Attributes", allAttrs, selected: false, range)
            : null;
        var attributes = new List<StatRow>();
        if (strength != 0)
            attributes.Add(Pseudo("pseudo.pseudo_total_strength", "+# total to Strength", strength + allAttrs, selected: false, range));
        if (dexterity != 0)
            attributes.Add(Pseudo("pseudo.pseudo_total_dexterity", "+# total to Dexterity", dexterity + allAttrs, selected: false, range));
        if (intelligence != 0)
            attributes.Add(Pseudo("pseudo.pseudo_total_intelligence", "+# total to Intelligence", intelligence + allAttrs, selected: false, range));
        if (attributes.Count == 3)
        {
            var ordered = attributes.OrderByDescending(attribute => attribute.Value).ToList();
            if (ordered[0].Value == ordered[1].Value && ordered[1].Value == ordered[2].Value && allAttrsRow is not null)
                rows.Add(allAttrsRow);
            else
            {
                if (ordered[2].Value / ordered[0].Value < 0.3)
                {
                    var smallest = attributes.First(attribute => attribute.Value == ordered[2].Value);
                    var middle = attributes.First(attribute => attribute.Value == ordered[1].Value);
                    var same = ordered[1].Value == ordered[2].Value;
                    foreach (var attribute in attributes)
                    {
                        var hide = attribute == smallest || (same && attribute == middle);
                        rows.Add(attribute with
                        {
                            Hidden = hide,
                            HiddenWhy = hide ? (same ? HideAttrSame : HideAttrSmallest) : null,
                        });
                    }
                }
                else
                    rows.AddRange(attributes);
            }
        }
        else
        {
            if (allAttrsRow is not null)
                rows.Add(allAttrsRow);
            rows.AddRange(attributes);
        }

        // "+# total maximum Life": the life mods and twice the Strength of the item, the donor's
        // way of counting what Strength gives. Pre-selected.
        if (Any(Life))
            rows.Add(Pseudo("pseudo.pseudo_total_life", "+# total maximum Life", life + 2 * (strength + allAttrs), selected: true, range));

        // "+# total maximum Mana": the same, by Intelligence.
        if (Any(Mana))
            rows.Add(Pseudo("pseudo.pseudo_total_mana", "+# total maximum Mana", mana + 2 * (intelligence + allAttrs), selected: false, range));

        // The Energy Shield of the item, flat and increased - not pre-selected.
        if (esFlat != 0)
            rows.Add(Pseudo("pseudo.pseudo_total_energy_shield", "+# total maximum Energy Shield", esFlat, selected: false, range));
        if (esIncr != 0)
            rows.Add(Pseudo("pseudo.pseudo_increased_energy_shield", "#% total increased maximum Energy Shield", esIncr, selected: false, range));

        // "#% increased Movement Speed": of the boots; pre-selected unless it is the boots'
        // own implicit, which every pair of that base has.
        if (moveSpeed != 0)
        {
            var sources = Sources(MoveSpeed);
            var ownImplicit = sources.Count == 1 && sources[0].From == "Implicit";
            rows.Add(Pseudo("pseudo.pseudo_increased_movement_speed", "#% increased Movement Speed", moveSpeed, selected: !ownImplicit, range));
        }

        // The computed values of the properties take the mods they stand for away, as the
        // donor's filterItemProp does.
        var category = CategoryOf(item.ItemClass);

        return rows;
    }

    // The item's own lines: the implicit, the explicits, the enchants, the runes - a line
    // pre-selected when its mod is of the top two tiers, and taken away when a rule or a
    // property totals it. The Base item preset shows the raw lines instead: the implicits, the
    // enchants and the runes on, the explicits only of a magic item, a jewel or a rare with
    // fewer than five mods - the donor's exact preset. Fractured, desecrated and crafted mods
    // keep their own rules (Exiled Exchange 2's create-stat-filters.ts).
    private static IEnumerable<StatRow> Mods(ClipboardItem item, TradeStats stats, int range, Preset preset, HashSet<string> consumed)
    {
        bool Show() =>
            preset != Preset.BaseItem
            || item.Rarity == ItemRarity.Magic
            || item.Rarity == ItemRarity.Unique
            || item.Rarity == ItemRarity.Normal
            || CategoryOf(item.ItemClass) == "jewel"
            || Affixes(item.Explicits) < 5;

        // The item flagged fractured with no mod marked fractured (the game's FracturedItemNoModMarked):
        // the exact preset turns its explicits into fractured lines, as missing-fractured-rules does.
        var missingFractured = preset == Preset.BaseItem
            && item.IsFractured
            && !item.Explicits.Any(mod => mod.Kind == "fractured");
        var show = Show();

        // The donor drops the implicit of a fractured item from the exact preset: its worth is
        // the fractured base, not the implicit every such base has.
        if (!(preset == Preset.BaseItem && item.IsFractured))
            foreach (var row in Rows(item.Implicits.Select(mod => (mod, "implicit", false)).ToArray(),
                stats, preset, range, consumed, item.IsFractured))
                yield return row;
        // The explicits as they are asked for: a flagged item's plain lines ask as fractured,
        // a Base preset that shows none asks none.
        var asked = new List<(ItemMod Mod, string Kind, bool Converted)>();
        foreach (var mod in item.Explicits)
        {
            if (mod.Kind == "explicit" && missingFractured)
                asked.Add((mod, "fractured", true));
            else if (mod.Kind == "explicit" && preset == Preset.BaseItem && !show)
                continue;
            else
                asked.Add((mod, mod.Kind, false));
        }
        foreach (var row in Rows(asked, stats, preset, range, consumed, item.IsFractured))
            yield return row;
        foreach (var row in Rows(item.Enchants.Select(mod => (mod, "enchant", false)).ToArray(),
            stats, preset, range, consumed, item.IsFractured))
            yield return row;
        foreach (var row in Rows(item.Runes.Select(mod => (mod, "rune", false)).ToArray(),
            stats, preset, range, consumed, item.IsFractured))
            yield return row;
    }

    // The rows of the item's lines. A row whose lines the site does not know may be the two
    // halves of a long mod the game wrapped over two lines (the parser keeps them as they
    // came, for some mods stand on two lines of their own right): joined back the two match
    // one stat of the site, and one row goes out for them - the next line stands down for it.
    private static IEnumerable<StatRow> Rows(IReadOnlyList<(ItemMod Mod, string Kind, bool Converted)> mods,
        TradeStats stats, Preset preset, int range, HashSet<string> consumed, bool itemFractured)
    {
        for (var i = 0; i < mods.Count; i++)
        {
            var (mod, kind, converted) = mods[i];
            var row = Row(mod, kind, stats, preset, range, consumed, itemFractured, converted);
            if (row is null)
                continue;
            if (row.Ids.Count == 0 && i + 1 < mods.Count)
            {
                var joined = mod with
                {
                    Text = mod.Text + " " + mods[i + 1].Mod.Text,
                    Values = mod.Values.Concat(mods[i + 1].Mod.Values).ToArray(),
                    RollRange = mod.RollRange is { Length: > 0 } first ? first : mods[i + 1].Mod.RollRange ?? "",
                };
                var joinedRow = Row(joined, kind, stats, preset, range, consumed, itemFractured, converted);
                if (joinedRow is { Ids.Count: > 0 })
                {
                    yield return joinedRow;
                    i++;
                    continue;
                }
            }
            yield return row;
        }
    }

    private static StatRow? Row(ItemMod mod, string kind, TradeStats stats, Preset preset, int range, HashSet<string> consumed, bool itemFractured, bool converted = false)
    {
        var key = StatMatcher.Key(mod.Text);
        if (preset == Preset.Pseudo && consumed.Contains(key))
            return null;

        var tiered = kind is "explicit" or "fractured" or "desecrated" or "crafted";
        var type = kind;
        var ids = Ids(mod, TypesOf(kind), stats);
        bool selected;
        if (!tiered)
            selected = preset == Preset.BaseItem;
        else if (preset == Preset.BaseItem)
        {
            // Fractured lines are the ones the exact preset is after: on. Plain explicits only
            // of the top two tiers and never of a fractured item; desecrated and crafted off.
            // The converted lines of a flagged item stay off, as the donor leaves them.
            selected = kind switch
            {
                "fractured" => !converted,
                "explicit" => !itemFractured && mod.Tier is int tier && tier <= 2,
                _ => false,
            };
        }
        else
        {
            // The donor's UI preset (initUiModFilters) turns a fractured, desecrated or crafted
            // mod that has an explicit variant into the explicit stat; the donor's second,
            // special-tagged copy of it is the one hidden by hide_for_crafting. Here one line
            // stands for both: it shows in the quick list and asks the site by the explicit id.
            if (kind is "fractured" or "desecrated" or "crafted")
            {
                var explicitMatch = StatMatcher.Match(stats, mod.Text, ["explicit"]);
                if (explicitMatch.Count > 0)
                {
                    ids = explicitMatch.Select(match => match.Id).ToList();
                    type = "explicit";
                }
            }
            selected = mod.Tier is int tier && tier <= 2;
        }

        var value = mod.Values.Count > 0 ? mod.Values[0] : double.NaN;
        // "Adds X to Y ..." is asked for by its middle: one min field, the average of the two.
        if (mod.Values.Count >= 2 && mod.Text.StartsWith("Adds", StringComparison.Ordinal))
            value = (mod.Values[0] + mod.Values[1]) / 2;
        var source = tiered
            ? (mod.Modifier is { Length: > 0 } name ? name + (mod.Tier is int rank ? " " + rank : "") : Capitalized(kind))
            : Capitalized(type);
        var label = tiered
            ? (mod.Affix is "Prefix" or "Suffix" ? mod.Affix[..1] : "") + (mod.Tier is int number ? number.ToString(CultureInfo.InvariantCulture) : "")
            : type switch { "implicit" => "I", "enchant" => "E", "rune" => "R", _ => "" };
        return new StatRow(ids, type, StatMatcher.Clean(mod.Text), value, source, selected, Hidden: false, HiddenWhy: null, Min: Lower(value, range), Max: double.NaN, Preset: preset, TierLabel: label, RollRange: mod.RollRange ?? "");
    }

    private static string Capitalized(string type) => char.ToUpperInvariant(type[0]) + type.Substring(1);

    private static IReadOnlyList<string> TypesOf(string kind) => kind switch
    {
        "fractured" => FracturedTypes,
        "desecrated" => DesecratedTypes,
        "crafted" => CraftedTypes,
        "implicit" => ImplicitTypes,
        "enchant" => EnchantTypes,
        "rune" => RuneTypes,
        _ => ExplicitTypes,
    };

    // The trade ids of a line: by the group of its mod, falling back to the groups a mod of
    // another kind may be listed under.
    private static IReadOnlyList<string> Ids(ItemMod mod, IReadOnlyList<string> types, TradeStats stats)
    {
        foreach (var type in types)
        {
            var found = StatMatcher.Match(stats, mod.Text, [type]);
            if (found.Count > 0)
                return found.Select(match => match.Id).ToList();
        }
        return [];
    }

    private static int Affixes(IReadOnlyList<ItemMod> explicits) =>
        explicits.Where(mod => mod.Affix is { Length: > 0 })
            .Select(mod => (mod.Affix, mod.Modifier, mod.Tier, string.Join(",", mod.Tags)))
            .Distinct().Count();

    private static StatRow Property(string id, string label, double value, bool selected, int range, bool hidden = false, string? why = null) =>
        new([id], "pseudo", $"{label}: {Round(value).ToString("0.##", CultureInfo.InvariantCulture)}", Round(value), "Property", selected, hidden, why, Lower(value, range), double.NaN, Preset.Pseudo);

    private static StatRow Pseudo(string id, string text, double value, bool selected, int range, bool hidden = false, string? why = null) =>
        new([id], "pseudo", Show(text, value), Round(value), "Pseudo", selected, hidden, why, Lower(value, range), double.NaN, Preset.Pseudo);

    // A rule's text with the value in place of the "#": "+# total maximum Life" with 75 →
    // "+75 total maximum Life".
    private static string Show(string text, double value)
    {
        var match = Regex.Match(text, @"[+\-]?#(%?)");
        if (!match.Success)
            return text;
        var sign = value < 0 ? "-" : match.Value.StartsWith("+", StringComparison.Ordinal) ? "+" : "";
        var shown = Math.Abs(Round(value)).ToString("0.##", CultureInfo.InvariantCulture) + match.Groups[1].Value;
        return text.Remove(match.Index, match.Length).Insert(match.Index, sign + shown);
    }

    // Every mod that can feed a pseudo rule, with where it comes from and its first number.
    private static IEnumerable<(ItemMod Mod, string From, double Value)> ModsOf(ClipboardItem item)
    {
        foreach (var mod in item.Implicits)
            yield return (mod, "Implicit", First(mod));
        foreach (var mod in item.Explicits)
            yield return (mod, "Explicit", First(mod));
        foreach (var mod in item.Enchants)
            yield return (mod, "Enchant", First(mod));
        foreach (var mod in item.Runes)
            yield return (mod, "Rune", First(mod));
    }

    private static double First(ItemMod mod) => mod.Values.Count > 0 ? mod.Values[0] : 0;

    // How many places a value keeps: the donor's way - two below 2.3, one below 10, else none.
    internal static int Places(double value) => Math.Abs(value) < 2.3 ? 2 : Math.Abs(value) < 10 ? 1 : 0;

    // The value shown, cut to its places. The epsilon keeps the binary drift of the
    // multiplication ("1.15" as 114.99999...) from cutting a place off.
    internal static double Round(double value)
    {
        var places = Places(value);
        return Math.Truncate(value * Math.Pow(10, places) + 1e-9) / Math.Pow(10, places);
    }

    // The lower bound of a search: the item's value less the tolerance, floored to the value's
    // places; NaN when the line holds no number.
    internal static double Lower(double value, int percent)
    {
        if (double.IsNaN(value))
            return double.NaN;
        var places = Places(value);
        return Math.Floor((value - Math.Abs(value) * percent / 100) * Math.Pow(10, places) + 1e-9) / Math.Pow(10, places);
    }
}
