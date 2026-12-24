using Poe2Pricer.Core.Fork;
using Poe2Pricer.Core.PriceCheck;
using Poe2Pricer.Ui.Fork;

namespace Poe2Pricer.Check;

// The rules of the price check (StatRules): which lines of an item go into the search, with
// which bounds - the port of Exiled Exchange 2's rules. The ring is SampleRing's, the texts are
// the site's own (data/trade-stats-sample.json).
public static class StatRulesChecks
{
    private static TradeStats Site() =>
        TradeStats.FromApi(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "trade-stats-sample.json")));

    [Fact]
    public static void ARareRingGetsItsPseudoTotalsPreSelected()
    {
        var rows = StatRules.WithPreset(SampleRing.Make(), Site(), 10, Preset.Pseudo);

        var life = That.NotNull(rows.FirstOrDefault(row => row.Text == "+75 total maximum Life"), "the life total: the mod and twice the strength");
        That.Equal("pseudo.pseudo_total_life", life.Ids[0]);
        That.True(life.Selected, "the life total is pre-selected");
        That.Equal(75, life.Value);
        That.Equal(67, life.Min, "ten percent under the value, floored");
        That.True(double.IsNaN(life.Max), "the upper bound is unset: better rolls are not cut off");

        var res = That.NotNull(rows.FirstOrDefault(row => row.Text == "+28% total Elemental Resistance"), "the elemental total");
        That.True(res.Selected, "the elemental total is pre-selected");
        That.Equal(25, res.Min);

        var fire = That.NotNull(rows.FirstOrDefault(row => row.Text == "+28% total to Fire Resistance"), "the single fire total");
        That.False(fire.Selected, "a single resistance total is not selected");
        That.True(fire.Hidden, "the largest of them is hidden - the elemental total says it");
        That.Equal("hide_ele_res", fire.HiddenWhy);

        // The rules take the mods they count away: the life, strength and resistance lines are
        // gone, what is left is the ring's own.
        That.Null(rows.FirstOrDefault(row => row.Text == "+55 to maximum Life"), "counted into the life total");
        That.Null(rows.FirstOrDefault(row => row.Text == "+10 to Strength"), "counted into the strength total");
        That.Null(rows.FirstOrDefault(row => row.Text == "+28% to Fire Resistance"), "counted into the elemental total");

        var strength = That.NotNull(rows.FirstOrDefault(row => row.Text == "+10 total to Strength"), "the strength total");
        That.False(strength.Selected);
        That.False(strength.Hidden, "a single attribute total stands on its own");

        var light = That.NotNull(rows.FirstOrDefault(row => row.Text == "15% increased Light Radius"), "a mod no rule counts");
        That.True(light.Selected, "a mod of the top two tiers is pre-selected");
        That.False(light.Hidden);
        That.True(light.Ids.Count > 0, "the site knows the light radius");

        var implicitRow = That.NotNull(rows.FirstOrDefault(row => row.Text == "12% increased Rarity of Items found"), "the ring's implicit");
        That.False(implicitRow.Selected, "the implicit is not selected");
        var ilvl = That.NotNull(rows.FirstOrDefault(row => row.Text == "Item Level: 68"), "the item level as a filter row");
        That.False(ilvl.Selected, "the item level is not taken by itself");
        That.Equal(6, rows.Count(row => !row.Hidden), "the item level, two pseudo totals, the strength total, the light radius, the implicit");
    }

    [Fact]
    public static void TheToleranceMovesTheBoundsNotTheValues()
    {
        var stats = Site();
        var item = SampleRing.Make();
        var rows = StatRules.WithPreset(item, stats, 20, Preset.Pseudo);
        That.Equal(60, rows.First(row => row.Text == "+75 total maximum Life").Min, "twenty percent under 75");

        var moved = StatRules.WithRange(StatRules.Rows(item, stats, 10), 20);
        That.Equal(60, moved.First(row => row.Text == "+75 total maximum Life").Min, "the range is taken anew");
        That.Equal(75, moved.First(row => row.Text == "+75 total maximum Life").Value, "the value stays");
    }

    [Fact]
    public static void TheBaseItemPresetShowsTheRawLinesInstead()
    {
        var rows = StatRules.WithPreset(SampleRing.Make(), Site(), 10, Preset.BaseItem);
        That.Equal(0, rows.Count(row => row.Type == "pseudo"), "no totals, no computed values");
        That.True(rows.First(row => row.Type == "implicit").Selected, "the implicit goes into the search");
        That.NotNull(rows.FirstOrDefault(row => row.Text == "+55 to maximum Life"), "the rare holds four mods, fewer than five: its lines show");
        That.NotNull(rows.FirstOrDefault(row => row.Text == "15% increased Light Radius"));
    }

    [Fact]
    public static void TheSearchAsksForTheCategoryWithTheSelectedTotals()
    {
        var stats = Site();
        var item = SampleRing.Make();
        var rows = StatRules.WithPreset(item, stats, 10, Preset.Pseudo);
        var query = StatRules.Query(item, rows.Where(row => row.Selected).ToArray());

        That.False(query.OnlyType, "the totals went into the search");
        That.True(query.Json.Contains("\"category\":{\"option\":\"accessory.ring\"}"), "the pseudo preset asks for the category");
        That.False(query.Json.Contains("\"type\":\"Gold Ring\""), "not for the base type");
        That.True(query.Json.Contains("\"option\":\"securable\""), "the listings the fork can buy");
        That.True(query.Json.Contains("\"id\":\"pseudo.pseudo_total_life\",\"value\":{\"min\":67}"), "the life total is a filter with its bound");
        That.True(query.Json.Contains("\"min\":67"), "with its lower bound");
        That.True(query.Json.Contains("\"corrupted\":{\"option\":\"false\"}"), "a buyer wants no corrupted ring");
        That.True(query.Json.Contains("\"price\":\"asc\""), "the cheapest first");

        var exact = StatRules.Query(item, StatRules.WithPreset(item, stats, 10, Preset.BaseItem).Where(row => row.Selected).ToArray());
        That.True(exact.Json.Contains("\"type\":\"Gold Ring\""), "the base item preset asks for the base type");
        That.False(exact.Json.Contains("accessory.ring"), "not for the category");
    }

    [Fact]
    public static void AWeaponGetsItsDpsAndItsDamageModsTakenOver()
    {
        var item = That.NotNull(ClipboardItemParser.Parse(ParserSamples.BowWithRuneAndFractured), "the text is an item");
        var rows = StatRules.WithPreset(item, Site(), 10, Preset.Pseudo);

        var pdps = That.NotNull(rows.FirstOrDefault(row => row.Text == "Physical DPS: 624"), "the average damage per second, floored by the value's places");
        That.True(pdps.Selected, "a bow is paid for its physical damage");
        That.Equal(562, pdps.Min);
        That.Null(rows.FirstOrDefault(row => row.Text == "Total DPS: 624"), "no elemental damage, no total");

        var aps = That.NotNull(rows.FirstOrDefault(row => row.Text == "Attacks per Second: 1.15"));
        That.False(aps.Selected);
        var crit = That.NotNull(rows.FirstOrDefault(row => row.Text == "Critical Hit Chance: 9.4"));
        That.False(crit.Selected);

        // The damage mods stay in the list next to the DPS row: the buyer ticks what he
        // wants - the "Adds X to Y" is asked for by its middle.
        var adds = That.NotNull(rows.FirstOrDefault(row => row.Text == "Adds 32 to 59 Physical Damage"), "the adds line stands");
        That.True(adds.Selected, "a first-tier line comes selected");
        That.Equal(40, adds.Min, "the middle of 32 and 59, ten percent under");
        That.NotNull(rows.FirstOrDefault(row => row.Text == "134% increased Physical Damage"), "the fourth tier stands, untaken");
        That.NotNull(rows.FirstOrDefault(row => row.Text == "36% increased Physical Damage"), "the rune's line stands too");
        That.False(rows.First(row => row.Text == "36% increased Physical Damage").Selected, "the rune is not taken by itself");
        That.NotNull(rows.FirstOrDefault(row => row.Text == "+4.4% to Critical Hit Chance"), "the critical line stands");

        var accuracy = That.NotNull(rows.FirstOrDefault(row => row.Text == "+113 to Accuracy Rating"), "what the damage does not stand for stays");
        That.False(accuracy.Selected, "the fourth tier is not the top two");
        var onslaught = That.NotNull(rows.FirstOrDefault(row => row.Text == "20% chance to gain Onslaught on Killing Hits with this Weapon"));
        That.NotNull(rows.FirstOrDefault(row => row.Text == "+3 to Level of all Attack Skills"), "a skill level is not the weapon's damage");

        var query = StatRules.Query(item, rows.Where(row => row.Selected).ToArray());
        That.True(query.Json.Contains("\"pdps\":{\"min\":562}"), "the weapon's search filters by its damage per second");
        That.True(query.Json.Contains("\"category\":{\"option\":\"weapon.bow\"}"));
    }

    [Fact]
    public static void TheStrengthOfARingCountsAsLifeAndTheAttributesHideTheirSmallest()
    {
        // A ring of three attributes far apart: the smallest hides, the strength feeds the life.
        var item = SampleRing.Make() with
        {
            Explicits =
            [
                new ItemMod { Text = "+50 to Strength", Values = [50], Affix = "Prefix", Modifier = "Adamant", Tier = 3, Tags = [] },
                new ItemMod { Text = "+14 to Dexterity", Values = [14], Affix = "Prefix", Modifier = "Sleek", Tier = 5, Tags = [] },
                new ItemMod { Text = "+8 to Intelligence", Values = [8], Affix = "Suffix", Modifier = "Savant", Tier = 6, Tags = [] },
                new ItemMod { Text = "+60 to maximum Life", Values = [60], Affix = "Prefix", Modifier = "Hale", Tier = 7, Tags = [] },
            ],
        };
        var rows = StatRules.WithPreset(item, Site(), 10, Preset.Pseudo);

        var life = That.NotNull(rows.FirstOrDefault(row => row.Text == "+160 total maximum Life"), "60 and twice 50");
        That.True(life.Selected);

        var strength = That.NotNull(rows.FirstOrDefault(row => row.Text == "+50 total to Strength"));
        That.False(strength.Hidden, "the largest attribute stands");
        var dexterity = That.NotNull(rows.FirstOrDefault(row => row.Text == "+14 total to Dexterity"));
        var intelligence = That.NotNull(rows.FirstOrDefault(row => row.Text == "+8 total to Intelligence"));
        That.True(intelligence.Hidden, "8 of 50 is under a third");
        That.Equal("hide_attr_smallest_total", intelligence.HiddenWhy);
        That.False(dexterity.Hidden, "14 is not 8, so the middle one stands");
    }

    [Fact]
    public static void ChaosResistanceOfRunesAloneIsTheRunecraftsDoing()
    {
        var item = SampleRing.Make() with
        {
            Explicits =
            [
                new ItemMod { Text = "+12% to Chaos Resistance", Values = [12], Affix = "Suffix", Modifier = "of the Void", Tier = 5, Tags = [] },
            ],
            Runes =
            [
                new ItemMod { Text = "+6% to Chaos Resistance", Values = [6], Affix = null, Modifier = null, Tier = null, Tags = [] },
            ],
        };
        var rows = StatRules.WithPreset(item, Site(), 10, Preset.Pseudo);
        var chaos = That.NotNull(rows.FirstOrDefault(row => row.Text == "+18% total to Chaos Resistance"));
        That.True(chaos.Selected, "the item's own chaos resistance is looked for");
        That.False(chaos.Hidden);

        var runesOnly = SampleRing.Make() with
        {
            Explicits = [],
            Runes =
            [
                new ItemMod { Text = "+6% to Chaos Resistance", Values = [6], Affix = null, Modifier = null, Tier = null, Tags = [] },
            ],
        };
        var runeRows = StatRules.WithPreset(runesOnly, Site(), 10, Preset.Pseudo);
        var runeChaos = That.NotNull(runeRows.FirstOrDefault(row => row.Text == "+6% total to Chaos Resistance"));
        That.False(runeChaos.Selected, "the rune's alone is not the item's");
        That.True(runeChaos.Hidden);
        That.Equal("hide_crafted_chaos", runeChaos.HiddenWhy);
    }

    [Fact]
    public static void TheMovementSpeedOfTheBootsImplicitIsNotSelected()
    {
        var boots = SampleRing.Make() with
        {
            ItemClass = "Boots",
            Explicits = [],
            Implicits = [new ItemMod { Text = "20% increased Movement Speed", Values = [20], Affix = null, Modifier = null, Tier = null, Tags = [] }],
        };
        var implicitAlone = StatRules.WithPreset(boots, Site(), 10, Preset.Pseudo);
        That.False(implicitAlone.First(row => row.Text == "20% increased Movement Speed").Selected, "every pair of the base has it");

        var withMod = boots with
        {
            Explicits = [new ItemMod { Text = "15% increased Movement Speed", Values = [15], Affix = "Prefix", Modifier = "Quick", Tier = 2, Tags = [] }],
        };
        var modRows = StatRules.WithPreset(withMod, Site(), 10, Preset.Pseudo);
        That.True(modRows.First(row => row.Text == "35% increased Movement Speed").Selected, "a rolled movement speed is looked for");
    }

    [Fact]
    public static void AUniqueWithThreeLinesTakesThemAll()
    {
        var unique = SampleRing.Make() with
        {
            Rarity = ItemRarity.Unique,
            Name = "The Nameless Ring",
            Explicits =
            [
                new ItemMod { Text = "+50 to maximum Life", Values = [50] },
                new ItemMod { Text = "+8% to Fire Resistance", Values = [8], Affix = null, Modifier = null, Tier = null, Tags = [] },
            ],
        };
        var rows = StatRules.WithPreset(unique, Site(), 10, Preset.Pseudo);
        That.True(rows.Where(row => row.Type == "explicit").All(row => row.Selected), "the unique's own lines go into the search by themselves");
        That.Null(rows.FirstOrDefault(row => row.Text == "+58% total Elemental Resistance"), "a unique is not asked for by its totals");
        That.NotNull(rows.FirstOrDefault(row => row.Text == "+8% to Fire Resistance"), "its own resist line stays in the list");
        var query = StatRules.Query(unique, rows.Where(row => row.Selected).ToArray());
        That.True(query.Json.Contains("\"name\":\"The Nameless Ring\""), "a unique is asked for by its name");
        That.True(query.Json.Contains("\"type\":\"Gold Ring\""), "and its base type");
    }

    [Fact]
    public static void NothingSelectedAsksForTheTypeAlone()
    {
        var item = SampleRing.Make() with { Explicits = [] };
        var rows = StatRules.WithPreset(item, Site(), 10, Preset.Pseudo).Where(row => row.Selected).ToArray();
        var query = StatRules.Query(item, rows);
        That.True(query.OnlyType, "nothing went into the search but the category");
        That.True(query.Json.Contains("accessory.ring"));
    }

    [Fact]
    public static void AMagicItemsBaseItemTypeCannotBeToldFromItsName()
    {
        var magic = SampleRing.Make() with { Rarity = ItemRarity.Magic, Name = null };
        foreach (var preset in new[] { Preset.Pseudo, Preset.BaseItem })
        {
            var rows = StatRules.WithPreset(magic, Site(), 10, preset).Where(row => row.Selected).ToArray();
            var query = StatRules.Query(magic, rows);
            That.True(query.Json.Contains("\"category\":{\"option\":\"accessory.ring\"}"), $"the {preset} preset asks for the category");
            That.False(query.Json.Contains("Gold Ring"), "not for a base type the name line is not");
        }
    }

    [Fact]
    public static void ThePickersChangeWhatTheSearchAsks()
    {
        var stats = Site();
        var item = SampleRing.Make();
        var rows = StatRules.WithPreset(item, stats, 10, Preset.Pseudo);
        var query = StatRules.Query(item, rows.Where(row => row.Selected).ToArray(), new PriceOptions
        {
            Status = "online",
            Currency = "divine",
            Listed = "1day",
            Rarity = "rare",
        });
        That.True(query.Json.Contains("\"option\":\"online\""), "the listings asked in the state the picker chose");
        That.True(query.Json.Contains("\"price\":{\"option\":\"divine\"}"), "the prices' currency");
        That.True(query.Json.Contains("\"indexed\":{\"option\":\"1day\"}"), "how long ago the listings went up");
        That.True(query.Json.Contains("\"rarity\":{\"option\":\"rare\"}"), "the rarity of the side panel");
    }

    [Fact]
    public static void ThePlateSearchAsksForTheExactBaseButNeverForARareOrAMagicItem()
    {
        // A rare's plate shows the rare's own name, and a magic item's one name line carries
        // its affixes' words around the base - the base cannot be told from it. Neither is
        // searched by base from the plate: the site would take the whole magic line for an
        // unknown type and refuse the search.
        var rare = SampleRing.Make();
        var rows = StatRules.WithPreset(rare, Site(), 10, Preset.Pseudo);
        var query = StatRules.Query(rare, rows.Where(row => row.Selected).ToArray(), new PriceOptions { ByBase = true });
        That.True(query.Json.Contains("\"category\":{\"option\":\"accessory.ring\"}"), "a rare stays with its category");
        That.False(query.Json.Contains("\"type\":\"Gold Ring\""), "the rare is not asked by its base");
        That.False(query.Json.Contains("\"name\""), "the rare's name is not asked for either");

        var magic = That.NotNull(ClipboardItemParser.Parse(ParserSamples.MagicMace), "the magic mace");
        var magicRows = StatRules.WithPreset(magic, Site(), 10, Preset.Pseudo);
        var magicQuery = StatRules.Query(magic, magicRows.Where(row => row.Selected).ToArray(), new PriceOptions { ByBase = true });
        That.True(magicQuery.Json.Contains("\"category\":{\"option\":\"weapon.twomace\"}"), "a magic item stays with its category");
        That.False(magicQuery.Json.Contains("\"type\":\"Crackling Temple Maul of the Brute\""), "the whole magic name line is not asked for as the base");

        var rareModel = new PriceCheckModel
        {
            Item = rare,
            Stats = Site(),
            League = () => "Standard",
            Search = (_, _) => Task.FromResult(new PriceSearch(1, [], "search-1")),
        };
        rareModel.Open(10);
        That.False(rareModel.CanSearchBase, "a rare has no base search on the plate");
        That.Null(rareModel.PlateTip, "and no hint of it");
        That.Null(rareModel.PlateCursor, "nor the hand");
        rareModel.PlateCommand.Execute(null);
        That.False(rareModel.ByBase, "a click on the rare's name plate leaves the base search off");

        var magicModel = new PriceCheckModel
        {
            Item = magic,
            Stats = Site(),
            League = () => "Standard",
            Search = (_, _) => Task.FromResult(new PriceSearch(1, [], "search-1")),
        };
        magicModel.Open(10);
        That.False(magicModel.CanSearchBase, "a magic item has no base search on the plate either");
        magicModel.PlateCommand.Execute(null);
        That.False(magicModel.ByBase, "a click on the magic item's name plate leaves the base search off");

        var unique = SampleRing.Make() with { Rarity = ItemRarity.Unique, Name = "The Nameless Ring" };
        var uniqueRows = StatRules.WithPreset(unique, Site(), 10, Preset.Pseudo);
        var uniqueQuery = StatRules.Query(unique, uniqueRows.Where(row => row.Selected).ToArray(), new PriceOptions { ByBase = true });
        That.True(uniqueQuery.Json.Contains("\"type\":\"Gold Ring\""), "a unique's plate names its base: the second line of the name is asked for");
        That.False(uniqueQuery.Json.Contains("\"name\":\"The Nameless Ring\""), "the unique's name is dropped");
        That.False(uniqueQuery.Json.Contains("\"term\""), "and no term either");

        var uniqueModel = new PriceCheckModel
        {
            Item = unique,
            Stats = Site(),
            League = () => "Standard",
            Search = (_, _) => Task.FromResult(new PriceSearch(1, [], "search-1")),
        };
        uniqueModel.Open(10);
        That.True(uniqueModel.CanSearchBase, "a unique's plate is its base");
        uniqueModel.PlateCommand.Execute(null);
        That.True(uniqueModel.ByBase, "a click turns the base search on");
    }

    // The stackable currency (an omen, a rune, a soul core, an orb): the exact name, and
    // nothing else - not the family, not a term, not the stats.
    [Fact]
    public static void TheCurrencyIsAskedForByItsExactName()
    {
        var omen = That.NotNull(ClipboardItemParser.Parse(ParserSamples.Omen), "the omen");
        var query = StatRules.Query(omen, []);
        That.True(query.Json.Contains("\"type\":\"Omen of Sinistral Eradication\""), "the name line is the base type");
        That.False(query.Json.Contains("\"term\""), "no fuzzy term");
        That.False(query.Json.Contains("\"name\""), "and no name field either");
        That.False(query.Json.Contains("\"category\""), "the family alone is not the answer");
    }

    // An unidentified unique: the base with every unique of it - until one is picked.
    [Fact]
    public static void TheUnidentifiedUniqueAsksForEveryUniqueOfTheBase()
    {
        var unid = SampleRing.Make() with { Rarity = ItemRarity.Unique, Name = null, Unidentified = true };
        var rows = StatRules.WithPreset(unid, Site(), 10, Preset.Pseudo).Where(row => row.Selected).ToArray();
        var query = StatRules.Query(unid, rows);
        That.True(query.Json.Contains("\"type\":\"Gold Ring\""), "the base is asked for");
        That.True(query.Json.Contains("\"rarity\":{\"option\":\"unique\"}"), "every unique of the base");
        That.False(query.Json.Contains("\"name\""), "no name: the item's own is unknown");
    }

    // A click on one of the listed uniques: that one, by name, unidentified - as the item in hand.
    [Fact]
    public static void ThePickedUniqueIsAskedByNameAndUnidentified()
    {
        var unid = SampleRing.Make() with { Rarity = ItemRarity.Unique, Name = null, Unidentified = true };
        var rows = StatRules.WithPreset(unid, Site(), 10, Preset.Pseudo).Where(row => row.Selected).ToArray();
        var query = StatRules.Query(unid, rows, new PriceOptions { Pick = "The Nameless Ring" });
        That.True(query.Json.Contains("\"name\":\"The Nameless Ring\""), "the picked unique's name");
        That.True(query.Json.Contains("\"type\":\"Gold Ring\""), "on the checked base");
        That.True(query.Json.Contains("\"identified\":{\"option\":\"false\"}"), "unidentified, as the item in hand");
        That.False(query.Json.Contains("\"rarity\""), "the rarity picker stands down: the name says it all");
    }

    [Fact]
    public static void TheTwoWordHeadersKeepTheirTierLabels()
    {
        var item = That.NotNull(ClipboardItemParser.Parse(ParserSamples.Jacket), "the jacket");
        var rows = StatRules.WithPreset(item, Site(), 10, Preset.BaseItem);
        That.Equal("P7", rows.First(row => row.Text == "+110 to maximum Life").TierLabel, "the fractured prefix keeps its tier label");
        That.Equal("P2", rows.First(row => row.Text == "+126 to Evasion Rating").TierLabel, "the desecrated prefix keeps its tier label");
        That.Equal("S3", rows.First(row => row.Text == "+31% to Fire Resistance").TierLabel, "the crafted suffix keeps its tier label");
    }

    [Fact]
    public static void FracturedModsAreAskedByTheirOwnStatGroupInTheBaseItemPreset()
    {
        var item = That.NotNull(ClipboardItemParser.Parse(ParserSamples.BowWithRuneAndFractured), "the bow");
        var rows = StatRules.WithPreset(item, Site(), 10, Preset.BaseItem);

        var adds = That.NotNull(rows.FirstOrDefault(row => row.Text == "Adds 32 to 59 Physical Damage"), "the fractured line");
        That.Equal("fractured", adds.Type);
        That.Equal("fractured.stat_1940865751", adds.Ids[0], "the site's fractured stat");
        That.True(adds.Selected, "a fractured line goes into the exact search");
        That.False(adds.Hidden);
        That.Equal("P1", adds.TierLabel, "the fractured prefix keeps its tier label");
        That.False(rows.Any(row => row.Type == "implicit"), "the implicit is left out of a fractured item's exact preset");
        That.Null(rows.FirstOrDefault(row => row.Text == "134% increased Physical Damage"), "the plain explicits stay out of a rare's exact preset of five affixes and more");

        var query = StatRules.Query(item, rows.Where(row => row.Selected).ToArray());
        That.True(query.Json.Contains("\"id\":\"fractured.stat_1940865751\""), "the query asks for the fractured stat");
        That.False(query.Json.Contains("\"fractured_item\""), "a fractured item does not exclude fractured bases");
    }

    [Fact]
    public static void AFlaggedFracturedItemWithNoMarkedModTurnsItsExplicitsIntoFracturedLines()
    {
        var text = ParserSamples.BowWithRuneAndFractured.Replace(" (fractured)", "", StringComparison.Ordinal);
        var item = That.NotNull(ClipboardItemParser.Parse(text), "the flagged bow");
        var rows = StatRules.WithPreset(item, Site(), 10, Preset.BaseItem);

        var adds = That.NotNull(rows.FirstOrDefault(row => row.Text == "Adds 32 to 59 Physical Damage"), "the converted line");
        That.Equal("fractured", adds.Type, "the missing-fracture rule converts the explicits to fractured");
        That.Equal("fractured.stat_1940865751", adds.Ids[0]);
        That.False(adds.Selected, "the converted lines stay off, as the donor leaves them");
        That.False(adds.Hidden, "but they stay in the list");
    }

    [Fact]
    public static void AJacketShowsItsFracturedDesecratedAndCraftedRules()
    {
        var item = That.NotNull(ClipboardItemParser.Parse(ParserSamples.Jacket), "the jacket");
        var rows = StatRules.WithPreset(item, Site(), 10, Preset.BaseItem);

        var life = That.NotNull(rows.FirstOrDefault(row => row.Text == "+110 to maximum Life"), "the fractured prefix");
        That.Equal("fractured", life.Type);
        That.Equal("fractured.stat_3299347043", life.Ids[0]);
        That.True(life.Selected, "the fractured prefix is what the exact preset is after");
        That.False(life.Hidden);

        var evasion = That.NotNull(rows.FirstOrDefault(row => row.Text == "+126 to Evasion Rating"), "the desecrated prefix");
        That.Equal("desecrated", evasion.Type);
        That.True(evasion.Ids.Contains("desecrated.stat_2144192055"), "the global copy");
        That.True(evasion.Ids.Contains("desecrated.stat_53045048"), "the armour's local copy, the one the site answers by");
        That.False(evasion.Selected, "a desecrated line stays out of the search");
        That.False(evasion.Hidden, "but stays in the list");

        var fire = That.NotNull(rows.FirstOrDefault(row => row.Text == "+31% to Fire Resistance"), "the crafted suffix");
        That.Equal("crafted", fire.Type);
        That.Equal("crafted.stat_3372524247", fire.Ids[0]);
        That.False(fire.Selected, "a crafted line stays out of the search");

        var query = StatRules.Query(item, rows.Where(row => row.Selected).ToArray());
        That.True(query.Json.Contains("\"id\":\"fractured.stat_3299347043\""), "the fractured life is asked for");
        That.False(query.Json.Contains("desecrated.stat_"), "not the desecrated line");
        That.False(query.Json.Contains("crafted.stat_"), "nor the crafted one");
    }

    [Fact]
    public static void CraftedKindsWithAnExplicitVariantAreAskedAsExplicitInTheQuickPreset()
    {
        var jacket = That.NotNull(ClipboardItemParser.Parse(ParserSamples.Jacket), "the jacket");
        var jacketRows = StatRules.WithPreset(jacket, Site(), 10, Preset.Pseudo);
        That.True(That.NotNull(jacketRows.FirstOrDefault(row => row.Text == "+110 total maximum Life"), "the life total").Selected, "the fractured life feeds the life total");

        var evasion = That.NotNull(jacketRows.FirstOrDefault(row => row.Text == "+126 to Evasion Rating"), "the desecrated line");
        That.False(evasion.Hidden, "the quick list keeps the line, as the donor's explicit-converted filter does");
        That.Equal("explicit", evasion.Type, "with an explicit variant it is asked as the explicit stat");
        That.True(evasion.Ids.Contains("explicit.stat_2144192055"), "the global copy");
        That.True(evasion.Ids.Contains("explicit.stat_53045048"), "the armour's local copy, the one the site answers by");
        That.True(evasion.Selected, "the top two tier line is ticked");
        That.True(That.NotNull(jacketRows.FirstOrDefault(row => row.Text == "+31% total Elemental Resistance"), "the elemental total").Selected);

        var bow = That.NotNull(ClipboardItemParser.Parse(ParserSamples.BowWithRuneAndFractured), "the bow");
        var bowRows = StatRules.WithPreset(bow, Site(), 10, Preset.Pseudo);
        var adds = That.NotNull(bowRows.FirstOrDefault(row => row.Text == "Adds 32 to 59 Physical Damage"), "the fractured line");
        That.False(adds.Hidden);
        That.Equal("explicit", adds.Type);
        That.Equal("explicit.stat_1940865751", adds.Ids[0]);
        That.True(adds.Selected, "the fractured top-tier line comes pre-ticked");
    }

    [Fact]
    public static void TheExactSearchOfAPlainItemAsksForNoFracturedBase()
    {
        var item = SampleRing.Make();
        var exact = StatRules.Query(item, StatRules.WithPreset(item, Site(), 10, Preset.BaseItem).Where(row => row.Selected).ToArray());
        That.True(exact.Json.Contains("\"fractured_item\":{\"option\":\"false\"}"), "the exact preset excludes fractured bases");
        var quick = StatRules.Query(item, StatRules.WithPreset(item, Site(), 10, Preset.Pseudo).Where(row => row.Selected).ToArray());
        That.False(quick.Json.Contains("\"fractured_item\""), "the quick preset does not ask for a non-fractured base");
    }

    [Fact]
    public static void TheQuickPresetKeepsTheFracturedModAndTheBasePresetRaisesByTheFracturedTier()
    {
        var item = That.NotNull(ClipboardItemParser.Parse(ParserSamples.BowWithRuneAndFractured), "the bow");
        var model = new PriceCheckModel
        {
            Item = item,
            Stats = Site(),
            League = () => "Standard",
            Search = (_, _) => Task.FromResult(new PriceSearch(1, [], "search-1")),
        };
        model.Open(10);
        var quick = That.NotNull(model.Rows.FirstOrDefault(row => row.Text == "Adds 32 to 59 Physical Damage"), "the fractured line shows in the quick list");
        That.Equal("explicit", quick.Stat.Type, "the quick preset asks for its explicit variant");
        That.True(quick.Selected, "the fractured top-tier line is ticked");
        That.True(model.HasRaises, "the fractured tier 1 raises the estimate in the quick preset too");
        model.SuggestCommand.Execute(null);
        That.True(That.NotNull(model.Rows.FirstOrDefault(row => row.Text == "Adds 32 to 59 Physical Damage"), "still there").Selected, "the suggestion keeps the fractured line");

        model.BaseCommand.Execute(null);
        var adds = That.NotNull(model.Rows.FirstOrDefault(row => row.Text == "Adds 32 to 59 Physical Damage"), "the fractured line stands in the base preset");
        That.Equal("fractured", adds.Stat.Type);
        That.True(adds.Selected, "the fractured line is ticked");
        That.True(model.HasRaises, "the fractured tier 1 raises the estimate");
        model.SuggestCommand.Execute(null);
        That.True(That.NotNull(model.Rows.FirstOrDefault(row => row.Text == "Adds 32 to 59 Physical Damage"), "still there").Selected, "the suggestion keeps the fractured line in the base preset");
    }

    [Fact]
    public static void ASkillGemIsPricedByItsLevel()
    {
        var item = That.NotNull(ClipboardItemParser.Parse(ParserSamples.SkillGem), "the gem is an item");
        var rows = StatRules.WithPreset(item, Site(), 10, Preset.Pseudo);
        var level = That.NotNull(rows.FirstOrDefault(row => row.Text == "Gem Level: 19"), "the gem's level as a filter row");
        That.True(level.Selected, "the level is what a gem is asked for by");
        var query = StatRules.Query(item, rows.Where(row => row.Selected).ToArray());
        That.True(query.Json.Contains("\"term\":\"Arctic Armour\""), "the gem's name is the term");
        That.True(query.Json.Contains("\"category\":{\"option\":\"gem.activegem\"}"), "the gem's category");
        That.True(query.Json.Contains("\"gem_level\":{\"min\":17}"), "the level filter with its bound, ten percent under");
    }

    [Fact]
    public static void SocketsAboveTheNormComeTakenByThemselves()
    {
        var bow = That.NotNull(ClipboardItemParser.Parse(ParserSamples.BowWithRuneAndFractured), "the two-socket bow");
        var bowRows = StatRules.WithPreset(bow, Site(), 10, Preset.Pseudo);
        That.False(bowRows.First(row => row.Text == "Sockets: 2").Selected, "two sockets are the bow's norm");
        var threeRows = StatRules.WithPreset(bow with { Sockets = 3 }, Site(), 10, Preset.Pseudo);
        That.True(threeRows.First(row => row.Text == "Sockets: 3").Selected, "a socket above the norm is looked for");
        var helmet = That.NotNull(ClipboardItemParser.Parse(ParserSamples.NormalHelmet), "the one-socket helmet");
        helmet = helmet with { Sockets = 2 };
        var helmetRows = StatRules.WithPreset(helmet, Site(), 10, Preset.Pseudo);
        That.True(helmetRows.First(row => row.Text == "Sockets: 2").Selected, "two sockets over the helmet's one");
    }

    [Fact]
    public static void AHelmetAsksTheSiteForItsDefences()
    {
        var item = SampleRing.Make() with { ItemClass = "Helmets", Armour = 300, Evasion = 200, EnergyShield = 100, Ward = 90 };
        var rows = StatRules.WithPreset(item, Site(), 10, Preset.Pseudo);
        That.True(rows.First(row => row.Text == "Armour: 300").Selected, "the armour of the base is a defence the buyer looks at");
        That.True(rows.First(row => row.Text == "Energy Shield: 100").Selected);
        var ward = That.NotNull(rows.FirstOrDefault(row => row.Text == "Runic Ward: 90"), "the ward of the base");
        That.True(ward.Selected, "the ward goes into the search with the rest");
        var query = StatRules.Query(item, rows.Where(row => row.Selected).ToArray());
        That.True(query.Json.Contains("\"ward\":{\"min\":81}"), "the ward filter with its bound");
        That.True(query.Json.Contains("\"ar\":{\"min\":270}"), "the armour filter with its bound");
    }

    [Fact]
    public static void TheLinesCarryTheirTierLabels()
    {
        var baseRows = StatRules.WithPreset(SampleRing.Make(), Site(), 10, Preset.BaseItem);
        That.Equal("I", baseRows.First(row => row.Type == "implicit").TierLabel, "the implicit is an I");
        That.Equal("P7", baseRows.First(row => row.Text == "+55 to maximum Life").TierLabel, "a prefix with its tier");
        That.Equal("S4", baseRows.First(row => row.Text == "+28% to Fire Resistance").TierLabel, "a suffix with its tier");
        That.Equal("S1", baseRows.First(row => row.Text == "15% increased Light Radius").TierLabel);
        var pseudoRows = StatRules.WithPreset(SampleRing.Make(), Site(), 10, Preset.Pseudo);
        That.Equal("", pseudoRows.First(row => row.Text == "+75 total maximum Life").TierLabel, "the totals carry no tier");
    }

    [Fact]
    public static void TwoAlikeRunesDoNotBreakTheTolerance()
    {
        // Two alike runes give two equal lines: the tolerance change keeps its way with them.
        var rune = new ItemMod { Text = "Recover 2% of Life on Kill", Values = [2], Affix = null, Modifier = null, Tier = null, Tags = [] };
        var model = new PriceCheckModel
        {
            Item = SampleRing.Make() with { Runes = [rune, rune] },
            Stats = Site(),
            League = () => "Standard",
            Search = (_, _) => Task.FromResult(new PriceSearch(1, [], "search-1")),
        };
        model.Open(10);
        That.Equal(2, model.Rows.Count(row => row.Text == "Recover 2% of Life on Kill"), "two equal lines are shown");
        model.Range = "20";
        That.Equal("20", model.Range, "the tolerance was taken");
    }

    // A closed (unidentified) unique of a base with more than one unique: nothing is searched
    // until the player picks one of the grid; the pick is searched closed - by its name on the
    // checked base with the identified filter off.
    [Fact]
    public static void AClosedUniqueOfAManyUniqueBaseIsPickedBeforeAnythingIsSearched()
    {
        var queries = new List<PriceQuery>();
        var searches = 0;
        var model = new PriceCheckModel
        {
            Item = SampleRing.Make() with { Rarity = ItemRarity.Unique, Name = null, BaseType = "Shortsword", Unidentified = true },
            Stats = Site(),
            League = () => "Standard",
            Search = (query, _) => { searches++; queries.Add(query); return Task.FromResult(new PriceSearch(1, [], "search-" + searches)); },
            BaseUniques =
            [
                new UnidentifiedUnique("Redbeak", "Redbeak", "https://web.poecdn.com/redbeak.png"),
                new UnidentifiedUnique("Bluetongue", "Bluetongue", "https://web.poecdn.com/bluetongue.png"),
            ],
        };
        model.Open(10);
        That.Equal(2, model.UniqueChoices.Count, "the base's uniques stand in the picker's grid");
        That.True(model.ShowUniqueChoices, "the grid is shown");
        model.SearchAsync().GetAwaiter().GetResult();
        That.Equal(0, searches, "nothing is searched while the unique is not picked");
        That.Equal(ForkTexts.Get("PcUnidPick"), model.Status, "the window says what is waited for");

        model.PickUniqueCommand.Execute(model.UniqueChoices[1]);
        That.Equal(0, model.UniqueChoices.Count, "the pick closes the grid");
        That.Equal(1, searches, "the picked unique is searched at once");
        That.True(queries[0].Json.Contains("\"name\":\"Bluetongue\""), "by its name");
        That.True(queries[0].Json.Contains("\"type\":\"Shortsword\""), "on the checked base");
        That.True(queries[0].Json.Contains("\"identified\":{\"option\":\"false\"}"), "closed, as the item in hand is");
        That.Equal(ForkTexts.Get("PcUnidPicked"), model.UnidentifiedNote, "the note says the prices are the unidentified ones'");
    }

    // A base with a single unique: the closed item can only be that one, so it is searched
    // closed right away - no picker, no first search without the filter.
    [Fact]
    public static void AClosedUniqueOfASingleUniqueBaseIsSearchedClosedAtOnce()
    {
        var queries = new List<PriceQuery>();
        var model = new PriceCheckModel
        {
            Item = SampleRing.Make() with { Rarity = ItemRarity.Unique, Name = null, Unidentified = true },
            Stats = Site(),
            League = () => "Standard",
            Search = (query, _) => { queries.Add(query); return Task.FromResult(new PriceSearch(1, [], "search-1")); },
            BaseUniques = [new UnidentifiedUnique("Perandus Seal", "Perandus Seal", "")],
        };
        model.Open(10);
        That.Equal(0, model.UniqueChoices.Count, "a single unique needs no picker");
        model.SearchAsync().GetAwaiter().GetResult();
        That.Equal(1, queries.Count, "it is searched at once");
        That.True(queries[0].Json.Contains("\"name\":\"Perandus Seal\""), "by its name");
        That.True(queries[0].Json.Contains("\"identified\":{\"option\":\"false\"}"), "closed, without a pick to make");
    }

    // The book knows nothing of the base: the trade itself is asked once for the base's
    // uniques, the grid is built out of the answer, and no prices are shown before the pick.
    [Fact]
    public static void TheTradeItselfTellsTheUniquesWhenTheBookKnowsNone()
    {
        var queries = new List<PriceQuery>();
        PriceSearch Found() => new(3,
        [
            new PriceListing("a", "Perandus Seal", "Gold Ring", 5, "Divine Orb", "seller", "Char", true, "@seller Hi", Icon: "https://web.poecdn.com/perandus.png"),
            new PriceListing("b", "Perandus Seal", "Gold Ring", 7, "Divine Orb", "seller2", "Char2", true, "@seller2 Hi", Icon: "https://web.poecdn.com/perandus.png"),
            new PriceListing("c", "Grim Band", "Gold Ring", 9, "Divine Orb", "seller3", "Char3", true, "@seller3 Hi", Icon: "https://web.poecdn.com/grim.png"),
        ], "search-1");
        var model = new PriceCheckModel
        {
            Item = SampleRing.Make() with { Rarity = ItemRarity.Unique, Name = null, Unidentified = true },
            Stats = Site(),
            League = () => "Standard",
            Search = (query, _) => { queries.Add(query); return Task.FromResult(Found()); },
        };
        model.Open(10);
        model.SearchAsync().GetAwaiter().GetResult();
        That.Equal(1, queries.Count, "the trade was asked once, only to learn the base's uniques");
        That.Equal(2, model.UniqueChoices.Count, "the answer's uniques stand in the picker");
        That.Equal("Perandus Seal", model.UniqueChoices[0].Name);
        That.False(model.HasListings, "no prices are shown before the pick");
        That.Equal(ForkTexts.Get("PcUnidPick"), model.Status);

        model.PickUniqueCommand.Execute(model.UniqueChoices[1]);
        That.Equal(2, queries.Count, "the pick is what is searched");
        That.True(queries[1].Json.Contains("\"name\":\"Grim Band\""), "the picked unique's name");
        That.True(queries[1].Json.Contains("\"identified\":{\"option\":\"false\"}"), "searched closed");
    }

    // A unique the game copies with the typographic apostrophe in its name: the site is asked
    // by the plain one (it takes no other), and the word-only implicit - Bejewelled, the
    // jewel-socket variant - is a line of its own that a tick takes into the search.
    [Fact]
    public static void AUniqueWithATypographicApostropheAndAWordOnlyImplicitSearches()
    {
        var item = That.NotNull(ClipboardItemParser.Parse(ParserSamples.OrosSacrifice), "the sword");
        var rows = StatRules.WithPreset(item, Site(), 10, Preset.Pseudo);

        var bejewelled = That.NotNull(rows.FirstOrDefault(row => row.Text == "Bejewelled"), "the implicit line");
        That.Equal("implicit", bejewelled.Type);
        That.Equal("implicit.stat_3776010149", bejewelled.Ids[0], "the site knows the word-only implicit");
        That.False(bejewelled.Selected, "the implicit starts unticked, as EE2's quick preset leaves it");

        var model = new PriceCheckModel
        {
            Item = item,
            Stats = Site(),
            League = () => "Standard",
            Search = (query, _) => Task.FromResult(new PriceSearch(1, [], "search-1")),
        };
        model.Open(10);
        // The tick goes through the model's own command, as the window's click does.
        var ticked = That.NotNull(model.Rows.FirstOrDefault(row => row.Text == "Bejewelled"), "the row in the window");
        model.ToggleCommand.Execute(ticked);
        That.True(ticked.Selected, "the Bejewelled line is ticked");
        var taken = model.Rows.Where(row => !row.Hidden).Select(row => row.Taken()).ToArray();
        var query = StatRules.Query(item, taken);
        That.True(query.Json.Contains("\"name\":\"Oro\\u0027s Sacrifice\""), "the name the site takes, with the plain apostrophe (the JSON writer escapes it, the site decodes it back)");
        That.True(query.Json.Contains("\"type\":\"Twilight Longsword\""), "on its base");
        That.True(query.Json.Contains("\"id\":\"implicit.stat_3776010149\""), "the ticked Bejewelled line goes into the search");
    }

    // The weapon's line that the site keeps in two copies: the local id answers for the
    // weapons, the global one for the rest - the line carries both and the search asks them
    // together (a count of at least one), for asking the global id alone found nothing on
    // the very weapon the line came from.
    [Fact]
    public static void AWeaponsLineAsksForTheSitesCopiesTogether()
    {
        var stats = Site();
        var item = That.NotNull(ClipboardItemParser.Parse(ParserSamples.BowWithAttackSpeed), "the bow");
        var rows = StatRules.WithPreset(item, stats, 10, Preset.Pseudo);
        var speed = That.NotNull(rows.FirstOrDefault(row => row.Text == "30% increased Attack Speed"), "the speed line");
        That.True(speed.Ids.Contains("explicit.stat_210067635"), "the weapon's local copy");
        That.True(speed.Ids.Contains("explicit.stat_681332047"), "the global copy");

        var ask = rows.Select(row => row.Text == "30% increased Attack Speed" ? row with { Selected = true } : row).ToArray();
        var query = StatRules.Query(item, ask);
        That.True(query.Json.Contains("\"type\":\"count\""), "the copies go as one ask: either matches");
        That.True(query.Json.Contains("\"id\":\"explicit.stat_210067635\""), "the local id in the ask");
        That.True(query.Json.Contains("\"id\":\"explicit.stat_681332047\""), "the global id in the ask");
        That.True(query.Json.Contains("\"min\":1"), "one of the copies is enough");
    }
}
