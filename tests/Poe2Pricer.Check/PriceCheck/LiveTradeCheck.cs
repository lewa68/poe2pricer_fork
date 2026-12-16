using Poe2Pricer.Core.PriceCheck;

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
}
