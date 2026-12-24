using System.Text.Json.Nodes;
using Poe2Pricer.Core.Fork;
using Poe2Pricer.Core.Market;
using Poe2Pricer.Core.PriceCheck;

namespace Poe2Pricer.Check;

// The price check's poe.ninja side: everything that is not equipment, not a jewel and not
// unique is looked up in the book (and the trade is not asked when it is found), the
// equipment, the jewels, the uniques and whatever the book has no price for stay with the
// trade (null).
public static class NinjaPriceChecks
{
    private static JsonNode Json(string text) => JsonNode.Parse(text)!;

    // Ten exalted to the divine: a primary value of 0.5 is "5 ex".
    private static JsonNode Exchange(string id, string name, string primaryValue) => Json(
        "{\"core\":{\"primary\":\"divine\",\"rates\":{\"exalted\":10,\"divine\":1,\"chaos\":1}},"
        + "\"items\":[{\"id\":\"" + id + "\",\"name\":\"" + name + "\"}],"
        + "\"lines\":[{\"id\":\"" + id + "\",\"primaryValue\":" + primaryValue + "}]}");

    private static JsonNode Unique(string name, string baseType, string primaryValue) => Json(
        "{\"core\":{\"primary\":\"divine\",\"rates\":{\"exalted\":10,\"divine\":1}},"
        + "\"lines\":[{\"name\":\"" + name + "\",\"baseType\":\"" + baseType + "\",\"primaryValue\":" + primaryValue
        + ",\"listingCount\":20,\"corrupted\":false}]}");

    private static PriceBook Book()
    {
        var book = new PriceBook("Test");
        book.UseCurrencyRate(Json("""{"core":{"primary":"divine","rates":{"exalted":10,"divine":1,"chaos":1}}}"""));
        book.AddExchange(Exchange("chimes", "Ailith's Chimes", "0.5"), "LineageSupportGems");
        book.AddExchange(Exchange("core", "Soul Core of Atziri", "0.4"), "SoulCores");
        book.AddExchange(Exchange("omen", "Omen of Sinistral Eradication", "0.3"), "Ritual");
        book.AddUniques(Unique("Olroth's Resolve", "Ultimate Life Flask", "0.5"), "UniqueFlasks");
        book.AddUniques(Unique("The Last Flame", "Incense Relic", "0.5"), "UniqueSanctumRelics");
        book.AddUniques(Unique("The Grand Project", "Irradiated Tablet", "0.5"), "UniqueTablets");
        book.AddUniques(Unique("Delirium Tablet", "Delirium Tablet", "0.5"), "PrecursorTablets");
        book.AddUniques(Unique("Perandus Seal", "Gold Ring", "0.5"), "UniqueAccessories");
        book.AddUniques(Unique("Voices", "Sapphire", "0.5"), "UniqueJewels");
        return book;
    }

    // Currency and gems are the book's to price - in the language the client runs in; a cut
    // skill gem the book does not list stays with the trade, and so does every unique: the
    // book knows them, but its figure is a rough hint, not the price to list one at.
    [Fact]
    public static void EverythingNotEquipmentJewelOrUniqueIsLookedUpInTheBook()
    {
        var book = Book();
        var core = That.NotNull(ClipboardItemParser.Parse(ParserSamples.SoulCore), "the soul core");
        That.Equal("4 ex", NinjaPrice.Of(book, core), "the soul core is exchange currency");
        var omen = That.NotNull(ClipboardItemParser.Parse(ParserSamples.Omen), "the omen");
        That.Equal("3 ex", NinjaPrice.Of(book, omen), "the omen is exchange currency");

        var gem = That.NotNull(ClipboardItemParser.Parse(ParserSamples.SkillGem), "the skill gem");
        That.Equal("5 ex", NinjaPrice.Of(book, gem with { ItemClass = "Support Gems", BaseType = "Ailith's Chimes" }), "a lineage support gem is in the book");
        That.Equal("5 ex", NinjaPrice.Of(book, gem with { ItemClass = "Support Gems", BaseType = "Ailiths Glockenspiel" }, "de"), "the name is compared as the German client shows it");
        That.Null(NinjaPrice.Of(book, gem), "a cut skill gem the book does not price stays with the trade");

        var flask = SampleRing.Make() with { Rarity = ItemRarity.Unique, ItemClass = "Flasks", Name = "Olroth's Resolve", BaseType = "Ultimate Life Flask" };
        var relic = SampleRing.Make() with { Rarity = ItemRarity.Unique, ItemClass = "Sanctum Relics", Name = "The Last Flame", BaseType = "Incense Relic" };
        var tablet = SampleRing.Make() with { Rarity = ItemRarity.Unique, ItemClass = "Tablets", Name = "The Grand Project", BaseType = "Irradiated Tablet" };
        That.True(book.Match("Olroth's Resolve") is not null, "the book knows the unique flask");
        That.True(book.Match("The Last Flame") is not null, "the book knows the unique relic");
        That.True(book.Match("The Grand Project") is not null, "the book knows the unique tablet");
        That.Null(NinjaPrice.Of(book, flask), "a unique flask is left to the trade");
        That.Null(NinjaPrice.Of(book, flask with { Name = "Olroths Entschlossenheit" }, "de"), "a unique flask in German is left to the trade too");
        That.Null(NinjaPrice.Of(book, flask with { Name = "" }), "an unidentified unique flask is left to the trade");
        That.Null(NinjaPrice.Of(book, relic), "a unique relic is left to the trade");
        That.Null(NinjaPrice.Of(book, tablet), "a unique tablet is left to the trade");

        var rareTablet = That.NotNull(ClipboardItemParser.Parse(ParserSamples.CorruptTablet), "the rolled tablet");
        That.Null(NinjaPrice.Of(book, rareTablet), "a rolled tablet is not in the book: the trade is asked");
        var waystone = That.NotNull(ClipboardItemParser.Parse(ParserSamples.Waystone), "the waystone");
        That.Null(NinjaPrice.Of(book, waystone), "a rolled waystone is not in the book: the trade is asked");
    }

