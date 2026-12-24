using Poe2Pricer.Core.PriceCheck;

namespace Poe2Pricer.Check;

// The parser of the game's clipboard texts (FORK.md, "Прайс-чек предметов"): every sample of
// ParserSamples, parsed into the fields the price check reads.
public static class ClipboardItemParserChecks
{
    [Fact]
    public static void ANormalHelmetWithItsNumbers()
    {
        var item = That.NotNull(ClipboardItemParser.Parse(ParserSamples.NormalHelmet), "the text is an item");
        That.Equal(ItemRarity.Normal, item.Rarity);
        That.Equal("Helmets", item.ItemClass);
        That.Equal("Divine Crown", item.BaseType, "the quality's Superior is not part of the base");
        That.Null(item.Name);
        That.Equal(9, item.Quality);
        That.Equal(174, item.Armour);
        That.Equal(60, item.EnergyShield);
        That.Equal(55, item.Ward, "the ward of the base, where it has one");
        That.Equal(81, item.ItemLevel);
        That.Equal(75, item.RequiredLevel);
        That.Equal(67, item.RequiredStrength);
        That.Null(item.RequiredDexterity);
        That.Equal(67, item.RequiredIntelligence);
        That.Equal(0, item.Implicits.Count);
        That.Equal(0, item.Explicits.Count);
    }

    [Fact]
    public static void AMagicMaceWithItsDamageAndTwoMods()
    {
        var item = That.NotNull(ClipboardItemParser.Parse(ParserSamples.MagicMace), "the text is an item");
        That.Equal(ItemRarity.Magic, item.Rarity);
        That.Equal("Two Hand Maces", item.ItemClass);
        That.Equal("Crackling Temple Maul of the Brute", item.BaseType);
        That.Null(item.Name);
        That.Equal(0, item.Quality);
        That.Equal(5.0, item.CriticalHitChance);
        That.Equal(1.20, item.AttacksPerSecond);
        That.Equal(28, item.RequiredLevel);
        That.Equal(57, item.RequiredStrength);
        That.Equal(32, item.ItemLevel);
        That.Equal(
            new[] { new ItemDamage("physical", 35, 72), new ItemDamage("lightning", 1, 50) }.Select(one => one),
            item.Damage.Select(one => one), "the physical line and the lightning line");
        That.Equal("1–66", item.Explicits[0].RollRange, "the tier's own roll fork out of the line's brackets");
        That.Equal(2, item.Explicits.Count);
        That.Equal("Adds 1 to 50 Lightning Damage", item.Explicits[0].Text);
        That.Equal(new double[] { 1, 50 }.Select(value => value), item.Explicits[0].Values.Select(value => value));
        That.Equal("Prefix", item.Explicits[0].Affix);
        That.Equal("Crackling", item.Explicits[0].Modifier);
        That.Equal(7, item.Explicits[0].Tier);
        That.True(item.Explicits[0].Augmented, "the numbers carried the tier range");
        That.Equal("+8 to Strength", item.Explicits[1].Text);
        That.Equal(new double[] { 8 }.Select(value => value), item.Explicits[1].Values.Select(value => value));
        That.Equal("Suffix", item.Explicits[1].Affix);
        That.Equal("of the Brute", item.Explicits[1].Modifier);
        That.Equal(8, item.Explicits[1].Tier);
    }

    [Fact]
    public static void ARareBowWithElementalDamage()
    {
        var item = That.NotNull(ClipboardItemParser.Parse(ParserSamples.RareBow), "the text is an item");
        That.Equal(ItemRarity.Rare, item.Rarity);
        That.Equal("Oblivion Strike", item.Name);
        That.Equal("Rider Bow", item.BaseType);
        That.Equal(103, item.RequiredDexterity);
        That.Equal(80, item.ItemLevel);
        That.Equal(
            new[]
            {
                new ItemDamage("physical", 36, 61),
                new ItemDamage("fire", 27, 36),
                new ItemDamage("cold", 9, 13),
                new ItemDamage("lightning", 5, 82),
            }.Select(one => one),
            item.Damage.Select(one => one), "the physical line and the three of the elemental line");
        That.Equal(5, item.Explicits.Count, "the two-line modifier counts as two lines");
        That.Equal("Adds 5 to 82 Lightning Damage", item.Explicits[0].Text);
        That.Equal("of Radiance", item.Explicits[3].Modifier);
        That.Equal("+57 to Accuracy Rating", item.Explicits[3].Text);
        That.Equal("15% increased Light Radius", item.Explicits[4].Text);
        That.Equal("of Radiance", item.Explicits[4].Modifier, "the second line of the same modifier");
        That.Equal(1, item.Explicits[4].Tier);
    }

