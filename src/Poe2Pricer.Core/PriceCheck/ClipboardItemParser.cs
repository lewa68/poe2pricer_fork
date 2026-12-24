using System.Globalization;
using System.Text.RegularExpressions;

namespace Poe2Pricer.Core.PriceCheck;

// Parses what the game puts on the clipboard when the cursor is over an item (Ctrl+C) into a
// ClipboardItem - the port of Exiled Exchange 2's parser, cut to what the price check needs.
// The text is sections over "--------" lines: the head with the class, the rarity and the name;
// then the numbers of the top block (Quality, Armour, Damage, ...); then the mods - with the
// advanced descriptions on, each under a "{ Prefix Modifier "Hale" (Tier: 7) — Defences, Life }"
// line, without them as plain sections (the implicit one first). Returns null when the text is
// not an item the price check can use.
public static partial class ClipboardItemParser
{
    private static readonly Regex Range = StatRange();
    private static readonly Regex Header = new(
        @"^\{\s*(?:(?<extra>[A-Za-z]+)\s+)?(?<kind>[A-Za-z]+)\s+Modifier\b(?<rest>.*)\}$", RegexOptions.Compiled);
    private static readonly Regex HeaderName = new("\"(?<name>[^\"]+)\"", RegexOptions.Compiled);
    private static readonly Regex HeaderTier = new(@"\(Tier:\s*(?<tier>\d+)\)", RegexOptions.Compiled);
    private static readonly Regex Marker = new(@"\(\s*(?<marker>fractured|crafted|desecrated)\s*\)\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex DamagePair = new(
        @"(?<min>\d[\d.,]*)\s*[-–]\s*(?<max>\d[\d.,]*)\s*(?:\((?<kind>\w+)\))?", RegexOptions.Compiled);
    private static readonly Regex Label = new(@"^(?<label>[A-Z][\w %]*):\s*(?<value>.*)$", RegexOptions.Compiled);

    public static ClipboardItem? Parse(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        // The game writes its apostrophes the typographic way ("Oro's Sacrifice"); the trade
        // site and poe.ninja know the names, the bases and the stats by the plain one, so the
        // text is brought to it before anything else reads it - whatever the item.
        var plain = text.Replace("\u2019", "'").Replace("\u2018", "'");
        var sections = Sections(plain.Replace("\r\n", "\n").Split('\n'));
        if (sections.Count == 0)
            return null;

        // The head: the class, the rarity, the name lines.
        string? itemClass = null;
        ItemRarity? rarity = null;
        var names = new List<string>();
        foreach (var line in sections[0])
        {
            var clean = line.Trim();
            if (clean.StartsWith("Item Class:", StringComparison.Ordinal))
                itemClass = After(clean, "Item Class:");
            else if (clean.StartsWith("Rarity:", StringComparison.Ordinal))
                rarity = Rarity(After(clean, "Rarity:"));
            else if (clean.Length > 0)
                names.Add(clean);
        }
        if (itemClass is null || rarity is null || names.Count == 0)
            return null;

        // The rest of the sections, in the order the game writes them. Once a section held mods,
        // what comes after is flavour, not mods.
        var read = new Building
        {
            Rarity = rarity.Value,
            ItemClass = itemClass,
            BaseType = (rarity is ItemRarity.Rare or ItemRarity.Unique && names.Count > 1 ? names[^1] : names[0])
                .Replace("Superior ", "", StringComparison.Ordinal).Trim(),
            Name = rarity is ItemRarity.Rare or ItemRarity.Unique && names.Count > 1 ? names[0] : null,
        };
        var modsDone = false;
        foreach (var section in sections.Skip(1))
        {
            var lines = section.Select(line => line.Trim()).Where(line => line.Length > 0).ToList();
            if (lines.Count == 0)
                continue;
            if (lines.Any(line => line.StartsWith('{')))
            {
                WithHeaders(lines, read);
                modsDone = true;
            }
            else
                modsDone |= Plain(lines, read, modsDone);
        }
        return new ClipboardItem
        {
            Rarity = read.Rarity,
            ItemClass = read.ItemClass,
            BaseType = read.BaseType,
            Name = read.Name,
            Damage = [.. read.Damage],
            Implicits = [.. read.Implicits],
            Explicits = [.. read.Explicits],
            Enchants = [.. read.Enchants],
            Runes = [.. read.Runes],
            Armour = read.Armour,
            Evasion = read.Evasion,
            EnergyShield = read.EnergyShield,
            Ward = read.Ward,
            BlockChance = read.BlockChance,
            AttacksPerSecond = read.AttacksPerSecond,
            CriticalHitChance = read.CriticalHitChance,
            ItemLevel = read.ItemLevel,
            Quality = read.Quality,
            RequiredLevel = read.RequiredLevel,
            RequiredStrength = read.RequiredStrength,
            RequiredDexterity = read.RequiredDexterity,
            RequiredIntelligence = read.RequiredIntelligence,
            Sockets = read.Sockets,
            Corrupted = read.Corrupted,
            Unidentified = read.Unidentified,
            CraftedCount = read.Crafted,
            IsFractured = read.Fractured || read.Explicits.Any(mod => mod.Kind == "fractured"),
            GemLevel = read.GemLevel,
        };
    }