    // Equipment and jewels are what the trade search tells apart: even where the book knows
    // the unique, the price check leaves it to the trade.
    [Fact]
    public static void EquipmentAndJewelsStayWithTheTrade()
    {
        var book = Book();
        That.True(NinjaPrice.IsEquipmentOrJewel("Rings"), "rings are equipment");
        That.True(NinjaPrice.IsEquipmentOrJewel("Bows"), "weapons are equipment");
        That.True(NinjaPrice.IsEquipmentOrJewel("Body Armours"), "armour is equipment");
        That.True(NinjaPrice.IsEquipmentOrJewel("Talismans"), "talismans are equipment");
        That.True(NinjaPrice.IsEquipmentOrJewel("Jewels"), "jewels are jewels");
        That.False(NinjaPrice.IsEquipmentOrJewel("Flasks"), "a flask is not equipment");
        That.False(NinjaPrice.IsEquipmentOrJewel("Tablets"), "a tablet is not equipment");
        That.False(NinjaPrice.IsEquipmentOrJewel("Waystones"), "a waystone is not equipment");
        That.False(NinjaPrice.IsEquipmentOrJewel("Skill Gems"), "a gem is not equipment");
        That.False(NinjaPrice.IsEquipmentOrJewel("Omens"), "an omen is not equipment");

        var ring = SampleRing.Make() with { Rarity = ItemRarity.Unique, Name = "Perandus Seal", BaseType = "Gold Ring" };
        That.Null(NinjaPrice.Of(book, ring), "a unique ring stays with the trade though the book prices it");
        var jewel = SampleRing.Make() with { Rarity = ItemRarity.Unique, ItemClass = "Jewels", Name = "Voices", BaseType = "Sapphire" };
        That.Null(NinjaPrice.Of(book, jewel), "a unique jewel stays with the trade though the book prices it");
        var rareRing = SampleRing.Make();
        That.Null(NinjaPrice.Of(book, rareRing), "a rare ring stays with the trade");
        var core = That.NotNull(ClipboardItemParser.Parse(ParserSamples.SoulCore), "the soul core");
        That.Null(NinjaPrice.Of(null, core), "without a book the trade is asked");
    }

    // The book lists the uniques of a base with their art: what the picker of a closed unique
    // is made of. One line per unique whatever corrupted copies share the name, and a
    // Runemastered variant is a unique of its own base, not of the plain one.
    [Fact]
    public static void TheBookListsTheUniquesOfABaseForThePicker()
    {
        var book = new PriceBook("Test");
        book.UseCurrencyRate(Json("""{"core":{"primary":"divine","rates":{"exalted":10,"divine":1,"chaos":1}}}"""));
        book.AddUniques(Json(
            "{\"core\":{\"primary\":\"divine\",\"rates\":{\"exalted\":10,\"divine\":1}},"
            + "\"lines\":["
            + "{\"name\":\"Redbeak\",\"baseType\":\"Shortsword\",\"primaryValue\":0.1,\"listingCount\":5,\"corrupted\":false,\"icon\":\"https://web.poecdn.com/redbeak.png\"},"
            + "{\"name\":\"Redbeak\",\"baseType\":\"Shortsword\",\"primaryValue\":0.2,\"listingCount\":2,\"corrupted\":true,\"icon\":\"https://web.poecdn.com/redbeak.png\"},"
            + "{\"name\":\"Bluetongue\",\"baseType\":\"Shortsword\",\"primaryValue\":0.3,\"listingCount\":9,\"corrupted\":false,\"icon\":\"https://web.poecdn.com/bluetongue.png\"},"
            + "{\"name\":\"Mjolner\",\"baseType\":\"Runemastered Torment Club\",\"primaryValue\":5,\"listingCount\":9,\"corrupted\":false}"
            + "]}"), "UniqueWeapons");
        var shortsword = book.UniquesOf("Shortsword");
        That.Equal(2, shortsword.Count, "the base's uniques, one line each");
        That.Equal("Redbeak", shortsword[0].Name);
        That.Equal("https://web.poecdn.com/redbeak.png", shortsword[0].Icon, "the unique's art");
        That.Equal("Bluetongue", shortsword[1].Name);
        That.Equal(0, book.UniquesOf("Torment Club").Count, "a Runemastered variant is not a unique of the plain base");
        That.Equal(0, book.UniquesOf("Amulet").Count, "a base the book knows nothing of says so");
        That.Equal(0, NinjaUniques.Of(null, SampleRing.Make()).Count, "without a book there is nothing to pick from");

        var closed = SampleRing.Make() with { Rarity = ItemRarity.Unique, Name = null, BaseType = "Shortsword", Unidentified = true };
        var picks = NinjaUniques.Of(book, closed);
        That.Equal(2, picks.Count, "the closed unique of the base is picked between the two");
        That.Equal("Redbeak", picks[0].English, "the trade site is asked by the English name");
        That.Equal("Redbeak", picks[0].Shown, "the English client shows the English name");
    }
}
