using System.Net;
using System.Net.Http;
using System.Text;
using Poe2Pricer.Core;
using Poe2Pricer.Core.PriceCheck;

namespace Poe2Pricer.Check;

// The fork's client of the trade site (PriceCheckClient): what it asks for, what it makes of
// the answers, and what it keeps. The site is replaced by a handler with fixed answers.
public static class PriceCheckClientChecks
{
    private const string Static = """
        {"result":[{"id":"Currency","label":"Currency","entries":[{"id":"divine","text":"Divine Orb"},{"id":"chaos","text":"Chaos Orb"}]}]}
        """;

    private const string Searched = """
        {"id":"abc123","complexity":3,"total":42,"result":["l1","l2"]}
        """;

    private const string Fetched = """
        {"result":[{"id":"l1","item":{"name":"Doom Bolt","typeLine":"Leatherbound Armour","rarity":"Rare","ilvl":81,"requirements":[{"name":"Level","values":[["51",0]]},{"name":"Dexterity","values":[["82",0]]}],"properties":[{"name":"Quality","values":[["+20%",1]]}],"implicitMods":["+8% to all Elemental Resistances"],"explicitMods":[{"description":"262% increased [Evasion|Evasion] Rating","domain":"explicit","hash":"stat.explicit.stat_124859000","mods":[]},"+5% to maximum Mana"]},"listing":{"indexed":"2026-12-18T15:26:45Z","price":{"type":"~price","amount":12,"currency":"divine"},"account":{"name":"seller","lastCharacterName":"Char","online":{"status":"online"}},"whisper":"@seller Hi, I would like to buy your Doom Bolt"}},{"id":"l2","item":{"typeLine":"Gold Ring","ilvl":79},"listing":{"price":{"amount":340,"currency":"chaos"},"account":{"name":"other"}}}]}
        """;

    [Fact]
    public static void ASearchGivesItsTotalItsIdAndTheListings()
    {
        var site = new Site(request => (request.Method.Method, request.RequestUri!.AbsolutePath) switch
        {
            ("POST", "/api/trade2/search/poe2/Standard") => Searched,
            ("GET", "/api/trade2/fetch/l1,l2") => Fetched,
            ("GET", "/api/trade2/data/static") => Static,
            _ => null,
        });
        ForkFolder.With(() =>
        {
            using var client = new PriceCheckClient(spacing: TimeSpan.Zero, handler: site);
            var found = client.SearchAsync("Standard", new PriceQuery("{\"query\":{}}")).GetAwaiter().GetResult();
            That.Equal(42, found.Total, "how many listings match");
            That.Equal("abc123", found.SearchId, "the id of the search, for the trade site's page");
            That.Null(found.Problem, "nothing is the matter");
            That.Equal(2, found.Listings.Count, "the listings fetched");
            var first = found.Listings[0];
            That.Equal("Doom Bolt", first.Name);
            That.Equal("Leatherbound Armour", first.Type);
            That.Equal("12 Divine Orb", first.Price, "the price in the currency's name");
            That.Equal("seller", first.Seller);
            That.Equal("Char", first.Character);
            That.True(first.Online, "the seller is in the game");
            That.Equal("@seller Hi, I would like to buy your Doom Bolt", first.Whisper, "the message the site wrote");
            That.Equal(81, first.ItemLevel, "the item level of the listed copy");
            That.Equal(20, first.Quality, "the quality of the listed copy");
            That.True(first.ListedAt is not null, "when the listing went up");
            That.Equal(1, first.Implicits.Count, "the implicit lines for the hover frame");
            That.Equal("+8% to all Elemental Resistances", first.Implicits[0], "the implicit lines for the hover frame");
            That.Equal("262% increased Evasion Rating", first.Explicits[0], "the object's description with the wiki markup stripped");
            That.Equal("+5% to maximum Mana", first.Explicits[1], "the plain string line stands too");
            That.Equal("Rare", first.Rarity, "the rarity for the hover frame");
            var second = found.Listings[1];
            That.Equal("", second.Name, "a normal item has no name");
            That.Equal("340 Chaos Orb", second.Price);
            That.False(second.Online, "no word of being online");
            That.Null(second.Whisper, "no message written");
            That.Equal(79, second.ItemLevel);
            That.Equal(0, second.Quality, "no property said, no quality");
            That.True(second.ListedAt is null, "no word of when it went up");
        });
        List<(string, string)> wanted = [("POST", "/api/trade2/search/poe2/Standard"), ("GET", "/api/trade2/data/static"), ("GET", "/api/trade2/fetch/l1,l2?query=abc123&realm=poe2")];
        That.Equal(wanted.Select(x => x), site.Asked.Select(x => (x.Method, x.Place)), "what was asked, in that order: the search, the currency names, the listings");
    }

