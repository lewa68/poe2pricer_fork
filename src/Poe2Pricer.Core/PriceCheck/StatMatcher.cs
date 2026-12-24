using System.Globalization;
using System.Text.RegularExpressions;

namespace Poe2Pricer.Core.PriceCheck;

// A modifier line's meeting with a stat of the trade site's list: the stat's id and group, and
// the line's numbers, from left to right.
public sealed record StatMatch(string Id, string Type, IReadOnlyList<double> Values);

// The meeting of the game's modifier texts with the trade site's stat texts - the port of what
// Exiled Exchange 2 matches by. The site's texts say "#" where the item shows a number
// ("# to maximum Life" against "+55 to maximum Life"), and the sign before a number is often
// the site's to give and not the item's, so the lookup key drops the signs on both sides.
public static class StatMatcher
{
    // The roll range the game prints after a value with the advanced descriptions on
    // ("+55(40-49) to maximum Life"), the numbers may be negative ("-11(-15--10)% ...").
    private static readonly Regex Range = new(@"\(\s*[+\-]?\d[\d.,]*\s*[-–]\s*[+\-]?\d[\d.,]*\s*\)", RegexOptions.Compiled);

    // The marker the game puts after a line ("36% increased Physical Damage (rune)").
    private static readonly Regex Marker = new(
        @"\s*\((?:rune|fractured|crafted|unmet|augmented|enchant|implicit|desecrated|veiled)\s*\)$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex Number = new(@"[+\-]?\d+(?:\.\d+)?", RegexOptions.Compiled);

    private static readonly Regex SignedPlaceholder = new(@"[+\-]#", RegexOptions.Compiled);

    private static readonly Regex Spaces = new(@"\s+", RegexOptions.Compiled);

    // The line as the game shows it, without the roll ranges and markers: "+55 to maximum Life".
    public static string Clean(string text)
    {
        var withoutRange = Range.Replace(text.Trim(), "");
        return Spaces.Replace(Marker.Replace(withoutRange, ""), " ").Trim();
    }

    // The line's numbers with their signs, from the cleaned text: "+55 to maximum Life" → [55].
    public static IReadOnlyList<double> Numbers(string text) =>
        Number.Matches(Clean(text).Replace(",", ""))
            .Select(match => double.Parse(match.Value, CultureInfo.InvariantCulture))
            .ToArray();

    // The key both sides of a meeting are looked up by: the numbers and the signs before them
    // dropped, the spaces made one. "# to maximum Life" and "+55 to maximum Life" → the same.
    public static string Key(string text)
    {
        var withoutCommas = Clean(text).Replace(",", "");
        var squeezed = Spaces.Replace(Number.Replace(SignedPlaceholder.Replace(withoutCommas, "#"), "#"), " ").Trim();
        return CopyTail.Replace(squeezed, "").TrimEnd();
    }

    // The tail the site marks a stat's copies with: the local copy of a weapon's or armour's
    // stat ("#% increased Attack Speed (Local)") and the copies scoped to what the line
    // belongs to ("#% increased Duration (Flask)") say what the plain one says, and the
    // game's line never shows the tail - the donor strips it off the site's reference texts
    // the same way. The copies hear the key of one line and go into the search together: one
    // of them is what the item has, and asking for the global id alone finds nothing on the
    // very weapons the line came from.
    private static readonly Regex CopyTail = new(@"\s*\([A-Za-z /]{1,40}\)$", RegexOptions.Compiled);

    // Which stats of the wanted groups the line meets, matched by key. An empty answer: the
    // trade site does not know the line. When the exact key meets nothing, a second pass
    // compares the relaxed keys, where a trailing "s" is dropped ("Has 2 Charm Slots" meets
    // the site's "Has # Charm Slot").
    public static IReadOnlyList<StatMatch> Match(TradeStats stats, string modText, IReadOnlyCollection<string> types)
    {
        var key = Key(modText);
        var values = Numbers(modText);
        var found = stats.All
            .Where(stat => types.Contains(stat.Type) && Key(stat.Text) == key)
            .Select(stat => new StatMatch(stat.Id, stat.Type, values))
            .ToList();
        if (found.Count > 0)
            return found;
        var relaxed = RelaxedKey(modText);
        return stats.All
            .Where(stat => types.Contains(stat.Type) && RelaxedKey(stat.Text) == relaxed)
            .Select(stat => new StatMatch(stat.Id, stat.Type, values))
            .ToList();
    }

    // The exact key with a trailing "s" dropped from every word: the game's plural meets the
    // site's singular. Both sides are squeezed the same way, so nothing false matches that
    // would not match exactly either.
    public static string RelaxedKey(string text) =>
        string.Join(" ", Key(text).Split(' ')
            .Select(word => word.Length > 3 && word.EndsWith("s", StringComparison.Ordinal) ? word[..^1] : word));
}