    [Fact]
    public static void AUniqueFocusByItsNameAndItsFlavourPassedOver()
    {
        var item = That.NotNull(ClipboardItemParser.Parse(ParserSamples.UniqueFocus), "the text is an item");
        That.Equal(ItemRarity.Unique, item.Rarity);
        That.Equal("The Eternal Spark", item.Name);
        That.Equal("Crystal Focus", item.BaseType);
        That.Equal(44, item.EnergyShield);
        That.Equal(43, item.RequiredIntelligence);
        That.Equal(5, item.Explicits.Count, "the poem under the modifiers is not a modifier");
        That.Equal("56% increased Energy Shield", item.Explicits[0].Text);
        That.Equal("+26% to Lightning Resistance", item.Explicits[2].Text);
        That.Null(item.Explicits[0].Affix);
        That.Equal(new[] { "Elemental", "Lightning", "Resistance" }.Select(tag => tag), item.Explicits[2].Tags.Select(tag => tag));
    }

    [Fact]
    public static void ARingWhoseImplicitIsItsOwnModifier()
    {
        var item = That.NotNull(ClipboardItemParser.Parse(ParserSamples.RingWithImplicit), "the text is an item");
        That.Equal(1, item.Implicits.Count);
        That.Equal("+8% to all Elemental Resistances", item.Implicits[0].Text);
        That.Equal(new double[] { 8 }.Select(value => value), item.Implicits[0].Values.Select(value => value));
        That.Equal(45, item.RequiredLevel);
        That.Equal(5, item.Explicits.Count, "of Warmth holds two lines");
        That.Equal("+12 to Strength", item.Explicits[1].Text);
        That.Equal("+15% to Cold Resistance", item.Explicits[4].Text);
        That.Equal(7, item.Explicits[4].Tier);
    }

    [Fact]
    public static void ABowWithARuneAFracturedModAndTwoRuneSockets()
    {
        var item = That.NotNull(ClipboardItemParser.Parse(ParserSamples.BowWithRuneAndFractured), "the text is an item");
        That.Equal(ItemRarity.Rare, item.Rarity);
        That.Equal("Miracle Siege", item.Name);
        That.Equal("Obliterator Bow", item.BaseType);
        That.Equal(25, item.Quality);
        That.Equal(new[] { new ItemDamage("physical", 381, 705) }.Select(one => one), item.Damage.Select(one => one));
        That.Equal(9.40, item.CriticalHitChance);
        That.Equal(1.15, item.AttacksPerSecond);
        That.Equal(78, item.RequiredLevel);
        That.Equal(163, item.RequiredDexterity);
        That.Equal(2, item.Sockets);
        That.Equal(81, item.ItemLevel);
        That.Equal(1, item.Runes.Count, "the rune line is a rune, not a mod");
        That.Equal("36% increased Physical Damage", item.Runes[0].Text);
        That.Equal(new double[] { 36 }.Select(value => value), item.Runes[0].Values.Select(value => value));
        That.Equal(1, item.Implicits.Count);
        That.Equal("50% reduced Projectile Range", item.Implicits[0].Text);
        That.Equal(7, item.Explicits.Count);
        That.Equal("Adds 32 to 59 Physical Damage", item.Explicits[0].Text);
        That.Equal(new double[] { 32, 59 }.Select(value => value), item.Explicits[0].Values.Select(value => value));
        That.Equal("+4.4% to Critical Hit Chance", item.Explicits[6].Text);
        That.Equal(new double[] { 4.4 }.Select(value => value), item.Explicits[6].Values.Select(value => value));
        That.Equal("of Ruin", item.Explicits[6].Modifier);
        That.Equal(2, item.Explicits[6].Tier);
        That.Equal(new[] { "Damage", "Physical", "Attack" }.Select(tag => tag), item.Explicits[0].Tags.Select(tag => tag));
        That.False(item.Corrupted);
        That.True(item.IsFractured, "the fractured mod and the Fractured Item flag mark the item");
        That.Equal("fractured", item.Explicits[0].Kind, "the trailing (fractured) marker marks the line");
        That.Equal("explicit", item.Explicits[1].Kind, "a line without the marker stays explicit");
    }

