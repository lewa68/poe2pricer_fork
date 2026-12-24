namespace Poe2Pricer.Core.PriceCheck;

// An item as the game puts it on the clipboard when the cursor is over it (Ctrl+C), cut into
// what the price check needs: the fork's port of what Exiled Exchange 2's parser takes from
// such a text (FORK.md). Made by ClipboardItemParser; read by the stat rules (StatRules) and
// the price check window.
public enum ItemRarity
{
    Normal,
    Magic,
    Rare,
    Unique,
    Gem,
    Currency,
}

// One modifier line as the game shows it. With the advanced descriptions on, the game puts
// the tier range after each number ("+55(40-49) to maximum Life") and a line with the
// modifier's name above ("{ Prefix Modifier "Hale" (Tier: 7) — Defences, Life }"); Text is
// the line without those, Values its numbers from left to right.
public sealed record ItemMod
{
    public required string Text { get; init; }

    public required IReadOnlyList<double> Values { get; init; }

    // "Prefix" or "Suffix"; null when the game did not say.
    public string? Affix { get; init; }

    // "Hale", "of the Whelpling"; null when the game did not say.
    public string? Modifier { get; init; }

    public int? Tier { get; init; }

    // "Defences", "Life", ...: what the line with the name says after the dash.
    public IReadOnlyList<string> Tags { get; init; } = [];

    // The number lies over the tier range the game shows ((augmented) quality aside).
    public bool Augmented { get; init; }

    // The tier's own roll fork, as the game shows it ("48–55"); null when it did not.
    public string? RollRange { get; init; }

    // How the game marked the modifier: "explicit", "fractured", "desecrated", "crafted",
    // "implicit", "enchant" or "rune". A fractured header or a trailing "(fractured)" marker
    // makes the mod fractured (Exiled Exchange 2's ModifierType).
    public string Kind { get; init; } = "explicit";
}

// A damage line: "Physical Damage: 36-61"; "Elemental Damage: 27-36 (fire), 9-13 (cold)"
// gives one for fire and one for cold. Kind: physical, fire, cold, lightning, chaos.
public sealed record ItemDamage(string Kind, double Min, double Max);

public sealed record ClipboardItem
{
    public required ItemRarity Rarity { get; init; }

    // "Body Armours", "Rings", "Bows", "Jewels": what the first line says.
    public required string ItemClass { get; init; }

    // The base type as the trade site names it ("Leatherbound Armour", "Rider Bow").
    public required string BaseType { get; init; }

    // The rare item's name; a magic item's prefix and suffix; null for a normal item.
    public string? Name { get; init; }

    public required IReadOnlyList<ItemDamage> Damage { get; init; } = [];

    public required IReadOnlyList<ItemMod> Implicits { get; init; } = [];

    public required IReadOnlyList<ItemMod> Explicits { get; init; } = [];

    public required IReadOnlyList<ItemMod> Enchants { get; init; } = [];

    // The runes put into the item's sockets.
    public required IReadOnlyList<ItemMod> Runes { get; init; } = [];

    // The numbers of the top block, as shown (quality counted in, where the game does).
    public double? Armour { get; init; }

    public double? Evasion { get; init; }

    public double? EnergyShield { get; init; }

    // The runic ward, where the base has one.
    public double? Ward { get; init; }

    public double? BlockChance { get; init; }

    public double? AttacksPerSecond { get; init; }

    public double? CriticalHitChance { get; init; }

    public int ItemLevel { get; init; }

    public int Quality { get; init; }

    public int? RequiredLevel { get; init; }

    public int? RequiredStrength { get; init; }

    public int? RequiredDexterity { get; init; }

    public int? RequiredIntelligence { get; init; }

    // The rune sockets the base has, filled or not.
    public int Sockets { get; init; }

    public bool Corrupted { get; init; }

    public bool Unidentified { get; init; }

    // The crafted modifiers the item holds, by their own headers.
    public int CraftedCount { get; init; }

    // The game marks the item fractured: the "Fractured Item" flag or a fractured modifier.
    public bool IsFractured { get; init; }

    // The gem's level, for the gems (their price is asked for by it).
    public int GemLevel { get; init; }
}
