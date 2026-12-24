using Poe2Pricer.Core.PriceCheck;

namespace Poe2Pricer.Check;

// The matching of the game's modifier texts against the trade site's stat list (StatMatcher):
// the sign rule, the tiers' ranges, the site's list itself. The samples run over the site's
// own list, asked once by hand and kept as data/trade-stats-sample.json.
public static class StatMatcherChecks
{
    // The trade site's plural stat meets the game's plural line through the relaxed key.
    [Fact]
    public static void APluralLineMeetsTheSingularStat()
    {
        const string json = """{"result":[{"id":"implicit","label":"Implicit","entries":[{"id":"implicit.stat_1416292992","text":"Has # Charm Slot","type":"implicit"}]}]}""";
        var stats = TradeStats.FromApi(json);
        var found = StatMatcher.Match(stats, "Has 2 Charm Slots", ["implicit"]);
        That.True(found.Count > 0, "the plural line meets the singular stat");
        That.Equal("implicit.stat_1416292992", found[0].Id);
    }

    private static TradeStats Site() =>
        TradeStats.FromApi(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "trade-stats-sample.json")));

    [Fact]
    public static void TheSitesListIsRead()
    {
        var stats = Site();
        That.Equal(9425, stats.All.Count, "every entry of every group");
        That.Equal(36, stats.OfType("pseudo").Count, "the pseudo totals of PoE2's list");
        That.True(stats.OfType("implicit").Count > 100, "the implicit group is there");
        That.True(stats.OfType("rune").Count > 100, "the rune group is there");
    }

    [Fact]
    public static void TheSignBeforeANumberIsTheSitesToGive()
    {
        var stats = Site();
        // The site says "# to maximum Life"; the item says "+55 to maximum Life".
        var life = StatMatcher.Match(stats, "+55 to maximum Life", ["explicit"]);
        That.Equal(1, life.Count);
        That.Equal("explicit.stat_3299347043", life[0].Id);
        That.Equal(new double[] { 55 }.Select(value => value), life[0].Values.Select(value => value));

        var fire = StatMatcher.Match(stats, "+28% to Fire Resistance", ["explicit"]);
        That.Equal(1, fire.Count);
        That.Equal("explicit.stat_3372524247", fire[0].Id);
        That.Equal(new double[] { 28 }.Select(value => value), fire[0].Values.Select(value => value));

        // The item's negative roll is the item's to say.
        var cold = StatMatcher.Match(stats, "-5% to Cold Resistance", ["explicit"]);
        That.Equal(1, cold.Count);
        That.Equal("explicit.stat_4220027924", cold[0].Id);
        That.Equal(new double[] { -5 }.Select(value => value), cold[0].Values.Select(value => value));
    }

    [Fact]
    public static void TheKeysOfBothSidesAgree()
    {
        That.Equal(StatMatcher.Key("# to maximum Life"), StatMatcher.Key("+55 to maximum Life"));
        That.Equal(StatMatcher.Key("#% to Fire Resistance"), StatMatcher.Key("+28% to Fire Resistance"));
        That.Equal(StatMatcher.Key("+# to Strength"), StatMatcher.Key("+10 to Strength"));
        That.Equal(StatMatcher.Key("Adds # to # Fire Damage"), StatMatcher.Key("Adds 27 to 36 Fire Damage"));
        That.False(StatMatcher.Key("#% increased Attack Speed") == StatMatcher.Key("#% reduced Attack Speed"), "reduced is not increased");
        That.Equal(StatMatcher.Key("#% increased Attack Speed"), StatMatcher.Key("#% increased Attack Speed (Local)"), "the site's local copy says what the plain one says");
        That.Equal(StatMatcher.Key("#% increased Duration"), StatMatcher.Key("#% increased Duration (Flask)"), "a scoped copy too");
    }

    // The site keeps copies of one line apart: the local copy of a weapon's or armour's stat
    // ("(Local)") and the copies scoped to what the line belongs to ("(Flask)"). The game's
    // line meets them all - asking for the global id alone is what left the weapons without
    // an answer.
    [Fact]
    public static void ALineMeetsEveryCopyOfTheStatTheSiteKeeps()
    {
        var stats = Site();

        var speed = StatMatcher.Match(stats, "24% increased Attack Speed", ["explicit"]);
        That.True(speed.Any(match => match.Id == "explicit.stat_681332047"), "the global copy");
        That.True(speed.Any(match => match.Id == "explicit.stat_210067635"), "the weapon's local copy");

        var block = StatMatcher.Match(stats, "12% increased Block chance", ["explicit"]);
        That.True(block.Any(match => match.Id == "explicit.stat_4147897060"), "the global block");
        That.True(block.Any(match => match.Id == "explicit.stat_2481353198"), "the shield's local block");

        var duration = StatMatcher.Match(stats, "18% increased Duration", ["explicit"]);
        That.True(duration.Any(match => match.Id == "explicit.stat_1256719186"), "the flask copy");
        That.True(duration.Any(match => match.Id == "explicit.stat_2541588185"), "the charm copy");
    }

    [Fact]
    public static void TheTiersRangesAndMarkersAreTakenOff()
    {
        That.Equal("+55 to maximum Life", StatMatcher.Clean("+55(40-49) to maximum Life"));
        That.Equal("36% increased Physical Damage", StatMatcher.Clean("36% increased Physical Damage (rune)"));
        That.Equal("Adds 32 to 59 Physical Damage", StatMatcher.Clean("Adds 32(26-39) to 59(44-66) Physical Damage (fractured)"));
        That.Equal(new double[] { 32, 59 }.Select(value => value), StatMatcher.Numbers("Adds 32(26-39) to 59(44-66) Physical Damage (fractured)").Select(value => value));
        That.Equal(new double[] { 4.4 }.Select(value => value), StatMatcher.Numbers("+4.4(3.81-4.4)% to Critical Hit Chance").Select(value => value));
    }

    [Fact]
    public static void ATextTheSiteDoesNotKnowMeetsNothing()
    {
        var stats = Site();
        That.Equal(0, StatMatcher.Match(stats, "Nothing of this is a stat the site lists", ["explicit", "implicit"]).Count);
    }
}