    // What the parser reads on its way; the item is made of it at the end.
    private sealed class Building
    {
        public required ItemRarity Rarity { get; init; }
        public required string ItemClass { get; init; }
        public required string BaseType { get; init; }
        public string? Name;
        public readonly List<ItemDamage> Damage = [];
        public readonly List<ItemMod> Implicits = [];
        public readonly List<ItemMod> Explicits = [];
        public readonly List<ItemMod> Enchants = [];
        public readonly List<ItemMod> Runes = [];
        public double? Armour;
        public double? Evasion;
        public double? EnergyShield;
        public double? Ward;
        public double? BlockChance;
        public double? AttacksPerSecond;
        public double? CriticalHitChance;
        public int ItemLevel;
        public int Quality;
        public int? RequiredLevel;
        public int? RequiredStrength;
        public int? RequiredDexterity;
        public int? RequiredIntelligence;
        public int Sockets;
        public bool Corrupted;
        public bool Unidentified;
        public bool Fractured;
        public int Crafted;
        public int GemLevel;
    }

    // The sections of the text: the lines between the "--------" lines, empty ones dropped.
    private static List<List<string>> Sections(string[] lines)
    {
        var sections = new List<List<string>>();
        var current = new List<string>();
        foreach (var line in lines)
        {
            if (line.Trim() == "--------")
            {
                sections.Add(current);
                current = new List<string>();
            }
            else
                current.Add(line);
        }
        sections.Add(current);
        return sections.Where(section => section.Count > 0).ToList();
    }

    // A section with the advanced descriptions' "{ ... Modifier ... }" lines: every header is
    // one modifier, the lines under it its stats; a rune line stands for itself.
    private static void WithHeaders(List<string> lines, Building read)
    {
        string? affix = null;
        string? modifier = null;
        int? tier = null;
        IReadOnlyList<string> tags = [];
        var kind = "explicit";
        foreach (var line in lines)
        {
            if (line.StartsWith('{'))
            {
                var head = Header.Match(line);
                var kindWord = head.Success ? head.Groups["kind"].Value : "explicit";
                var extraWord = head.Success ? head.Groups["extra"].Value : "";
                kind = HeaderKind(kindWord, extraWord);
                affix = kindWord is "Prefix" or "Suffix" ? kindWord : null;
                if (kind == "crafted")
                    read.Crafted++;
                modifier = HeaderName.Match(line).Groups["name"].Value is { Length: > 0 } name ? name : null;
                tier = int.TryParse(HeaderTier.Match(line).Groups["tier"].Value, out var parsed) ? parsed : null;
                tags = Tags(line);
                continue;
            }
            if (line.EndsWith("(rune)", StringComparison.OrdinalIgnoreCase))
            {
                read.Runes.Add(Mod(line, null, null, null, [], "rune"));
                continue;
            }
            var lineKind = ModKind(line, kind);
            var mod = Mod(line, affix, modifier, tier, tags, lineKind);
            if (lineKind == "implicit")
                read.Implicits.Add(mod);
            else if (lineKind == "enchant")
                read.Enchants.Add(mod);
            else
                read.Explicits.Add(mod);
        }
    }

    // The kind a header names: Fractured wins over Desecrated and Crafted, as the donor's
    // parseModInfoLine lets it; Implicit and Enchant stand for their whole section.
    private static string HeaderKind(string kindWord, string extraWord) => kindWord switch
    {
        "Implicit" => "implicit",
        "Enchant" => "enchant",
        _ => extraWord switch
        {
            "Fractured" => "fractured",
            "Desecrated" => "desecrated",
            "Crafted" => "crafted",
            _ => "explicit",
        },
    };

    // The kind of one mod line: its trailing marker ("(fractured)") overrides a plain header;
    // a Fractured header or marker wins over Desecrated and Crafted.
    private static string ModKind(string line, string headerKind)
    {
        var match = Marker.Match(line);
        var marker = match.Success ? match.Groups["marker"].Value.ToLowerInvariant() : null;
        if (headerKind is "implicit" or "enchant")
            return headerKind;
        if (headerKind == "fractured" || marker == "fractured")
            return "fractured";
        if (headerKind is "desecrated" or "crafted")
            return headerKind;
        return marker ?? headerKind;
    }

