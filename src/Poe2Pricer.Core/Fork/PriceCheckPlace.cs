using System.Text.Json;

namespace Poe2Pricer.Core.Fork;

// Where the price check window was last left (FORK.md, "Прайс-чек"): the place its head was
// dragged to, in screen pixels - and, when the window stood anchored to the game's client
// area, the same place relative to that area (Left/Top of the client), so that the window
// comes up where it was on the game, whatever the game's own place on the screen. A file of
// the window's own: the fork's settings are written whole by whoever saves them, and this
// place is no field of the Fork tab - the window is the only one to write it, and no other
// writer loses it.
public static class PriceCheckPlace
{
    public const string FileName = "price-check-place.json";

    private sealed class Place
    {
        public double Left { get; set; }
        public double Top { get; set; }
        public double? RelLeft { get; set; }
        public double? RelTop { get; set; }
    }

    private static string FilePath => Path.Combine(Settings.Folder, FileName);

    // The place, or null when there is none yet (or the file holds nothing readable: a new
    // place is written at the next drag).
    public static (double Left, double Top, double? RelLeft, double? RelTop)? Load()
    {
        try
        {
            if (!File.Exists(FilePath))
                return null;
            var place = JsonFiles.Read<Place>(FilePath);
            return place is { } kept && double.IsFinite(kept.Left) && double.IsFinite(kept.Top)
                ? (kept.Left, kept.Top, kept.RelLeft is { } left && double.IsFinite(left) ? left : null,
                    kept.RelTop is { } top && double.IsFinite(top) ? top : null)
                : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or NotSupportedException)
        {
            return null;
        }
    }

    // A place that cannot be written is lost, no more: the next drag writes it anew.
    public static void Save(double left, double top) => Save(left, top, null, null);

    public static void Save(double left, double top, double? relLeft, double? relTop)
    {
        try
        {
            Directory.CreateDirectory(Settings.Folder);
            JsonFiles.Write(FilePath, new Place { Left = left, Top = top, RelLeft = relLeft, RelTop = relTop });
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
