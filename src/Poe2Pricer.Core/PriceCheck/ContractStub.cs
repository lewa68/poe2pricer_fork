// TEMPORARY: stands in for the rules written in another worktree; deleted before the merge.
namespace Poe2Pricer.Core.PriceCheck;

public sealed record TradeStat(string Id, string Text, string Type);

public sealed class TradeStats
{
    public required IReadOnlyList<TradeStat> All { get; init; }
    public static TradeStats FromApi(string json) => throw new NotImplementedException();
    public IReadOnlyList<TradeStat> OfType(string type) => throw new NotImplementedException();
}

public sealed record StatMatch(string Id, string Type, IReadOnlyList<double> Values);

public static class StatMatcher
{
    public static IReadOnlyList<StatMatch> Match(TradeStats stats, string modText, IReadOnlyCollection<string> types) => throw new NotImplementedException();
}

public enum Preset { Pseudo, BaseItem }

public sealed record StatRow(IReadOnlyList<string> Ids, string Type, string Text, double Value, string Source, bool Selected, bool Hidden, string? HiddenWhy, double Min, double Max);

public static class StatRules
{
    public static IReadOnlyList<StatRow> Rows(ClipboardItem item, TradeStats stats, int searchRange) => throw new NotImplementedException();
    public static IReadOnlyList<StatRow> WithPreset(ClipboardItem item, TradeStats stats, int searchRange, Preset preset) => throw new NotImplementedException();
    public static IReadOnlyList<StatRow> WithRange(IReadOnlyList<StatRow> rows, int searchRange) => throw new NotImplementedException();
    public static PriceQuery Query(ClipboardItem item, IReadOnlyList<StatRow> rows) => throw new NotImplementedException();
}

public sealed record PriceQuery(string Json)
{
    public bool OnlyType => throw new NotImplementedException();
}

public static class ClipboardItemParser
{
    public static ClipboardItem? Parse(string text) => throw new NotImplementedException();
}