    // A section without headers: the game's numbers, the flags, the rune lines, or - with the
    // advanced descriptions off - the mods, the implicit section first. What the fork does not
    // know (a label it has no field for, a flavour text) is passed over. Says whether the
    // section held mods, so what comes after is not taken for mods again.
    private static bool Plain(List<string> lines, Building read, bool modsDone)
    {
        var mods = false;
        // With the advanced descriptions off the mod lines of one section belong together: the
        // first such section is the implicit one, the ones after it the explicits.
        var toImplicit = !modsDone && read.Implicits.Count == 0 && read.Explicits.Count == 0;
        // The game's wrap of a long mod: the digit-less tail joins the mod before it.
        string? lastRaw = null;
        List<ItemMod>? target = null;
        foreach (var line in lines)
        {
            if (line.EndsWith("(rune)", StringComparison.OrdinalIgnoreCase))
            {
                read.Runes.Add(Mod(line, null, null, null, [], "rune"));
                mods = true;
                lastRaw = null;
                target = null;
                continue;
            }
            if (Flag(line, read) || line.StartsWith("Note:", StringComparison.Ordinal))
            {
                lastRaw = null;
                target = null;
                continue;
            }
            var label = Label.Match(line);
            if (label.Success)
            {
                Property(label.Groups["label"].Value, label.Groups["value"].Value, read);
                lastRaw = null;
                target = null;
                continue;
            }
            // With the advanced descriptions off a mod line holds a number and no label; the
            // digit-less tail of a wrapped mod carries none and joins the mod before it.
            if (line.Any(char.IsDigit))
            {
                if (toImplicit)
                {
                    read.Implicits.Add(Mod(line, null, null, null, [], "implicit"));
                    target = read.Implicits;
                }
                else
                {
                    read.Explicits.Add(Mod(line, null, null, null, [], ModKind(line, "explicit")));
                    target = read.Explicits;
                }
                lastRaw = line;
                mods = true;
            }
            else if (lastRaw is not null && target is not null)
            {
                lastRaw += " " + line;
                target.RemoveAt(target.Count - 1);
                target.Add(toImplicit
                    ? Mod(lastRaw, null, null, null, [], "implicit")
                    : Mod(lastRaw, null, null, null, [], ModKind(lastRaw, "explicit")));
            }
        }
        return mods;
    }

    // The labels the price check has a field for; the rest of the label lines are passed over.
    private static void Property(string label, string value, Building read)
    {
        switch (label)
        {
            case "Quality":
                read.Quality = (int)First(value);
                break;
            case "Item Level":
                read.ItemLevel = (int)First(value);
                break;
            case "Level":
                read.GemLevel = (int)First(value);
                break;
            case "Sockets":
                read.Sockets = value.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
                break;
            case "Requires":
                Requires(value, read);
                break;
            case "Armour":
                read.Armour = Leading(value);
                break;
            case "Evasion Rating":
                read.Evasion = Leading(value);
                break;
            case "Energy Shield":
                read.EnergyShield = Leading(value);
                break;
            case "Ward":
            case "Runic Ward":
                read.Ward = Leading(value);
                break;
            case "Block":
            case "Block Chance":
            case "Chance to Block":
                read.BlockChance = Leading(value);
                break;
            case "Attacks per Second":
                read.AttacksPerSecond = Leading(value);
                break;
            case "Critical Hit Chance":
                read.CriticalHitChance = Leading(value);
                break;
            case "Physical Damage":
                Damage("physical", value, read);
                break;
            case "Elemental Damage":
                Damage(null, value, read);
                break;
            case "Fire Damage":
            case "Cold Damage":
            case "Lightning Damage":
            case "Chaos Damage":
                Damage(label.Split(' ')[0].ToLowerInvariant(), value, read);
                break;
        }
    }

    // "Physical Damage: 36-61" gives one line; "Elemental Damage: 27-36 (fire), 9-13 (cold)"
    // gives two, by the kind named in the brackets. What the brackets name instead (augmented)
    // is passed over, and the kind of the label stands.
    private static void Damage(string? kind, string value, Building read)
    {
        foreach (var pair in DamagePair.Matches(value).Cast<Match>())
        {
            var named = pair.Groups["kind"].Value.ToLowerInvariant();
            var of = named is "fire" or "cold" or "lightning" or "chaos" ? named : kind ?? "physical";
            var min = Leading(pair.Groups["min"].Value);
            var max = Leading(pair.Groups["max"].Value);
            if (min is { } low && max is { } high)
                read.Damage.Add(new ItemDamage(of, low, high));
        }
    }

