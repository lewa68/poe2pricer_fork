using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Poe2Pricer.Core.PriceCheck;
using Poe2Pricer.Ui.Fork;

namespace Poe2Pricer.App.Fork;

// Fork: the price check window of an item text as a picture - a check without the game
// (FORK.md): poe2pricer --fork-price-check <item.txt> <league> <out.png> (FORK_RANGE=<percent>
// for another tolerance). What the game puts on the clipboard stands in the file; the trade
// site is asked for real. What came of it is written beside the picture, in <out.png>.txt.
static class PriceCheckRender
{
    public static int Run(string itemFile, string league, string picture)
    {
        var item = ClipboardItemParser.Parse(File.ReadAllText(itemFile))
            ?? throw new InvalidDataException($"Fork: {itemFile} is not the text of an item the price check can use.");
        using var client = new PriceCheckClient(FileLog.Write);
        var stats = client.StatsAsync().GetAwaiter().GetResult();
        var model = new PriceCheckModel
        {
            Item = item,
            Stats = stats,
            League = () => league,
            Search = (query, token) => client.SearchAsync(league, query, token),
        };
        model.Open(int.TryParse(Environment.GetEnvironmentVariable("FORK_RANGE"), out var range) ? range : 10);

        // The search is asked for before the window is shown, so nothing of the answer has to
        // cross a thread the window does not own.
        var taken = model.AllLines.Where(line => line.Selected)
            .Select(line => line.Ids.Count > 0 ? line : line with { Selected = false })
            .ToArray();
        model.Apply(client.SearchAsync(league, StatRules.Query(item, taken)).GetAwaiter().GetResult());

        var window = new PriceCheckWindow();
        window.ShowFor(model, new Point(40, 40), search: false);
        try
        {
            // The frame is composed a beat after the layout asks for it: the dispatcher's
            // idle is when the composition has it all (OverlayWindow.Clear waits the same
            // way) - without the wait the picture comes out half painted under load.
            window.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ContextIdle);
            window.UpdateLayout();
            var width = (int)Math.Ceiling(window.ActualWidth);
            var height = (int)Math.Ceiling(window.ActualHeight);
            var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render((Visual)window.Content);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (var stream = File.Create(picture))
                encoder.Save(stream);
            var lines = new List<string> { model.Title, model.HeaderTitle, model.Status,
                $"estimate {model.EstimatePrice} {model.EstimateCurrency} | {model.EstimateRange} | {model.EstimateReliability}" };
            foreach (var line in model.CardLines)
                lines.Add($"card  {line.Label}: {line.Value}");
            foreach (var row in model.Rows)
                lines.Add($"row   {(row.Selected ? "on " : "off")} [{PriceCheckRow.Number(row.Min) ?? 0:0.##}..{PriceCheckRow.Number(row.Max) ?? 0:0.##}] {row.TierLabel} {row.Text}  {string.Join("|", row.Stat.Ids)}");
            foreach (var row in model.Listings)
                lines.Add($"sale  {row.Price} | {row.Ilvl} | {row.Quality} | {row.Listed} | {row.Whom} | {row.Listing.Whisper}");
            File.WriteAllLines(picture + ".txt", lines);
        }
        finally
        {
            window.Close();
        }
        return 0;
    }
}
