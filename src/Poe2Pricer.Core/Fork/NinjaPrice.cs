using Poe2Pricer.Core.Market;
using Poe2Pricer.Core.PriceCheck;

namespace Poe2Pricer.Core.Fork;

// What poe.ninja prices for the price check: everything that is not equipment, not a jewel
// and not unique. The equipment (weapons, armour, jewellery, talismans) and the jewels are
// the trade search's own, where rolls, sockets and implicits tell one from another; the
// book has one price for the rest - the stackable currency, the gems, the runes, the omens.
// A unique (a flask, a charm, a tablet, a relic) stays with the trade as well: the book's
// figure for it is a rough guide at best, and what one is listed at is the trade's to say.
// An item the book has no price for (a rolled waystone or tablet, a cut skill gem) is left
// to the trade too: null tells the price check to ask the site as before.
public static class NinjaPrice
{
    // The language is the game client's: the book knows the names of the language it runs in.
    public static string? Of(PriceBook? book, ClipboardItem item, string language = GameLanguage.English)
    {
        if (book is null || item.Rarity == ItemRarity.Unique || IsEquipmentOrJewel(item.ItemClass))
            return null;
        // The base type is asked: a rare or magic item's name is the roll's (never in the
        // book), and an unidentified unique has no name.
        return book.Match(item.BaseType, language) is { } found ? found.Price.TextIn("ex") : null;
    }

    // Equipment and jewels are not priced by the book: StatRules' trade categories armour.*,
    // weapon.* (talismans and fishing rods among them), accessory.* and jewel.
    public static bool IsEquipmentOrJewel(string itemClass) =>
        StatRules.CategoryOf(itemClass) is { } category
        && (category == "jewel"
            || category.StartsWith("weapon.", StringComparison.Ordinal)
            || category.StartsWith("armour.", StringComparison.Ordinal)
            || category.StartsWith("accessory.", StringComparison.Ordinal));
}
