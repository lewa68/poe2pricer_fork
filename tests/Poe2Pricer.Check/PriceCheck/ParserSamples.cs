namespace Poe2Pricer.Check;

// The game's own clipboard texts, as Exiled Exchange 2's test items hold them (the fork's
// checks run the parser over them): the plain and the advanced description formats, every
// rarity, the weapons and the rings, corrupted and unidentified.
internal static class ParserSamples
{
    public static string NormalHelmet => """
        Item Class: Helmets
        Rarity: Normal
        Superior Divine Crown
        --------
        Quality: +9% (augmented)
        Armour: 174 (augmented)
        Energy Shield: 60 (augmented)
        Ward: 55 (augmented)
        --------
        Requires: Level 75, 67 (augmented) Str, 67 (augmented) Int
        --------
        Item Level: 81

        """;

    public static string MagicMace => """
        Item Class: Two Hand Maces
        Rarity: Magic
        Crackling Temple Maul of the Brute
        --------
        Physical Damage: 35-72
        Lightning Damage: 1-50 (lightning)
        Critical Hit Chance: 5.00%
        Attacks per Second: 1.20
        --------
        Requires: Level 28, 57 (augmented) Str
        --------
        Item Level: 32
        --------
        { Prefix Modifier "Crackling" (Tier: 7) — Damage, Elemental, Lightning, Attack }
        Adds 1(1-4) to 50(46-66) Lightning Damage
        { Suffix Modifier "of the Brute" (Tier: 8) — Attribute }
        +8(5-8) to Strength

        """;

    public static string RareBow => """
        Item Class: Bows
        Rarity: Rare
        Oblivion Strike
        Rider Bow
        --------
        Physical Damage: 36-61
        Elemental Damage: 27-36 (fire), 9-13 (cold), 5-82 (lightning)
        Critical Hit Chance: 5.00%
        Attacks per Second: 1.20
        --------
        Requires: Level 51, 103 (augmented) Dex
        --------
        Item Level: 80
        --------
        { Prefix Modifier "Shocking" (Tier: 4) — Damage, Elemental, Lightning, Attack }
        Adds 5(1-5) to 82(62-89) Lightning Damage
        { Prefix Modifier "Scorching" (Tier: 5) — Damage, Elemental, Fire, Attack }
        Adds 27(20-30) to 36(31-46) Fire Damage
        { Prefix Modifier "Icy" (Tier: 8) — Damage, Elemental, Cold, Attack }
        Adds 9(6-9) to 13(10-15) Cold Damage
        { Suffix Modifier "of Radiance" (Tier: 1) — Attack }
        +57(41-60) to Accuracy Rating
        15% increased Light Radius

        """;

    public static string UniqueFocus => """
        Item Class: Foci
        Rarity: Unique
        The Eternal Spark
        Crystal Focus
        --------
        Energy Shield: 44 (augmented)
        --------
        Requires: Level 26, 43 (augmented) Int
        --------
        Item Level: 81
        --------
        { Unique Modifier — Defences }
        56(50-70)% increased Energy Shield
        { Unique Modifier — Mana }
        40% increased Mana Regeneration Rate while stationary
        { Unique Modifier — Elemental, Lightning, Resistance }
        +26(20-30)% to Lightning Resistance
        { Unique Modifier — Elemental, Lightning, Resistance }
        +5% to Maximum Lightning Resistance
        { Unique Modifier — Mana }
        40% increased Mana Regeneration Rate
        --------
        A flash of blue, a stormcloud's kiss,
        her motionless dance the pulse of bliss

        """;

    public static string RingWithImplicit => """
        Item Class: Rings
        Rarity: Rare
        Rune Loop
        Prismatic Ring
        --------
        Requires: Level 45
        --------
        Item Level: 79
        --------
        { Implicit Modifier — Elemental, Fire, Cold, Lightning, Resistance }
        +8(7-10)% to all Elemental Resistances
        --------
        { Prefix Modifier "Vaporous" (Tier: 3) — Defences }
        +143(124-151) to Evasion Rating
        { Suffix Modifier "of the Wrestler" (Tier: 7) — Attribute }
        +12(9-12) to Strength
        { Suffix Modifier "of Warmth" (Tier: 3) — Mana }
        8(8-12)% increased Mana Regeneration Rate
        5% increased Light Radius
        { Suffix Modifier "of the Penguin" (Tier: 7) — Elemental, Cold, Resistance }
        +15(11-15)% to Cold Resistance

        """;