    [Fact]
    public static void AFracturedItemFlagMarksTheItemWithoutAMarkedMod()
    {
        var text = ParserSamples.BowWithRuneAndFractured.Replace(" (fractured)", "", StringComparison.Ordinal);
        var item = That.NotNull(ClipboardItemParser.Parse(text), "the flagged bow");
        That.True(item.IsFractured, "the Fractured Item flag alone marks the item");
        That.Equal("explicit", item.Explicits[0].Kind, "no mod is marked fractured");
        That.Equal(7, item.Explicits.Count, "the mods are all there");
    }

    [Fact]
    public static void APlainFracturedLineKeepsItsKind()
    {
        var item = That.NotNull(ClipboardItemParser.Parse("""
            Item Class: Rings
            Rarity: Rare
            Doom Coil
            Gold Ring
            --------
            +8% to all Elemental Resistances
            --------
            +55(40-49) to maximum Life (fractured)
            """), "the plain ring");
        That.True(item.IsFractured);
        That.Equal(1, item.Implicits.Count, "the first section is the implicit one");
        That.Equal("fractured", item.Explicits[0].Kind, "the plain line's marker marks it fractured");
        That.Equal("+55 to maximum Life", item.Explicits[0].Text);
    }

    [Fact]
    public static void ACorruptTabletWhoseNumberlessImplicitCounts()
    {
        var item = That.NotNull(ClipboardItemParser.Parse(ParserSamples.CorruptTablet), "the text is an item");
        That.Equal(ItemRarity.Rare, item.Rarity);
        That.Equal("Delirium Precursor Tablet", item.BaseType);
        That.Equal(84, item.ItemLevel);
        That.True(item.Corrupted);
        That.Equal(2, item.Implicits.Count);
        That.Equal("Adds a Mirror of Delirium to a Map", item.Implicits[0].Text);
        That.Equal(0, item.Implicits[0].Values.Count, "the line holds no number");
        That.Equal("17 uses remaining", item.Implicits[1].Text);
        That.Equal(4, item.Explicits.Count, "the description, the flag and the note are not mods");
        That.Equal("7% increased Pack Size in Map", item.Explicits[0].Text);
        That.Equal("Delirium Encounters in Map are 5% more likely to spawn Unique Bosses", item.Explicits[3].Text);
    }

    [Fact]
    public static void AWaystoneWithItsTierInTheBaseType()
    {
        var item = That.NotNull(ClipboardItemParser.Parse(ParserSamples.Waystone), "the text is an item");
        That.Equal("Waystones", item.ItemClass);
        That.Equal("Waystone (Tier 14)", item.BaseType);
        That.Equal(80, item.ItemLevel);
        That.Equal(5, item.Explicits.Count);
        That.Equal("Area has patches of Shocked Ground — Unscalable Value", item.Explicits[0].Text);
        That.Equal("Monsters have 293% increased Critical Hit Chance", item.Explicits[3].Text);
    }

    [Fact]
    public static void ASkillGemIsParsedWithItsLevel()
    {
        var item = That.NotNull(ClipboardItemParser.Parse(ParserSamples.SkillGem), "the gem is an item");
        That.Equal(ItemRarity.Gem, item.Rarity);
        That.Equal("Arctic Armour", item.BaseType);
        That.Equal(19, item.GemLevel);
        That.Equal(20, item.Quality);
    }

