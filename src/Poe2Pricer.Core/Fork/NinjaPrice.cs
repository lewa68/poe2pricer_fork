using Poe2Pricer.Core.Market;
using Poe2Pricer.Core.PriceCheck;

namespace Poe2Pricer.Core.Fork;

// What poe.ninja prices for the price check: everything that is not equipment and not a
// jewel. The equipment (weapons, armour, jewellery, talismans) and the jewels are the trade
// search's own, where rolls, sockets and implicits tell one from another; the book has one
// price for the rest - the stackable currency, the gems, the unique flasks, charms,
// tablets and relics. An item the book has no price for (a rolled waystone or tablet, a cut
// skill gem) is left to the trade: null tells the price check to ask the site as before.
public static class NinjaPrice
{
    // The language is the game client's: the book knows the names of the language it runs in.
    public static string? Of(PriceBook? book, ClipboardItem item, string language = GameLanguage.English)
    {
        if (book is null || IsEquipmentOrJewel(item.ItemClass))
            return null;
        // A unique is listed under its own name; a rare or magic item's name is the roll's
        // (never in the book), its base type is asked. An unidentified unique has no name,
        // and the book names a precursor tablet by its base.
        if (item.Rarity == ItemRarity.Unique && item.Name is { Length: > 0 } name && book.Match(name, language) is { } unique)
            return unique.Price.TextIn("ex");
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
