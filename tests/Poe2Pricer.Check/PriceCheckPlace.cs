using Poe2Pricer.Core;
using Poe2Pricer.Core.Fork;

namespace Poe2Pricer.Check;

// Where the price check window was last left (PriceCheckPlace): kept in a file of the
// window's own in the settings folder; unreadable or absent is "no place", never a fault.
public static class PriceCheckPlaceChecks
{
    [Fact]
    public static void APlaceIsKeptAndReadAgain()
    {
        ForkFolder.With(() =>
        {
            That.Null(PriceCheckPlace.Load(), "nothing is kept yet");
            PriceCheckPlace.Save(1050.5, -3);
            var kept = PriceCheckPlace.Load();
            That.True(kept is not null, "the dropped place is kept");
            That.Equal(1050.5, kept!.Value.Left, "where it was dropped");
            That.Equal(-3.0, kept!.Value.Top, "where it was dropped");
            // The last drop stands: what was kept before is gone.
            PriceCheckPlace.Save(5, 6);
            That.Equal(5.0, PriceCheckPlace.Load()!.Value.Left, "the last drop stands");
            That.Equal(6.0, PriceCheckPlace.Load()!.Value.Top);
        });
    }

    [Fact]
    public static void AFileThatCannotBeReadIsNoPlace()
    {
        ForkFolder.With(() =>
        {
            PriceCheckPlace.Save(1, 2);
            File.WriteAllText(Path.Combine(Settings.Folder, PriceCheckPlace.FileName), "{ not json");
            That.Null(PriceCheckPlace.Load(), "garbage is no place, and no fault either");
            File.WriteAllText(Path.Combine(Settings.Folder, PriceCheckPlace.FileName), "{ \"Left\": \"no number\" }");
            That.Null(PriceCheckPlace.Load(), "a place that is no number is no place");
        });
    }
}