    [Fact]
    public static void ANegativeRollIsCleanedOff()
    {
        var item = That.NotNull(ClipboardItemParser.Parse("""
            Item Class: Body Armours
            Rarity: Unique
            Queen of the Forest
            Smuggler Coat
            --------
            { Unique Modifier — Elemental, Fire, Resistance }
            -11(-15--10)% to Fire Resistance
            """), "the unique armour");
        That.Equal("-11% to Fire Resistance", item.Explicits[0].Text, "the negative range is taken off the line");
        That.Null(item.Explicits[0].RollRange, "no fork is shown for a negative range");
    }

    [Fact]
    public static void TheTwoWordHeadersKeepTheirKind()
    {
        var item = That.NotNull(ClipboardItemParser.Parse(ParserSamples.Jacket), "the jacket");
        That.Equal(3, item.Explicits.Count, "the three mods of the two-word headers");
        That.Equal(1, item.CraftedCount, "the crafted header is counted");
        That.True(item.IsFractured, "the fractured header marks the item");
        That.Equal(
            new[] { "fractured", "desecrated", "crafted" }.Select(kind => kind),
            item.Explicits.Select(mod => mod.Kind),
            "each header keeps its kind");
    }

    [Fact]
    public static void WhatIsNotAnItemIsRefused()
    {
        That.Null(ClipboardItemParser.Parse(ParserSamples.MetaGem), "a gem is not an item with mods");
        That.Null(ClipboardItemParser.Parse(""), "nothing at all");
        That.Null(ClipboardItemParser.Parse("Item Class: Rings"), "a rarity and a name are needed too");
    }

    [Fact]
    public static void TheSameRingWithoutTheAdvancedDescriptions()
    {
        var item = That.NotNull(ClipboardItemParser.Parse(ParserSamples.PlainRing), "the text is an item");
        That.Equal(ItemRarity.Rare, item.Rarity);
        That.Equal("Doom Coil", item.Name);
        That.Equal("Gold Ring", item.BaseType);
        That.Equal(68, item.ItemLevel);
        That.Equal(1, item.Implicits.Count, "the first plain section is the implicit one");
        That.Equal("12% increased Rarity of Items found", item.Implicits[0].Text);
        That.Equal(3, item.Explicits.Count, "the second plain section is the explicit one");
        That.Equal("+55 to maximum Life", item.Explicits[0].Text);
        That.Equal(new double[] { 55 }.Select(value => value), item.Explicits[0].Values.Select(value => value));
        That.Equal("+10 to Strength", item.Explicits[1].Text);
        That.Equal("+28% to Fire Resistance", item.Explicits[2].Text);
        That.Null(item.Explicits[0].Modifier, "without the descriptions there are no names and tiers");
    }

    [Fact]
    public static void TwoLinesOfOnePlainImplicitSectionStayImplicit()
    {
        var item = That.NotNull(ClipboardItemParser.Parse(ParserSamples.PlainRingTwoImplicits), "the text is an item");
        That.Equal(2, item.Implicits.Count, "both lines of the implicit section are implicits");
        That.Equal("12% increased Rarity of Items found", item.Implicits[0].Text);
        That.Equal("10% increased Mana Regeneration Rate", item.Implicits[1].Text);
        That.Equal(2, item.Explicits.Count, "the section after it holds the explicits, both of them");
        That.Equal("+55 to maximum Life", item.Explicits[0].Text);
        That.Equal("+10 to Strength", item.Explicits[1].Text);
    }