    public static string BowWithRuneAndFractured => """
        Item Class: Bows
        Rarity: Rare
        Miracle Siege
        Obliterator Bow
        --------
        Quality: +25% (augmented)
        Physical Damage: 381-705 (augmented)
        Critical Hit Chance: 9.40% (augmented)
        Attacks per Second: 1.15
        --------
        Requires: Level 78, 163 (unmet) Dex
        --------
        Sockets: S S
        --------
        Item Level: 81
        --------
        36% increased Physical Damage (rune)
        --------
        { Implicit Modifier }
        50% reduced Projectile Range
        --------
        { Prefix Modifier "Flaring" (Tier: 1) — Damage, Physical, Attack }
        Adds 32(26-39) to 59(44-66) Physical Damage (fractured)

        { Prefix Modifier "Bloodthirsty" (Tier: 4) — Damage, Physical, Attack }
        134(110-134)% increased Physical Damage

        { Prefix Modifier "Champion's" (Tier: 4) — Damage, Physical, Attack }
        54(45-54)% increased Physical Damage
        +113(98-123) to Accuracy Rating

        { Suffix Modifier "of the Essence" — Speed }
        20(20-25)% chance to gain Onslaught on Killing Hits with this Weapon

        { Suffix Modifier "of the Essence" — Attack }
        +3 to Level of all Attack Skills

        { Suffix Modifier "of Ruin" (Tier: 2) — Attack, Critical }
        +4.4(3.81-4.4)% to Critical Hit Chance

        --------
        Fractured Item

        """;

    public static string CorruptTablet => """
        Item Class: Tablet
        Rarity: Rare
        Planar Challenge
        Delirium Precursor Tablet
        --------
        Item Level: 84
        --------
        { Implicit Modifier }
        Adds a Mirror of Delirium to a Map
        17 uses remaining
        --------
        { Prefix Modifier "Breeding" }
        7(4-10)% increased Pack Size in Map
        { Prefix Modifier "Teeming" }
        Map has 16(25-70)% increased Magic Monsters
        { Suffix Modifier "of the Simulacrum" (Tier: 1) }
        6(10-30)% increased Stack size of Simulacrum Splinters found in Map
        { Suffix Modifier "of Phobia" (Tier: 1) }
        Delirium Encounters in Map are 5(10-30)% more likely to spawn Unique Bosses
        --------
        Can be used in a personal Map Device to add modifiers to a Map.
        --------
        Corrupted
        --------
        Note: ~b/o 1 exalted

        """;

    public static string Waystone => """
        Item Class: Waystones
        Rarity: Rare
        Desolate Route
        Waystone (Tier 14)
        --------
        Revives Available: 2 (augmented)
        Pack Size: +34% (augmented)
        Rare Monsters: +28% (augmented)
        Waystone Drop Chance: +75% (augmented)
        --------
        Item Level: 80
        --------
        { Prefix Modifier "Shocking" (Tier: 1) }
        Area has patches of Shocked Ground — Unscalable Value
        { Prefix Modifier "Painful" (Tier: 1) }
        28(26-30)% increased Monster Damage
        { Suffix Modifier "of Splitting" (Tier: 2) }
        Monsters fire 2 additional Projectiles
        { Suffix Modifier "of Destruction" (Tier: 1) }
        Monsters have 293(260-300)% increased Critical Hit Chance
        +26(26-30)% to Monster Critical Damage Bonus

        """;

    // A skill gem, as the game puts it on the clipboard: the price is asked for by the gem's
    // name (the term) in its category and by its level.
    // The named entries of the fetch's item (properties, requirements) as "Name: values"
    public static string Jacket => """
        Item Class: Body Armours
        Rarity: Rare
        Onslaught Sanctuary
        Sleek Jacket
        --------
        Item Level: 80
        --------
        { Fractured Prefix Modifier "Rotund" (Tier: 7) — Life }
        +110(100-119) to maximum Life
        { Desecrated Prefix Modifier "Apparition's" (Tier: 2) — Evasion, Energy Shield }
        +126(120-141) to Evasion Rating
        { Crafted Suffix Modifier "of the Volcano" (Tier: 3) — Elemental, Fire, Resistance }
        +31(31-35)% to Fire Resistance
        """;