    // "Requires: Level 78, 163 (unmet) Dex" - the level and the attributes, augmented or not.
    private static void Requires(string value, Building read)
    {
        foreach (var part in value.Split(','))
        {
            var token = part.Trim();
            if (token.StartsWith("Level", StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(new string(token.Where(char.IsDigit).ToArray()), out var level))
                read.RequiredLevel = level;
            else if (token.EndsWith(" Str") || token.EndsWith(" Dex") || token.EndsWith(" Int"))
            {
                var number = Leading(new string(token.Where(char.IsDigit).ToArray()));
                if (number is { } points)
                {
                    if (token.EndsWith(" Str"))
                        read.RequiredStrength = (int)points;
                    else if (token.EndsWith(" Dex"))
                        read.RequiredDexterity = (int)points;
                    else
                        read.RequiredIntelligence = (int)points;
                }
            }
        }
    }

    // One modifier line, without the roll ranges and the markers, with its numbers.
    private static ItemMod Mod(string line, string? affix, string? modifier, int? tier, IReadOnlyList<string> tags, string kind) =>
        new()
        {
            Text = StatMatcher.Clean(line),
            Values = StatMatcher.Numbers(line),
            Affix = affix,
            Modifier = modifier,
            Tier = tier,
            Tags = tags,
            Augmented = Range.IsMatch(line),
            RollRange = Roll(line),
            Kind = kind,
        };

    // The tier's roll fork out of the raw line ("+55(48-55) to maximum Life" gives "48–55"):
    // the lowest low and the highest high of every bracketed pair of numbers. The word
    // markers ((augmented), (fractured)) hold no numbers and are not matched.
    private static string? Roll(string line)
    {
        var matches = Regex.Matches(line, @"\(\s*(?<low>\d[\d.,]*)\s*-\s*(?<high>\d[\d.,]*)\s*\)");
        if (matches.Count == 0)
            return null;
        double low = double.MaxValue, high = double.MinValue;
        foreach (Match match in matches)
        {
            var a = double.Parse(match.Groups["low"].Value.Replace(",", ""), CultureInfo.InvariantCulture);
            var b = double.Parse(match.Groups["high"].Value.Replace(",", ""), CultureInfo.InvariantCulture);
            if (a < low)
                low = a;
            if (b > high)
                high = b;
        }
        return low.ToString("0.##", CultureInfo.InvariantCulture) + "–" + high.ToString("0.##", CultureInfo.InvariantCulture);
    }

    // The tags of a header line, after the dash: "— Damage, Physical, Attack".
    private static IReadOnlyList<string> Tags(string header)
    {
        var dash = header.IndexOf('—');
        var start = dash >= 0 ? dash + 1 : -1;
        if (start < 0)
        {
            var plain = header.IndexOf(" - ", StringComparison.Ordinal);
            start = plain >= 0 ? plain + 3 : -1;
        }
        if (start < 0)
            return [];
        return header[start..].Trim(' ', '{', '}')
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    private static bool Flag(string line, Building read)
    {
        switch (line)
        {
            case "Corrupted":
                read.Corrupted = true;
                return true;
            case "Unidentified":
                read.Unidentified = true;
                return true;
            case "Fractured Item":
                read.Fractured = true;
                return true;
            case "Mirrored":
            case "Unmodifiable":
                return true;
            default:
                return false;
        }
    }

    private static ItemRarity? Rarity(string text) => text.Trim() switch
    {
        "Normal" => ItemRarity.Normal,
        "Magic" => ItemRarity.Magic,
        "Rare" => ItemRarity.Rare,
        "Unique" => ItemRarity.Unique,
        "Gem" => ItemRarity.Gem,
        "Currency" => ItemRarity.Currency,
        _ => null,
    };

    private static string After(string line, string label) => line[(label.Length + 1)..].Trim();

    private static double First(string value)
    {
        var match = Regex.Match(value, @"\d");
        return match.Success ? Number(value[match.Index..]) ?? 0 : 0;
    }

    private static double? Number(string value) => Leading(value.Trim());

    // The number a text starts with, commas aside; null when it starts with none. A range's
    // second number ("381-705") is left where it is: only the first is taken.
    private static double? Leading(string text)
    {
        var digits = Regex.Match(text, @"^[+-]?[\d.,]+");
        if (!digits.Success || !double.TryParse(digits.Value.Replace(",", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
            return null;
        return parsed;
    }

    [GeneratedRegex(@"\(\s*[+\-]?\d[\d.,]*\s*[-–]\s*[+\-]?\d[\d.,]*\s*\)")]
    private static partial Regex StatRange();
}
