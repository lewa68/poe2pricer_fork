using Poe2Pricer.Core.Market;
using Poe2Pricer.Core.PriceCheck;

namespace Poe2Pricer.Core.Fork;

// One unique of a base, as the picker of a closed (unidentified) unique shows it: Shown is the
// name in the language the game runs in, English the name the trade site asks for, Icon the
// poe.ninja art of the unique.
public sealed record UnidentifiedUnique(string Shown, string English, string Icon);

// The uniques a closed unique of a base can be: poe.ninja's list of the base's uniques with
// their art - what the picker's grid is made of. Empty when the book is not there or knows
// nothing about the base: the trade itself is asked for the base's uniques then, and the
// picker is built out of the answer's listings.
public static class NinjaUniques
{
    // The language is the game client's: the picker shows the names as the client does; the
    // query asks for the English ones.
    public static IReadOnlyList<UnidentifiedUnique> Of(PriceBook? book, ClipboardItem item, string language = GameLanguage.English) =>
        book is null
            ? []
            : [.. book.UniquesOf(item.BaseType).Select(unique => new UnidentifiedUnique(GameNames.In(language, unique.Name), unique.Name, unique.Icon))];
}
