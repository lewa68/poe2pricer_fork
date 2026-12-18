using System.Text.Json;
using System.Text.Json.Nodes;

namespace Poe2Pricer.Core.PriceCheck;

// One stat of the trade site's stat list (/api/trade2/data/stats): its id
// ("explicit.stat_3299347043"), the text the site lists it by ("# to maximum Life") and the
// group it sits in ("explicit"). PoE2's entries carry exactly these three fields.
public sealed record TradeStat(string Id, string Text, string Type);

// The trade site's stat list, against which the item's modifier lines are matched
// (StatMatcher). Built from the site's own JSON answer, so the fork ships no game data.
public sealed class TradeStats
{
    public required IReadOnlyList<TradeStat> All { get; init; }

    // One document of /api/trade2/data/stats:
    // {"result":[{"id":"explicit","entries":[{"id":"...","text":"...","type":"explicit"}]}]}.
    public static TradeStats FromApi(string json)
    {
        var stats = new List<TradeStat>();
        if (JsonNode.Parse(json) is JsonObject root && root["result"] is JsonArray groups)
        {
            foreach (var group in groups.OfType<JsonObject>())
            {
                if (group["id"]?.GetValue<string>() is not { Length: > 0 } type || group["entries"] is not JsonArray entries)
                    continue;
                foreach (var entry in entries.OfType<JsonObject>())
                {
                    // The group's id is the stat's group; the entry's own "type" says something
                    // else again (the rune group's entries say "augment").
                    if (entry["id"]?.GetValue<string>() is { } id && entry["text"]?.GetValue<string>() is { } text)
                        stats.Add(new TradeStat(id, text, type));
                }
            }
        }
        return new TradeStats { All = stats };
    }

    public IReadOnlyList<TradeStat> OfType(string type) => All.Where(stat => stat.Type == type).ToArray();
}
