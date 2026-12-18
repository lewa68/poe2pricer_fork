using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Windows.Input;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Poe2Pricer.Core;
using Poe2Pricer.Core.Fork;
using Poe2Pricer.Core.PriceCheck;

namespace Poe2Pricer.Ui.Fork;

// One line of the item's stats in the price check window: whether it goes into the search,
// and the range the search takes for it (the fields; what is typed counts when it is a number).
public sealed class PriceCheckRow(StatRow stat) : ObservableObject
{
    private bool selected = stat.Selected;
    private string min = Show(stat.Min);
    private string max = Show(stat.Max);

    public StatRow Stat { get; } = stat;

    public string Text => Stat.Text;

    public string Source => Stat.Source;

    // The trade site knows the text: the line can go into the search.
    public bool Searchable => Stat.Ids.Count > 0;

    public string? NotSearchable => Searchable ? null : ForkTexts.Get("PcNotSearchable");

    public bool Selected
    {
        get => selected;
        set => SetProperty(ref selected, value);
    }

    public string Min
    {
        get => min;
        set => SetProperty(ref min, value);
    }

    public string Max
    {
        get => max;
        set => SetProperty(ref max, value);
    }

    // The line as the search takes it.
    public StatRow Taken() => Stat with { Selected = Selected && Searchable, Min = Number(Min) ?? Stat.Min, Max = Number(Max) ?? Stat.Max };

    internal static string Show(double value) => double.IsNaN(value) ? "" : value.ToString("0.##", CultureInfo.InvariantCulture);

    // A number as it was typed: the decimal sign of the window's language or the point.
    public static double? Number(string text)
    {
        var clean = text.Trim().Replace(Texts.DecimalSeparator, ".").Replace(",", ".").Replace(" ", "");
        return double.TryParse(clean, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && double.IsFinite(number) ? number : null;
    }
}

// One listing as the window shows it.
public sealed class PriceCheckListing(PriceListing listing)
{
    public PriceListing Listing => listing;

    public string Price => listing.Price.Length > 0 ? listing.Price : ForkTexts.Get("PcNoPrice");

    public string Whom => string.Join(" · ", new[] { listing.Character, listing.Seller, ForkTexts.Get(listing.Online ? "PcOnline" : "PcOffline") }.Where(part => part is { Length: > 0 }).Distinct());

    public string What => string.Join(" ", new[] { listing.Name, listing.Type }.Where(part => part.Length > 0));

    public bool CanWhisper => listing.Whisper is { Length: > 0 };

    // The row's hand and hint say that a double click whispers to the seller; a listing
    // without a whisper does nothing, and says nothing either.
    public Cursor? Hand => CanWhisper ? Cursors.Hand : null;

    public string? Tip => CanWhisper ? ForkTexts.Get("PcTipWhisper") : null;
}

// The price check window (FORK.md, "Прайс-чек"): the item's lines with the Pseudo preset's
// selection and ranges (StatRules), the presets, the tolerance, the search and its listings.
// The program is asked for the search itself (Search) and told when a whisper is to go to
// the game's chat (WhisperAsked).
public sealed class PriceCheckModel : ObservableObject
{
    private IReadOnlyList<StatRow> all = [];
    private CancellationTokenSource? searching;
    private string range = "10";
    private string status = "";
    private string? searchId;

    public required ClipboardItem Item { get; init; }

    public required TradeStats Stats { get; init; }

    // Searches for the lines taken; what goes wrong is the answer's Problem.
    public required Func<IReadOnlyList<StatRow>, CancellationToken, Task<PriceSearch>> Search { get; init; }

    // The league the program knows: the trade site's page of the search is opened by it.
    public required Func<string> League { get; init; }

    // A whisper for the game's chat.
    public event Action<string>? WhisperAsked;

    public event Action? CloseAsked;

    public ObservableCollection<PriceCheckRow> Rows { get; } = [];

    // Every line the rules made, the hidden ones too - the search of the hidden ones that are
    // selected goes into the query as well.
    public IReadOnlyList<StatRow> AllLines => all;

    public ObservableCollection<PriceCheckListing> Listings { get; } = [];

    public IRelayCommand PseudoCommand { get; }

    public IRelayCommand BaseCommand { get; }

    public IRelayCommand SearchCommand { get; }

    public IRelayCommand CloseCommand { get; }

    public IRelayCommand<PriceCheckListing> WhisperCommand { get; }

    public IRelayCommand TradeSiteCommand { get; }

    public PriceCheckModel()
    {
        PseudoCommand = new RelayCommand(() => Take(Preset.Pseudo));
        BaseCommand = new RelayCommand(() => Take(Preset.BaseItem));
        SearchCommand = new RelayCommand(() => _ = SearchAsync());
        CloseCommand = new RelayCommand(() => CloseAsked?.Invoke());
        WhisperCommand = new RelayCommand<PriceCheckListing>(row =>
        {
            if (row is { CanWhisper: true })
                WhisperAsked?.Invoke(row.Listing.Whisper!);
        });
        TradeSiteCommand = new RelayCommand(() =>
        {
            var league = League!();
            if (searchId is { Length: > 0 } id && league is { Length: > 0 })
                Process.Start(new ProcessStartInfo($"https://www.pathofexile.com/trade2/search/poe2/{Uri.EscapeDataString(league)}/{Uri.EscapeDataString(id)}") { UseShellExecute = true });
        });
    }

