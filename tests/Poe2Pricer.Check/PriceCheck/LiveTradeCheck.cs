using Poe2Pricer.Core.PriceCheck;
using System.Text.Json;

namespace Poe2Pricer.Check;

// The trade site itself, asked by hand only: FORK_LIVE=<league> runs a search for a ring made
// by hand and prints the request and the answer's head. Without the variable nothing happens,
// so the workflows ask nothing.
public static class LiveTradeCheck
{
    [Fact]
    public static void TheSiteAnswersASearch()
    {
        if (Environment.GetEnvironmentVariable("FORK_LIVE") is not { Length: > 0 } league)
            return;
        ForkFolder.With(() =>
        {
            var item = SampleRing.Make();
            using var client = new PriceCheckClient(Console.WriteLine);
            var stats = client.StatsAsync().GetAwaiter().GetResult();
            var rows = StatRules.Rows(item, stats, 10);
            foreach (var row in rows)
                Console.WriteLine($"row  {row.Type,-9} {(row.Selected ? "on " : "off")} {(row.Hidden ? "hidden " : "       ")} {row.Source,-9} [{row.Min:0.##}..{row.Max:0.##}]  {row.Text}  {string.Join("|", row.Ids)}");
            var query = StatRules.Query(item, rows);
            Console.WriteLine("query " + query.Json);
            var found = client.SearchAsync(league, query).GetAwaiter().GetResult();
            Console.WriteLine($"answer total={found.Total} id={found.SearchId} problem={found.Problem}");
            foreach (var listing in found.Listings)
                Console.WriteLine($"listing {listing.Price} | {listing.Whom()} | {listing.Name} {listing.Type} | {listing.Whisper}");
            That.Null(found.Problem, "the site answered");
            That.True(found.Total > 0, "listings match");
            That.True(found.Listings.Count > 0, "the first ones were fetched");
        });
    }

    private static string Whom(this PriceListing listing) => string.Join("/", new[] { listing.Character, listing.Seller, listing.Online ? "online" : "offline" }.Where(part => part is { Length: > 0 }));

    // The stackable currency: the family asked as a whole first (by its category - the
    // augments, the runes and the soul cores the league has), then the exact name - the
    // name a real listing itself carries, the form the fork's rule asks for. The omens the
    // family once held are gone from the game; the rule stays general for the day they or
    // their kin return.
    [Fact]
    public static void TheSiteAnswersACurrencySearch()
    {
        if (Environment.GetEnvironmentVariable("FORK_LIVE") is not { Length: > 0 } league)
            return;
        ForkFolder.With(() =>
        {
            using var client = new PriceCheckClient(Console.WriteLine);
            var family = new PriceQuery("""
                {"query":{"status":{"option":"securable"},"filters":{"type_filters":{"filters":{"category":{"option":"currency.socketable"}}}}},"sort":{"price":"asc"}}
                """);
            var all = client.SearchAsync(league, family).GetAwaiter().GetResult();
            Console.WriteLine($"the augment family total={all.Total} problem={all.Problem}");
            That.Null(all.Problem, "the site answered the family search");
            That.True(all.Total > 0, "the augments are listed");
            var listed = That.NotNull(all.Listings.FirstOrDefault(listing => listing.Name is { Length: > 0 } || listing.Type is { Length: > 0 }), "a listed augment with a name");
            var name = listed.Name is { Length: > 0 } n ? n : listed.Type;
            Console.WriteLine("the listed augment: " + name);
            var exact = new PriceQuery($"{{\"query\":{{\"status\":{{\"option\":\"securable\"}},\"type\":{JsonSerializer.Serialize(name)}}},\"sort\":{{\"price\":\"asc\"}}}}");
            var found = client.SearchAsync(league, exact).GetAwaiter().GetResult();
            Console.WriteLine($"the exact name total={found.Total} problem={found.Problem}");
            That.Null(found.Problem, "the site answered the exact-name search");
            That.True(found.Total > 0, "the named augment is listed");
        });
    }

    // The unidentified unique's two questions: every unique of the base first, then the
    // picked one unidentified - picked by the name a real listing itself carries.
    [Fact]
    public static void TheSiteAnswersAnUnidentifiedUniqueSearch()
    {
        if (Environment.GetEnvironmentVariable("FORK_LIVE") is not { Length: > 0 } league)
            return;
        ForkFolder.With(() =>
        {
            var unid = SampleRing.Make() with { Rarity = ItemRarity.Unique, Name = null, Unidentified = true };
            using var client = new PriceCheckClient(Console.WriteLine);
            var all = client.SearchAsync(league, StatRules.Query(unid, [])).GetAwaiter().GetResult();
            Console.WriteLine($"all uniques of the base total={all.Total} problem={all.Problem}");
            That.Null(all.Problem, "the site answered the base's unique search");
            var name = That.NotNull(all.Listings.FirstOrDefault(listing => listing.Name is { Length: > 0 }), "a listed unique with a name").Name;
            Console.WriteLine("the listed unique: " + name);
            var picked = client.SearchAsync(league, StatRules.Query(unid, [], new PriceOptions { Pick = name })).GetAwaiter().GetResult();
            Console.WriteLine($"the picked one unidentified total={picked.Total} problem={picked.Problem}");
            That.Null(picked.Problem, "the site answered the unidentified pick");
        });
    }
}