    // A unique as the game copies it: the typographic apostrophe in its name ("Oro's"), a
    // word-only implicit (Bejewelled, the jewel-socket variant) and a granted skill between
    // the implicit and the unique's own mods.
    public static string OrosSacrifice => """
        Item Class: Two Hand Swords
        Rarity: Unique
        Oro’s Sacrifice
        Twilight Longsword
        --------
        Fire Damage: 241-369 (fire)
        Critical Hit Chance: 5.00%
        Attacks per Second: 1.53 (augmented)
        --------
        Requires: Level 54, 62 (unmet) Str, 44 Dex
        --------
        Sockets: J
        --------
        Item Level: 80
        --------
        { Implicit Modifier }
        Bejewelled
        --------
        Grants Skill: Level 18 Infernal Step
        --------
        { Unique Modifier — Damage, Physical, Attack }
        No Physical Damage
        { Unique Modifier — Damage, Elemental, Fire, Attack }
        Adds 241(234-268) to 369(332-410) Fire Damage
        { Unique Modifier — Attack, Speed }
        22(14-22)% increased Attack Speed
        { Unique Modifier — Elemental, Fire, Ailment }
        Hits with this Weapon always Ignite targets that are on Full Life — Unscalable Value
        { Unique Modifier — Damage, Elemental, Fire }
        Gain 12% of Damage as Extra Fire Damage per Sacrificial Flame
        { Unique Modifier }
        Gain 1 Frenzy Charge every 1 second while at maximum Sacrificial Flame
        --------
        Oro stepped forward. The field ahead shifted into a roiling caldera.

        """;

    public static string SkillGem => """
        Item Class: Skill Gems
        Rarity: Gem
        Arctic Armour
        --------
        Level: 19
        --------
        Requires: Level 68, 93 Int
        --------
        Quality: +20% (augmented)
        --------
        +43% to Cold Exposure Amplification
        --------
        Right Click to add this Skill Gem...
        """;

    public static string UncutGem => """
        Item Class: Uncut Skill Gems
        Rarity: Currency
        Uncut Skill Gem (Level 19)
        --------
        Creates a Skill Gem or Level an existing gem to level 19
        --------
        Right Click to engrave a Skill Gem.

        """;

    public static string MetaGem => """
        Rarity: Gem
        Mirage Archer
        --------
        Buff, Persistent, Trigger, Duration, Meta
        Level: 14
        Reservation: 60 Spirit
        --------
        Requires: Level 58, 103 Dex

        """;

    // The same rare ring as SampleRing, without the advanced descriptions on: the implicit
    // section and the explicit section as plain lines.
    public static string PlainRing => """
        Item Class: Rings
        Rarity: Rare
        Doom Coil
        Gold Ring
        --------
        Item Level: 68
        --------
        12% increased Rarity of Items found
        --------
        +55 to maximum Life
        +10 to Strength
        +28% to Fire Resistance

        """;

    // Without the advanced descriptions, with two lines of the implicit section (an implicit
    // and a corrupted one): both belong to the implicit section, not one to each.
    public static string PlainRingTwoImplicits => """
        Item Class: Rings
        Rarity: Rare
        Doom Coil
        Gold Ring
        --------
        Item Level: 68
        --------
        12% increased Rarity of Items found
        10% increased Mana Regeneration Rate
        --------
        +55 to maximum Life
        +10 to Strength

        """;

    // The stackable currency's family: omens, runes, soul cores, the orbs - one name line,
    // a stack size and (for some) a line of what the thing does.
    public static string Omen => """
        Item Class: Omens
        Rarity: Currency
        Omen of Sinistral Eradication
        --------
        Stack Size: 2/10
        --------
        Your next Exotic Prefix will not be consumed

        """;

    public static string Rune => """
        Item Class: Runes
        Rarity: Currency
        Battle Rune
        --------
        Stack Size: 3/20
        """;

    public static string SoulCore => """
        Item Class: Soul Cores
        Rarity: Currency
        Soul Core of Atziri
        --------
        Stack Size: 1/5
        """;

    // A long mod the game wrapped over two lines: the tail has no number of its own and
    // belongs to the mod before it - the plain and the advanced formats alike.
    public static string WrappedRingPlain => """
        Item Class: Rings
        Rarity: Rare
        Doom Coil
        Gold Ring
        --------
        Item Level: 68
        --------
        +8% to all Elemental Resistances
        --------
        10% chance to revive one of your Persistent Minions when you kill an
        enemy affected by Abyssal Wasting
        --------
        +55 to maximum Life

        """;

    public static string WrappedRingAdvanced => """
        Item Class: Rings
        Rarity: Rare
        Doom Coil
        Gold Ring
        --------
        Item Level: 68
        --------
        { Prefix Modifier "Reviving" (Tier: 1) - Minions, Abyss }
        10% chance to revive one of your Persistent Minions when you kill an
        enemy affected by Abyssal Wasting
        --------
        { Suffix Modifier "of Life" (Tier: 3) - Life }
        +55 to maximum Life

        """;

    // A bow whose attack speed is one of the stats the site keeps in two copies: the local
    // one answers for the weapons, the global one for everything else.
    public static string BowWithAttackSpeed => """
        Item Class: Bows
        Rarity: Rare
        Oblivion Strike
        Rider Bow
        --------
        Item Level: 80
        --------
        +8% to all Elemental Resistances
        --------
        30% increased Attack Speed
        +55 to maximum Life

        """;
}
