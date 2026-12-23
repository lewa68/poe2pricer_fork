using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Text.Json.Nodes;
using Poe2Pricer.Core.Market;

namespace Poe2Pricer.Core.PriceCheck;

// One listing of a search: what the price check window shows and what a whisper needs.
public sealed record PriceListing(
    string Id,
    // The rare item's name; empty for a normal item.
    string Name,
    // The base type.
    string Type,
    // The price asked; null: no price given.
    decimal? Amount,
    // The price's currency by its name ("Divine Orb"); null: unknown or no price.
    string? Currency,
    // The account; the character the listing is in.
    string? Seller,
    string? Character,
    bool Online,
    // The message the site wrote for the listing, ready for the game's chat; null: none.
    string? Whisper,
    // The item level, the quality of the listed copy and when it was listed; null when the
    // site said nothing (the time it cannot read).
    int ItemLevel = 0,
    int Quality = 0,
    DateTime? ListedAt = null,
    // The item itself, as the fetch gave it: the rarity and the mod lines for the hover frame.
    string Rarity = "",
    IReadOnlyList<string>? Implicits = null,
    IReadOnlyList<string>? Explicits = null,
    IReadOnlyList<string>? Properties = null,
    IReadOnlyList<string>? Requirements = null,
    string Icon = "")
{
    public string Price => Amount is { } amount ? amount.ToString("0.##", CultureInfo.CurrentCulture) + " " + Currency : "";
}

// The answer to a search: how many listings match, the first ones fetched, and the id of the
// search - the trade site opens the same search by it.
public sealed record PriceSearch(int Total, IReadOnlyList<PriceListing> Listings, string SearchId, string? Problem = null)
{
    public static PriceSearch Refused(string problem) => new(0, [], "", problem);
}

// The fork's questions to the trade site for the price check (FORK.md): the stat texts, the
// currency names, a search and its listings. A client of the fork's own: the upstream's
// TradeClient answers the waystone and tablet questions and keeps its own limits.
public sealed class PriceCheckClient : IDisposable
{
    public const string Host = TradeClient.Host;

    public static readonly TimeSpan Kept = TimeSpan.FromDays(1);

    public const int Listings = 10;

    // The site counts its limits over some seconds: the two questions of one price check (the
    // search and the fetch) stand this far apart. The 429 answer names its own pause and the
    // question is asked again after it - the spacing is for the quiet times, not the limit.
    public static readonly TimeSpan Spacing = TimeSpan.FromMilliseconds(400);

    // How long a pause the site names (Retry-After) is taken at most.
    public static readonly TimeSpan LongestPause = TimeSpan.FromSeconds(20);

    private const string TradeFolder = "trade";

    private readonly HttpClient client;
    private readonly Action<string> log;
    private readonly TimeProvider clock;
    private readonly TimeSpan spacing;
    private readonly SemaphoreSlim gate = new(1);
    private readonly object sync = new();
    private DateTimeOffset last = DateTimeOffset.MinValue;
    private Task<TradeStats>? stats;
    private Task<IReadOnlyDictionary<string, string>>? currencies;

    public PriceCheckClient(Action<string>? log = null, HttpMessageHandler? handler = null, TimeProvider? clock = null, TimeSpan? spacing = null)
    {
        this.log = log ?? (_ => { });
        this.clock = clock ?? TimeProvider.System;
        this.spacing = spacing ?? Spacing;
        client = new HttpClient(handler ?? Connecting.Handler()) { BaseAddress = new Uri(Host), Timeout = Tuning.Control.RequestTimeout };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(AppInfo.UserAgent);
        client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
    }

    // The trade site's stat texts, against which the item's modifiers are matched.
    public Task<TradeStats> StatsAsync(CancellationToken token = default) =>
        Held(ref stats, "stats.json", "/api/trade2/data/stats", TradeStats.FromApi, token);

    // The site's currency ids by their names ("divine" -> "Divine Orb").
    public Task<IReadOnlyDictionary<string, string>> CurrenciesAsync(CancellationToken token = default) =>
        Held(ref currencies, "static.json", "/api/trade2/data/static", CurrencyNames, token);

