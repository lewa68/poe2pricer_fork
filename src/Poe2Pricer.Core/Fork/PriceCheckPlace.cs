using System.Text.Json;

namespace Poe2Pricer.Core.Fork;

// Where the price check window was last left (FORK.md, "Прайс-чек"): the place its head was
// dragged to, in screen pixels. A file of the window's own: the fork's settings are written
// whole by whoever saves them, and this place is no field of the Fork tab - the window is the
// only one to write it, and no other writer loses it.
public static class PriceCheckPlace
{
    public const string FileName = "price-check-place.json";

    private sealed record Place(double Left, double Top);

    private static string FilePath => Path.Combine(Settings.Folder, FileName);

    // The place, or null when there is none yet (or the file holds nothing readable: a new
    // place is written at the next drag).
    public static (double Left, double Top)? Load()
    {
        try
        {
            if (!File.Exists(FilePath))
                return null;
            var place = JsonFiles.Read<Place>(FilePath);
            return place is { } kept && double.IsFinite(kept.Left) && double.IsFinite(kept.Top) ? (kept.Left, kept.Top) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or NotSupportedException)
        {
            return null;
        }
    }

    // A place that cannot be written is lost, no more: the next drag writes it anew.
    public static void Save(double left, double top)
    {
        try
        {
            Directory.CreateDirectory(Settings.Folder);
            JsonFiles.Write(FilePath, new Place(left, top));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