    [Fact]
    public static void WhatTheSiteRefusesIsTheAnswersProblem()
    {
        ForkFolder.With(() =>
        {
            using var client = new PriceCheckClient(handler: new Site(_ => null), spacing: TimeSpan.Zero);
            var found = client.SearchAsync("Standard", new PriceQuery("{}")).GetAwaiter().GetResult();
            That.Equal("HTTP 404", found.Problem, "said in the answer, not thrown");
            That.Equal(0, found.Listings.Count);
        });
    }

    [Fact]
    public static void TooManyRequestsIsAskedOnceMoreAfterTheSitesPause()
    {
        var site = new Site(request => request.RequestUri!.AbsolutePath switch
        {
            "/api/trade2/search/poe2/Standard" => Searched,
            "/api/trade2/data/static" => Static,
            "/api/trade2/fetch/l1,l2" => Fetched,
            _ => null,
        })
        { RefusedFirst = 1 };
        ForkFolder.With(() =>
        {
            using var client = new PriceCheckClient(spacing: TimeSpan.Zero, handler: site);
            var found = client.SearchAsync("Standard", new PriceQuery("{}")).GetAwaiter().GetResult();
            That.Null(found.Problem, "the refusal was followed by the pause the site named, and the answer came");
            That.Equal(42, found.Total);
        });
        That.Equal(4, site.Asked.Count, "three questions, the first asked twice");
    }

    [Fact]
    public static void TheCurrencyNamesAreReadFromTheStaticData()
    {
        var names = PriceCheckClient.CurrencyNames(Static);
        That.Equal("Divine Orb", names["divine"]);
        That.Equal("Chaos Orb", names["chaos"]);
        That.Equal(0, PriceCheckClient.CurrencyNames("""{"result":[{"id":"Runes","entries":[{"id":"x","text":"X"}]}]}""").Count, "only the group Currency counts");
    }

    [Fact]
    public static void TheStatTextsAreKeptForADay()
    {
        const string stats = """
            {"result":[{"id":"pseudo","label":"Pseudo","entries":[{"id":"pseudo.pseudo_total_life","text":"+# total maximum Life","type":"pseudo"}]}]}
            """;
        ForkFolder.With(() =>
        {
            var site = new Site(request => request.RequestUri!.AbsolutePath == "/api/trade2/data/stats" ? stats : null);
            using (var client = new PriceCheckClient(spacing: TimeSpan.Zero, handler: site))
            {
                var texts = client.StatsAsync().GetAwaiter().GetResult();
                That.Equal("+# total maximum Life", texts.OfType("pseudo").Single().Text);
            }
            That.Equal(1, site.Asked.Count, "asked for once");
            That.True(File.Exists(Path.Combine(Settings.Folder, "trade", "stats.json")), "the answer is kept under the program's folder");

            // The next start reads the kept copy; when the site is down, that copy serves.
            var down = new Site(_ => null);
            using var again = new PriceCheckClient(spacing: TimeSpan.Zero, handler: down);
            That.Equal("pseudo.pseudo_total_life", again.StatsAsync().GetAwaiter().GetResult().All.Single().Id);
            That.Equal(0, down.Asked.Count, "nothing asked: the copy is younger than a day");
        });
    }

    // The trade site, with fixed answers; what has none is refused with 404.
    private sealed class Site(Func<HttpRequestMessage, string?> answer) : HttpMessageHandler
    {
        public List<(string Method, string Place)> Asked { get; } = [];

        // How many questions are refused with "too many requests" first.
        public int RefusedFirst { get; init; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Asked.Add((request.Method.Method, request.RequestUri!.PathAndQuery));
            if (RefusedFirst > 0 && Asked.Count <= RefusedFirst)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.TooManyRequests)
                {
                    Content = new StringContent(""),
                    Headers = { RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.Zero) },
                });
            }
            var body = answer(request);
            return Task.FromResult(body is null
                ? new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent("") }
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }
    }
}