    // Searches - the request document is StatRules.Query's - and fetches the first listings.
    // What goes wrong is the answer's Problem, not an exception.
    public async Task<PriceSearch> SearchAsync(string league, PriceQuery query, CancellationToken token = default)
    {
        try
        {
            var searched = JsonNode.Parse(await AskAsync(HttpMethod.Post, $"/api/trade2/search/poe2/{Uri.EscapeDataString(league)}", query.Json, token).ConfigureAwait(false)) as JsonObject
                ?? throw new InvalidDataException("empty search answer");
            var id = searched["id"]?.GetValue<string>() ?? "";
            var total = searched["total"]?.GetValue<int>() ?? 0;
            var ids = searched["result"]?.AsArray().OfType<JsonNode>().Select(n => n.GetValue<string>()).Take(Listings).ToArray() ?? [];
            if (ids.Length == 0)
                return new PriceSearch(total, [], id);
            var names = await CurrenciesAsync(token).ConfigureAwait(false);
            var fetched = JsonNode.Parse(await AskAsync(HttpMethod.Get, $"/api/trade2/fetch/{string.Join(",", ids)}?query={Uri.EscapeDataString(id)}&realm=poe2", null, token).ConfigureAwait(false)) as JsonObject
                ?? throw new InvalidDataException("empty fetch answer");
            var found = new List<PriceListing>();
            foreach (var node in fetched["result"]?.AsArray() ?? [])
            {
                if (Read(node as JsonObject, names) is { } listing)
                    found.Add(listing);
            }
            return new PriceSearch(total, found, id);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or InvalidDataException or InvalidOperationException)
        {
            log($"price check: the search did not answer ({Why(e)})");
            return PriceSearch.Refused(Why(e));
        }
    }

    // One entry of the fetch answer.
    internal static PriceListing? Read(JsonObject? entry, IReadOnlyDictionary<string, string> currencies)
    {        var item = entry?["item"] as JsonObject;
        var listing = entry?["listing"] as JsonObject;
        if (entry is null || item is null || listing is null)
            return null;
        var price = listing["price"] as JsonObject;
        var currency = price?["currency"]?.GetValue<string>();
        var account = listing["account"] as JsonObject;
        return new PriceListing(
            entry["id"]?.GetValue<string>() ?? "",
            item["name"]?.GetValue<string>() ?? "",
            item["typeLine"]?.GetValue<string>() ?? "",
            price?["amount"]?.GetValue<decimal>(),
            currency is null ? null : currencies.GetValueOrDefault(currency, currency),
            account?["name"]?.GetValue<string>(),
            account?["lastCharacterName"]?.GetValue<string>(),
            account?["online"]?["status"]?.GetValue<string>() is "online",
            listing["whisper"]?.GetValue<string>(),
            ItemLevel: item["ilvl"] is System.Text.Json.Nodes.JsonValue value && value.TryGetValue(out int ilvl) ? ilvl : 0,
            Quality: Quality(item["properties"] as JsonArray),
            ListedAt: listing["indexed"]?.GetValue<string>() is { Length: > 0 } indexed &&
                DateTime.TryParse(indexed, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var at) ? at : null,
            Rarity: item["rarity"]?.GetValue<string>() ?? "",
            Implicits: Lines(item["implicitMods"] as JsonArray),
            Explicits: Lines(item["explicitMods"] as JsonArray),
            Properties: Named(item["properties"] as JsonArray),
            Requirements: Named(item["requirements"] as JsonArray, "Requires"),
            Icon: item["icon"]?.GetValue<string>() ?? "");
    }

    // The named entries of the fetch's item (properties, requirements) as "Name: values"
    // lines; the requirements go out as one "Requires: Level 51, Dexterity 82" line.
    private static IReadOnlyList<string> Named(JsonArray? entries, string? prefix = null)
    {
        var lines = new List<string>();
        foreach (var node in entries ?? [])
        {
            if (node is not System.Text.Json.Nodes.JsonObject entry)
                continue;
            var name = entry["name"]?.GetValue<string>() ?? "";
            var text = string.Join(", ", (entry["values"] as System.Text.Json.Nodes.JsonArray ?? [])
                .OfType<System.Text.Json.Nodes.JsonArray>()
                .Select(pair => (pair as System.Text.Json.Nodes.JsonArray)?[0]?.GetValue<string>() ?? ""));
            lines.Add(prefix is null ? $"{name}: {text}" : text.Length > 0 ? $"{name} {text}" : name);
        }
        if (prefix is not null && lines.Count > 0)
            lines.Insert(0, prefix + ": " + string.Join(", ", lines));
        return lines;
    }

    // The mod lines of the fetch's item: the trade sends them as plain strings or as objects
    // with a description ("262% increased [Evasion|Evasion] Rating" — the wiki markup is
    // stripped to the word it wraps).
    private static IReadOnlyList<string> Lines(JsonArray? mods) =>
        (mods ?? []).Select(node => node switch
        {
            System.Text.Json.Nodes.JsonValue value when value.TryGetValue(out string? line) => Wiki(line),
            System.Text.Json.Nodes.JsonObject object_ => Wiki(object_["description"]?.GetValue<string>() ?? object_["name"]?.GetValue<string>() ?? ""),
            _ => "",
        }).Where(line => line.Length > 0).ToArray();

    private static readonly Regex WikiMarkup = new(@"\[(?<keep>[^\[\]|]*)(?:\|[^\[\]]*)?\]", RegexOptions.Compiled);

    private static string Wiki(string line) => WikiMarkup.Replace(line, "$1");