    // The item's lines, the Pseudo preset's selection and the tolerance as it is set.
    public void Open(int tolerance)
    {
        range = tolerance.ToString(CultureInfo.InvariantCulture);
        Take(Preset.Pseudo);
    }

    public string Title => Item.Rarity == ItemRarity.Rare && Item.Name is { Length: > 0 } name ? name : Item.BaseType;

    // The colour of the item's name, as the game paints names by rarity.
    public Brush TitleBrush
    {
        get
        {
            var colour = Item.Rarity switch
            {
                ItemRarity.Unique => Color.FromRgb(0xAF, 0x60, 0x25),
                ItemRarity.Rare => Color.FromRgb(0xFF, 0xFF, 0x77),
                ItemRarity.Magic => Color.FromRgb(0x88, 0x88, 0xFF),
                _ => Color.FromRgb(0xFF, 0xFF, 0xFF),
            };
            var brush = new SolidColorBrush(colour);
            brush.Freeze();
            return brush;
        }
    }

    public string About
    {
        get
        {
            var parts = new List<string>();
            if (Title != Item.BaseType)
                parts.Add(Item.BaseType);
            parts.Add(Item.ItemClass);
            parts.Add(ForkTexts.Get("PcLevel", Item.ItemLevel));
            if (Item.Quality > 0)
                parts.Add(ForkTexts.Get("PcQuality", Item.Quality));
            if (Item.Sockets > 0)
                parts.Add(ForkTexts.Get("PcAboutSockets", Item.Sockets));
            if (Item.Corrupted)
                parts.Add(ForkTexts.Get("PcCorrupted"));
            return string.Join(" · ", parts);
        }
    }

    // The damage a weapon does in a second; nothing for the rest.
    public string Damage
    {
        get
        {
            if (Item.AttacksPerSecond is not { } perSecond || Item.Damage.Count == 0)
                return "";
            double Per(IEnumerable<ItemDamage> kinds) => kinds.Average(d => (d.Min + d.Max) / 2) * perSecond;
            var physical = Item.Damage.Where(d => d.Kind == "physical").ToArray();
            var elemental = Item.Damage.Where(d => d.Kind is "fire" or "cold" or "lightning").ToArray();
            if (physical.Length + elemental.Length == 0)
                return "";
            var pdps = physical.Length > 0 ? Per(physical) : 0;
            var edps = elemental.Length > 0 ? Per(elemental) : 0;
            return ForkTexts.Get("PcDps", PriceCheckRow.Show(pdps), PriceCheckRow.Show(edps), PriceCheckRow.Show(pdps + edps));
        }
    }

    // The tolerance in percent, as the field holds it.
    public string Range
    {
        get => range;
        set
        {
            if (SetProperty(ref range, value) && int.TryParse(value.Trim(), out var percent))
            {
                percent = Math.Clamp(percent, 0, 90);
                Show(StatRules.WithRange(all, percent), keepSelection: true);
            }
        }
    }

    public string Status
    {
        get => status;
        private set => SetProperty(ref status, value);
    }

    public string? SearchId
    {
        get => searchId;
        private set => SetProperty(ref searchId, value);
    }

    // The lines with the selection of a preset.
    private void Take(Preset preset)
    {
        var percent = int.TryParse(range.Trim(), out var parsed) ? Math.Clamp(parsed, 0, 90) : 10;
        Show(StatRules.WithPreset(Item, Stats, percent, preset), keepSelection: false);
    }

    private void Show(IReadOnlyList<StatRow> lines, bool keepSelection)
    {
        // What was chosen stays chosen when only the ranges change; a preset chooses anew.
        // Lines of one text may be two (two alike runes): the last one's state stands.
        var chosen = keepSelection
            ? Rows.GroupBy(row => (row.Stat.Type, row.Stat.Text)).ToDictionary(group => group.Key, group => group.Last().Selected)
            : null;
        all = lines;
        Rows.Clear();
        foreach (var line in lines.Where(l => !l.Hidden))
        {
            var row = new PriceCheckRow(line);
            if (chosen is not null && chosen.TryGetValue((line.Type, line.Text), out var selected))
                row.Selected = selected;
            Rows.Add(row);
        }
        OnPropertyChanged(nameof(Range));
    }

    public async Task SearchAsync()
    {
        searching?.Cancel();
        searching?.Dispose();
        searching = new CancellationTokenSource();
        var token = searching.Token;
        Status = ForkTexts.Get("PcSearching");
        try
        {
            // The hidden lines go into the search too: the rules keep them for a reason.
            var taken = Rows.Select(r => r.Taken()).Concat(all.Where(l => l.Hidden && l.Selected)).ToArray();
            var found = await Search(taken, token);
            if (token.IsCancellationRequested)
                return; // a newer search took over; it tells what came of it
            Apply(found);
        }
        catch (OperationCanceledException)
        {
            // A newer search took over; it tells what came of it.
        }
    }

    // What the search said: the listings of the answer, its id (the trade site opens by it) and
    // the line of the status. The window thread's to call.
    public void Apply(PriceSearch found)
    {
        Listings.Clear();
        foreach (var listing in found.Listings)
            Listings.Add(new PriceCheckListing(listing));
        SearchId = found.SearchId;
        Status = found.Problem is { } problem
            ? ForkTexts.Get("PcFailed", problem)
            : found.Total == 0 ? ForkTexts.Get("PcNoListings") : ForkTexts.Get("PcListings", found.Total, found.Listings.Count);
    }
}