    // The stackable currency's family: the rarity line says Currency, and the one name line
    // is the base type - what the search asks for.
    [Fact]
    public static void TheCurrencyFamilyParses()
    {
        var omen = That.NotNull(ClipboardItemParser.Parse(ParserSamples.Omen), "the omen");
        That.Equal(ItemRarity.Currency, omen.Rarity);
        That.Equal("Omens", omen.ItemClass);
        That.Equal("Omen of Sinistral Eradication", omen.BaseType);
        That.Null(omen.Name);

        var rune = That.NotNull(ClipboardItemParser.Parse(ParserSamples.Rune), "the rune");
        That.Equal(ItemRarity.Currency, rune.Rarity);
        That.Equal("Battle Rune", rune.BaseType);

        var core = That.NotNull(ClipboardItemParser.Parse(ParserSamples.SoulCore), "the soul core");
        That.Equal(ItemRarity.Currency, core.Rarity);
        That.Equal("Soul Core of Atziri", core.BaseType);

        // The uncut gems stand in the same family: their name line with the level is the
        // base type the site knows.
        var uncut = That.NotNull(ClipboardItemParser.Parse(ParserSamples.UncutGem), "the uncut gem");
        That.Equal(ItemRarity.Currency, uncut.Rarity);
        That.Equal("Uncut Skill Gem (Level 19)", uncut.BaseType);
    }

    // The game wraps a long mod over two lines. The plain format: the digit-less tail joins
    // the mod before it right in the parser. The advanced format: some mods stand on two
    // lines of their own right, so the parser keeps them as they came - and the rules join
    // the two back when the two alone match no stat of the site and the two joined do.
    [Fact]
    public static void AWrappedLongModIsJoinedBack()
    {
        var plain = That.NotNull(ClipboardItemParser.Parse(ParserSamples.WrappedRingPlain), "the plain text");
        That.Equal(1, plain.Implicits.Count, "the implicit section stays the implicit one");
        That.Equal(2, plain.Explicits.Count, "the wrapped mod is one mod, its tail joined");
        That.Equal("10% chance to revive one of your Persistent Minions when you kill an enemy affected by Abyssal Wasting", plain.Explicits[0].Text);
        That.Equal(new double[] { 10 }.Select(value => value), plain.Explicits[0].Values.Select(value => value));
        That.Equal("+55 to maximum Life", plain.Explicits[1].Text);

        var advanced = That.NotNull(ClipboardItemParser.Parse(ParserSamples.WrappedRingAdvanced), "the advanced text");
        That.Equal(3, advanced.Explicits.Count, "the parser keeps the lines as they came: the wrap's tail is a line of its own");
        var stats = TradeStats.FromApi(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "trade-stats-sample.json")));
        var rows = StatRules.WithPreset(advanced, stats, 10, Preset.Pseudo);
        var revive = rows.Where(row => row.Text.Contains("Abyssal Wasting")).ToArray();
        That.Equal(1, revive.Length, "the wrapped mod asks as one line");
        That.Equal("10% chance to revive one of your Persistent Minions when you kill an enemy affected by Abyssal Wasting", revive[0].Text);
        That.True(revive[0].Ids.Count > 0, "the joined line matches the site's stat");
    }

    // A unique the game copies with the typographic apostrophe in its name and a word-only
    // implicit: the name comes out the plain way the site knows it, and the implicit line
    // stands on its own - whatever the item, the text is brought to the site's way once.
    [Fact]
    public static void ATypographicApostropheAndAWordOnlyImplicitParse()
    {
        var item = That.NotNull(ClipboardItemParser.Parse(ParserSamples.OrosSacrifice), "the text is an item");
        That.Equal(ItemRarity.Unique, item.Rarity);
        That.Equal("Two Hand Swords", item.ItemClass);
        That.Equal("Oro's Sacrifice", item.Name, "the plain apostrophe, as the trade site and the book spell it");
        That.Equal("Twilight Longsword", item.BaseType);
        That.Equal(1, item.Implicits.Count, "the word-only implicit is one implicit");
        That.Equal("Bejewelled", item.Implicits[0].Text);
        That.Equal("implicit", item.Implicits[0].Kind);
        That.Equal(0, item.Implicits[0].Values.Count, "a word carries no numbers");
        That.Equal(6, item.Explicits.Count, "the unique's own mods, the granted skill not among them");
        That.False(item.Explicits.Any(mod => mod.Text.Contains("Infernal Step")), "the granted skill is not a mod line");
    }
}