    // The quality of the listed copy, out of the item's properties: "Quality" with "+20%".
    private static int Quality(JsonArray? properties)
    {
        foreach (var node in properties ?? [])
        {
            if (node is not JsonObject property || property["name"]?.GetValue<string>() is not { } name ||
                !name.StartsWith("Quality", StringComparison.Ordinal) ||
                property["values"] is not JsonArray values || values.Count == 0 ||
                values[0] is not JsonArray pair || pair.Count == 0 ||
                pair[0]?.GetValue<string>() is not { } text)
                continue;
            var digits = new string(text.TakeWhile(character => char.IsDigit(character) || character is '.' or '-' or '+').ToArray());
            if (double.TryParse(digits, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
                return (int)parsed;
        }
        return 0;
    }

    // A document of the site kept in a file under Settings.Folder/trade for a day: a younger
    // file is read; else the site is asked, and what it says is kept. When the site does not
    // answer, the old file serves; is there none, the failure stands. Asked for once at a
    // time; a task that failed is replaced by a new attempt.
    private Task<T> Held<T>(ref Task<T>? held, string file, string path, Func<string, T> parse, CancellationToken token)
    {
        lock (sync)
        {
            if (held is null || held.IsFaulted || held.IsCanceled)
                held = KeptAsync(Path.Combine(Settings.Folder, TradeFolder, file), path, parse, token);
            return held;
        }
    }

    private async Task<T> KeptAsync<T>(string full, string path, Func<string, T> parse, CancellationToken token)
    {
        string? text = await Young(full).ConfigureAwait(false);
        if (text is null)
        {
            try
            {
                text = await AskAsync(HttpMethod.Get, path, null, token).ConfigureAwait(false);
                Keep(full, text);
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
            {
                log($"price check: {path} did not answer ({Why(e)}); {(File.Exists(full) ? "the kept copy serves" : "nothing was kept yet")}");
                if (!File.Exists(full))
                    throw;
                text = await File.ReadAllTextAsync(full).ConfigureAwait(false);
            }
        }
        return parse(text);
    }

    private async Task<string?> Young(string full)
    {
        try
        {
            if (!File.Exists(full) || File.GetLastWriteTimeUtc(full) < clock.GetUtcNow().UtcDateTime - Kept)
                return null;
            return await File.ReadAllTextAsync(full).ConfigureAwait(false);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static void Keep(string full, string text)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllText(full, text);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Kept only for the next start; the answer is in hand.
        }
    }

    // The currency ids by name, out of /api/trade2/data/static: the group "Currency".
    public static IReadOnlyDictionary<string, string> CurrencyNames(string json)
    {
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        if (JsonNode.Parse(json) is JsonObject root && root["result"] is JsonArray groups)
        {
            foreach (var group in groups.OfType<JsonObject>())
            {
                if (group["id"]?.GetValue<string>() != "Currency" || group["entries"] is not JsonArray entries)
                    continue;
                foreach (var entry in entries.OfType<JsonObject>())
                {
                    if (entry["id"]?.GetValue<string>() is { } id && entry["text"]?.GetValue<string>() is { } text)
                        names[id] = text;
                }
            }
        }
        return names;
    }

    // One question, with the site's limits in mind: questions stand spacing apart; an answer
    // "too many requests" is followed by the site's own pause and asked once more.
    private async Task<string> AskAsync(HttpMethod method, string path, string? body, CancellationToken token)
    {
        await gate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            for (var attempt = 0; ; attempt++)
            {
                var wait = last + spacing - clock.GetUtcNow();
                if (wait > TimeSpan.Zero)
                    await Task.Delay(wait, clock, token).ConfigureAwait(false);
                last = clock.GetUtcNow();
                using var request = new HttpRequestMessage(method, path);
                if (body is not null)
                    request.Content = new StringContent(body, Encoding.UTF8, "application/json");
                using var answer = await client.SendAsync(request, token).ConfigureAwait(false);
                if (answer.StatusCode == HttpStatusCode.TooManyRequests)
                {
                    if (attempt > 0)
                        throw new HttpRequestException("too many requests", null, answer.StatusCode);
                    var pause = answer.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(2);
                    await Task.Delay(pause < LongestPause ? pause : LongestPause, clock, token).ConfigureAwait(false);
                    continue;
                }
                answer.EnsureSuccessStatusCode();
                return await answer.Content.ReadAsStringAsync(token).ConfigureAwait(false);
            }
        }
        finally
        {
            gate.Release();
        }
    }

    private static string Why(Exception e) => e switch
    {
        HttpRequestException { StatusCode: { } code } => "HTTP " + (int)code,
        HttpRequestException => "no connection",
        TaskCanceledException => "timeout",
        JsonException or InvalidDataException => "no JSON",
        _ => e.Message,
    };

    public void Dispose()
    {
        client.Dispose();
        gate.Dispose();
    }
}
