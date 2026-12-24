using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Poe2Pricer.Core;
using Poe2Pricer.Core.Fork;
using Poe2Pricer.Core.PriceCheck;

namespace Poe2Pricer.Ui.Fork;

// One line of the item's stats in the price check window: whether it goes into the search,
// and the range the search takes for it (the fields of the side panel; what is typed counts
// when it is a number).
public sealed class PriceCheckRow(StatRow stat) : ObservableObject
{
    private bool selected = stat.Selected;
    private string min = Show(stat.Min);
    private string max = Show(stat.Max);
    private bool boundsOpen;

    public StatRow Stat { get; } = stat;

    public string Text => Stat.Text;

    public string Source => Stat.Source;

    // "P1"/"S7" left of the line, "I"/"E"/"R" for the implicit, the enchant and the rune;
    // empty for the pseudo rows.
    public string TierLabel => Stat.TierLabel;

    public bool Hidden => Stat.Hidden;

    // The line's value, as the chip shows it.
    public string ValueText => double.IsNaN(Stat.Value) ? "" : Stat.Value.ToString("0.##", CultureInfo.InvariantCulture);

    // The tier's own roll fork, as the chip shows beside the line.
    public string RollText => Stat.RollRange is { Length: > 0 } roll ? "(" + roll + ")" : "";

    // The trade site knows the text: the line can go into the search.
    public bool Searchable => Stat.Ids.Count > 0;

    // The tier's colour: the prefixes red-orange, the suffixes blue, the rest muted.
    public Brush TierBrush
    {
        get
        {
            if (Stat.TierLabel.StartsWith("P", StringComparison.Ordinal))
                return prefix;
            if (Stat.TierLabel.StartsWith("S", StringComparison.Ordinal))
                return suffix;
            return muted;
        }
    }

    private static readonly Brush prefix = Frozen(0xE0, 0x8A, 0x4F);
    private static readonly Brush suffix = Frozen(0x6F, 0x9F, 0xE8);
    private static readonly Brush muted = Frozen(0x8A, 0x8A, 0x96);

    private static Brush Frozen(byte red, byte green, byte blue)
    {
        var brush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(red, green, blue));
        brush.Freeze();
        return brush;
    }

    public string? NotSearchable => Searchable ? null : ForkTexts.Get("PcNotSearchable");

    public bool Selected
    {
        get => selected;
        set => SetProperty(ref selected, value);
    }

    public string Min
    {
        get => min;
        set
        {
            if (SetProperty(ref min, value))
            {
                minTouched = true;
                OnPropertyChanged(nameof(Invalid));
            }
        }
    }

    public string Max
    {
        get => max;
        set
        {
            if (SetProperty(ref max, value))
            {
                maxTouched = true;
                OnPropertyChanged(nameof(Invalid));
            }
        }
    }

    private bool minTouched, maxTouched;

    // The fields the user typed stand over the tolerance the mode recalculates.
    public bool MinTouched => minTouched;
    public bool MaxTouched => maxTouched;

    // Both fields hold numbers and the lower is over the higher: the row is wrong and the
    // search stands down until it is fixed.
    public bool Invalid
    {
        get
        {
            var low = Number(Min);
            var high = Number(Max);
            return low is { } a && high is { } b && a > b;
        }
    }

    // The line's bounds are folded into the row; the pencil unfolds them.
    public bool BoundsOpen
    {
        get => boundsOpen;
        set => SetProperty(ref boundsOpen, value);
    }

    // The line as the search takes it: what was typed goes in as it is - an empty field is
    // no bound at all (never zero, never the item's own value).
    public StatRow Taken() => Stat with { Selected = Selected && Searchable, Min = Number(Min) ?? double.NaN, Max = Number(Max) ?? double.NaN };

    internal static string Show(double value) => double.IsNaN(value) ? "" : value.ToString("0.##", CultureInfo.InvariantCulture);

    // A number as it was typed: the decimal sign of the window's language or the point.
    public static double? Number(string text)
    {
        var clean = text.Trim().Replace(Texts.DecimalSeparator, ".").Replace(",", ".").Replace(" ", "");
        return double.TryParse(clean, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && double.IsFinite(number) ? number : null;
    }
}

// One listing as the window shows it: the table's row.
public sealed class PriceCheckListing(PriceListing listing)
{
    public PriceListing Listing => listing;

    public string Price => listing.Price.Length > 0 ? listing.Price : ForkTexts.Get("PcNoPrice");

    public string Whom => string.Join(" · ", new[] { listing.Character, listing.Seller, ForkTexts.Get(listing.Online ? "PcOnline" : "PcOffline") }.Where(part => part is { Length: > 0 }).Distinct());

    public string What => string.Join(" ", new[] { listing.Name, listing.Type }.Where(part => part.Length > 0));

    public string Ilvl => listing.ItemLevel > 0 ? listing.ItemLevel.ToString(CultureInfo.InvariantCulture) : "";

    public string Quality => listing.Quality.ToString(CultureInfo.InvariantCulture) + "%";

    // How long ago the listing went up: minutes, hours, days, months.
    public string Listed
    {
        get
        {
            if (listing.ListedAt is not { } at)
                return "";
            var age = DateTime.UtcNow - at;
            return age < TimeSpan.FromHours(1) ? ForkTexts.Get("PcAgeMinutes", (long)age.TotalMinutes)
                : age < TimeSpan.FromHours(48) ? ForkTexts.Get("PcAgeHours", (long)age.TotalHours)
                : age < TimeSpan.FromDays(60) ? ForkTexts.Get("PcAgeDays", (long)age.TotalDays)
                : ForkTexts.Get("PcAgeMonths", (long)(age.TotalDays / 30));
        }
    }

    public bool CanWhisper => listing.Whisper is { Length: > 0 };

    // The row's hand and hint say that a double click whispers to the seller; a listing
    // without a whisper does nothing, and says nothing either.
    public Cursor? Hand => CanWhisper ? Cursors.Hand : null;

    public string? Tip => CanWhisper ? ForkTexts.Get("PcTipWhisperWhat", What) : What is { Length: > 0 } what ? what : null;

    // The item's own frame, shown in the popup while the row is hovered: it is there when
    // the fetch carried the item's mods.
    public bool HasFrame => listing.Implicits is { Count: > 0 } || listing.Explicits is { Count: > 0 };

    public IReadOnlyList<string> Implicits => listing.Implicits ?? [];

    public IReadOnlyList<string> Explicits => listing.Explicits ?? [];

    public IReadOnlyList<string> Properties => listing.Properties ?? [];

    public IReadOnlyList<string> Requirements => listing.Requirements ?? [];

    public string FrameTitle => listing.Name is { Length: > 0 } name ? name : What;

    public string FrameRarity => listing.Rarity;

    // The item's icon from the trade, loaded on first show.
    public ImageSource? IconImage
    {
        get
        {
            if (icon is null && listing.Icon is { Length: > 0 } url)
            {
                icon = new BitmapImage(new Uri(url));
            }
            return icon;
        }
    }

    private ImageSource? icon;

    public System.Windows.Media.Brush FrameBrush => listing.Rarity switch
    {
        "Unique" => Frame("#AF6025"),
        "Rare" => Frame("#FFFF77"),
        "Magic" => Frame("#8888FF"),
        _ => Frame("#FFFFFF"),
    };

    private static System.Windows.Media.Brush Frame(string hex)
    {
        var brush = new System.Windows.Media.SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }
}

// One line of the "raises"/"lowers the estimate" lists: the mod's text and its factor.
public sealed record EstimateSignal(string Text, string Factor);

// One unique of the picker's grid: the name as the game's language shows it (Name), the name
// the trade site asks for (English) and the unique's art, loaded on first show. A click prices
// that unique closed.
public sealed record UniqueChoice(string Shown, string English, string IconUrl)
{
    public string Name => Shown;

    private ImageSource? icon;

    public ImageSource? IconImage
    {
        get
        {
            if (icon is null && IconUrl is { Length: > 0 })
            {
                try
                {
                    icon = new BitmapImage(new Uri(IconUrl));
                }
                catch (UriFormatException)
                {
                    // A bad address costs the picture only; the name stands.
                }
            }
            return icon;
        }
    }
}

// One choice of the pickers: what the site names the option by (Id) and what the window
// calls it (Name).
public sealed record Choice(string Id, string Name);

// One line of the item's card: the label ("Item level"), the value ("80"), the brush when
// the value has a colour of its own (the rarity, the game's blue), and whether the line is
// one of the blue pills (a granted skill, a crafted count).
public sealed record CardLine(string Label, string Value, Brush? ValueBrush = null, bool Pill = false);

// The price check window (FORK.md, "Прайс-чек") in the trade overlay's make-up: the item's
// card, its lines as chips with the tier left and the value right, the estimate out of the
// found listings, the pickers of the search and the listings as a table; the side panel holds
// the rarity and every line's bounds. The program is asked for the search itself (Search) and
// told when a whisper is to go to the game's chat (WhisperAsked).
public sealed class PriceCheckModel : ObservableObject
{
    private IReadOnlyList<StatRow> all = [];
    private CancellationTokenSource? searching;
    private string range = "10";
    private string status = "";
    private string? searchId;
    private PriceOptions options = new();
    private bool showHidden;
    private bool autoApply;
    private HashSet<(string Type, string Text)> suggested = [];

    public required ClipboardItem Item { get; init; }

    // The poe.ninja price of what is not equipment, not a jewel and not unique (a currency,
    // a rune, an omen, a gem): the trade is not asked at all — one price, no rolls, and
    // there in a moment instead of a search. Null: ask the trade as always.
    public string? NinjaPrice { get; init; }

    // The uniques a closed (unidentified) unique of this base can be, as poe.ninja knows them
    // (NinjaUniques): the picker's grid is made of them. Empty when the book knows nothing
    // about the base - the trade itself is asked for the base's uniques then, and the picker
    // is built out of the answer's listings.
    public IReadOnlyList<UnidentifiedUnique> BaseUniques { get; init; } = [];

    public required TradeStats Stats { get; init; }

    // Asks the site: the query is made here, out of the taken lines and the pickers' options.
    public required Func<PriceQuery, CancellationToken, Task<PriceSearch>> Search { get; init; }

    // The league the program knows: the trade site's page of the search is opened by it.
    public required Func<string> League { get; init; }

    // A whisper for the game's chat.
    public event Action<string>? WhisperAsked;

    public event Action? CloseAsked;

    public ObservableCollection<PriceCheckRow> Rows { get; } = [];

    // The rows as the window lays them out: the base numbers and the implicits in the head
    // (left and right columns), the affixes in the table, the totals under them. The master
    // list Rows keeps everything for the search; the rest are its views.
    public IReadOnlyList<PriceCheckRow> HeadRows { get; private set; } = [];

    public IReadOnlyList<PriceCheckRow> HeadRowsLeft { get; private set; } = [];

    public IReadOnlyList<PriceCheckRow> HeadRowsRight { get; private set; } = [];

    public IReadOnlyList<PriceCheckRow> ModRows { get; private set; } = [];

    public IReadOnlyList<PriceCheckRow> TotalRows { get; private set; } = [];

    // Every line the rules made, the hidden ones too - the search of the hidden ones that are
    // selected goes into the query as well.
    public IReadOnlyList<StatRow> AllLines => all;

    public ObservableCollection<PriceCheckListing> Listings { get; } = [];

    public IRelayCommand PseudoCommand { get; }

    public IRelayCommand BaseCommand { get; }

    public IRelayCommand SearchCommand { get; }

    public IRelayCommand CloseCommand { get; }

    public IRelayCommand HiddenCommand { get; }

    // The plate's search: on - the exact base is asked for, the name and the category are
    // not. The plate shows it with the gold frame. Only where the name line is the base: a
    // rare's plate shows the rare's own name, and a magic item's one line carries its
    // affixes' words around the base, so there is no base search for either.
    private bool byBase;

    // The plate's base search needs the plate to name the base, and the name line to be it:
    // a unique's second line is its base, and whatever has a single name line is its own base
    // (a normal item, a gem, a currency). A rare's plate shows the rare's own name, a magic
    // item's one line carries its affixes' words around the base - the base cannot be told
    // from it - and a closed unique is asked for by its pick, not by the base alone.
    public bool CanSearchBase => Item.Rarity is not (ItemRarity.Rare or ItemRarity.Magic) && !Picking;

    public Cursor? PlateCursor => CanSearchBase ? Cursors.Hand : null;

    public string? PlateTip => CanSearchBase ? ForkTexts.Get("PcTipBase") : null;

    public bool ByBase
    {
        get => byBase;
        set
        {
            if (value && !CanSearchBase)
                return;
            if (SetProperty(ref byBase, value))
            {
                options = options with { ByBase = value };
                OnPropertyChanged(nameof(ByBase));
                SearchAgain();
            }
        }
    }

    public IRelayCommand PlateCommand { get; }

    public IRelayCommand AutoApplyCommand { get; }

    public IRelayCommand SuggestCommand { get; }

    public IRelayCommand<PriceCheckRow> ToggleCommand { get; }

    public IRelayCommand<PriceCheckRow> ToggleBoundsCommand { get; }

    // The unidentified unique's mode: before the pick the window shows the base's uniques as
    // a grid to pick one of; a click on a pick prices that unique unidentified.
    public bool Picking => Item.Unidentified && Item.Rarity == ItemRarity.Unique;

    // The picker's grid: the uniques a closed unique of this base can be. Stands until one of
    // them is picked; empty for everything else and after the pick.
    private IReadOnlyList<UniqueChoice> choices = [];

    public IReadOnlyList<UniqueChoice> UniqueChoices => choices;

    public bool ShowUniqueChoices => choices.Count > 0;

    // What the window says of a closed (unidentified) unique: before the pick, that it must be
    // picked from the grid by its picture; after, that the prices are the unidentified
    // ones'. Null for anything that is not a closed unique.
    public string? UnidentifiedNote => Item.Unidentified && Item.Rarity == ItemRarity.Unique
        ? ForkTexts.Get(options.Pick.Length == 0 ? "PcUnidPick" : "PcUnidPicked")
        : null;

    // The unique's own picture beside the name: the first listing that carries one — the
    // checked unique's art for an identified one, the picked one's art for an unidentified.
    // An unidentified unique before the pick has none: the head shows no name of its own yet,
    // the picker's grid carries the pictures to be picked by.
    public ImageSource? HeaderIcon => headerIcon;

    private ImageSource? headerIcon;

    private void UseHeaderIcon()
    {
        if (Item.Rarity != ItemRarity.Unique || headerIcon is not null)
            return;
        if (Item.Unidentified && options.Pick.Length == 0)
            return;
        if (Listings.Select(row => row.Listing.Icon).FirstOrDefault(url => url is { Length: > 0 }) is not { } url)
            return;
        try
        {
            headerIcon = new BitmapImage(new Uri(url));
            OnPropertyChanged(nameof(HeaderIcon));
        }
        catch (UriFormatException)
        {
            // A bad address costs the picture only; the listings carry theirs all the same.
        }
    }

    public IRelayCommand<UniqueChoice> PickUniqueCommand { get; }

    public IRelayCommand BroadCommand { get; }

    public IRelayCommand<PriceCheckListing> WhisperCommand { get; }

    public IRelayCommand TradeSiteCommand { get; }

    public PriceCheckModel()
    {
        PseudoCommand = new RelayCommand(() => Take(Preset.Pseudo, "quick"));
        BaseCommand = new RelayCommand(() => Take(Preset.BaseItem, "base"));
        SearchCommand = new RelayCommand(() => _ = SearchAsync());
        CloseCommand = new RelayCommand(() => CloseAsked?.Invoke());
        HiddenCommand = new RelayCommand(() => ShowHidden = !ShowHidden);
        AutoApplyCommand = new RelayCommand(() => AutoApply = !AutoApply);
        PlateCommand = new RelayCommand(() =>
        {
            if (CanSearchBase)
                ByBase = !ByBase;
        });
        ToggleCommand = new RelayCommand<PriceCheckRow>(row =>
        {
            // A click on the chip ticks or unticks the line, as the game's price checks do -
            // the lines the site does not know tick too, they just do not reach the query.
            if (row is not null)
                row.Selected = !row.Selected;
        });
        ToggleBoundsCommand = new RelayCommand<PriceCheckRow>(row =>
        {
            if (row is not null)
                row.BoundsOpen = !row.BoundsOpen;
        });
        PickUniqueCommand = new RelayCommand<UniqueChoice>(choice =>
        {
            // The closed unique is picked from the grid: that unique is searched - by its
            // name on the checked base, unidentified.
            if (Picking && choice is not null)
            {
                options = options with { Pick = choice.English };
                choices = [];
                OnPropertyChanged(nameof(UniqueChoices));
                OnPropertyChanged(nameof(ShowUniqueChoices));
                OnPropertyChanged(nameof(UnidentifiedNote));
                SearchAgain();
            }
        });
        BroadCommand = new RelayCommand(() =>
        {
            // The broad mode of the trade overlays: the quick price with the wider tolerance.
            Range = "10";
            Take(Preset.Pseudo, "broad");
        });
        SuggestCommand = new RelayCommand(() =>
        {
            // What the estimate's own signals say: only the raising lines stay in the search.
            foreach (var row in Rows)
                row.Selected = suggested.Contains((row.Stat.Type, row.Stat.Text)) && row.Searchable;
            _ = SearchAsync();
        });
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

    // The item's lines, the Quick price preset's selection and the tolerance as it is set.
    public void Open(int tolerance)
    {
        range = tolerance.ToString(CultureInfo.InvariantCulture);
        MakeCard();
        // A closed unique is not searched for until it is known which unique it is. The book
        // knows the base's uniques: a base with one unique is that one and is searched closed
        // at once, a base with more shows the picker's grid and waits for the pick. Without
        // the book's word the trade itself is asked for the base's uniques, and the grid is
        // built out of that answer (Apply).
        if (Picking && BaseUniques.Count > 0)
        {
            if (BaseUniques.Count == 1)
                options = options with { Pick = BaseUniques[0].English };
            else
            {
                choices = [.. BaseUniques.Select(unique => new UniqueChoice(unique.Shown, unique.English, unique.Icon))];
                OnPropertyChanged(nameof(UniqueChoices));
                OnPropertyChanged(nameof(ShowUniqueChoices));
            }
        }
        Take(Preset.Pseudo, "quick");
    }

    public string HeaderTitle => ForkTexts.Get("PcHeader", League() is { Length: > 0 } league ? league : "—");

    public string Title => Item.Rarity == ItemRarity.Rare && Item.Name is { Length: > 0 } name ? name : Item.BaseType;

    // The name as the plate shows it: in the upper case, as the game's own plates do.
    public string TitlePlate => Title.ToUpperInvariant();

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
                ItemRarity.Gem => Color.FromRgb(0x88, 0xAF, 0xFF),
                _ => Color.FromRgb(0xFF, 0xFF, 0xFF),
            };
            var brush = new SolidColorBrush(colour);
            brush.Freeze();
            return brush;
        }
    }

    // The card under the name plate: what the item is, level by level and number by number.
    public IReadOnlyList<CardLine> CardLines { get; private set; } = [];

    // The count of the item's own modifiers, the tag that says whether the item can still be
    // changed, and the toggle of the hidden lines.
    public string ModifiersText => ForkTexts.Get("PcModifiers", Item.Explicits.Count);

    public string ModifiableText => ForkTexts.Get(Item.Corrupted ? "PcCorrupted" : "PcModifiable");

    public bool ShowHidden
    {
        get => showHidden;
        set
        {
            if (SetProperty(ref showHidden, value))
            {
                Show(StatRules.WithRange(all, Percent), keepSelection: true);
                OnPropertyChanged(nameof(HiddenToggleText));
            }
        }
    }

    public string HiddenToggleText => ForkTexts.Get(ShowHidden ? "PcCollapseHidden" : "PcShowHidden", all.Count(line => line.Hidden));

    public bool AutoApply
    {
        get => autoApply;
        set
        {
            if (SetProperty(ref autoApply, value))
                OnPropertyChanged(nameof(AutoApplyText));
        }
    }

    public string AutoApplyText => ForkTexts.Get(AutoApply ? "PcAutoApplyOn" : "PcAutoApplyOff");

    // The estimate out of the found listings: the middle price of the currency most of the
    // priced listings are in, its spread, and how much the sample can be trusted. Our own
    // reckoning - the trade overlay's estimate comes from a backend of its own (FORK.md).
    public string EstimatePrice { get; private set; } = "";

    public string EstimateRange { get; private set; } = "";

    public string EstimateReliability { get; private set; } = "";

    // The reliability in its own colour: high green, medium amber, low red.
    public Brush EstimateReliabilityBrush { get; private set; } = Frozen("#7CC06A");

    // The results panel comes up only after a search has been made.
    public bool HasResults { get; private set; }

    public bool HasListings { get; private set; }

    // The crafted modifiers, said under the affixes when there are any.
    public string CraftedText => Item.CraftedCount > 0 ? ForkTexts.Get("PcCrafted", Item.CraftedCount) : "";

    public bool HasCrafted => Item.CraftedCount > 0;

    public bool HasEstimate => EstimatePrice.Length > 0;

    public bool HasRaises => Raises.Count > 0;

    public bool HasLowers => Lowers.Count > 0;

    public IReadOnlyList<EstimateSignal> Raises { get; private set; } = [];

    public IReadOnlyList<EstimateSignal> Lowers { get; private set; } = [];

    // The currency the estimate is reckoned in ("Divine Orb").
    public string EstimateCurrency { get; private set; } = "";

    // The pickers of the search: the prices' currency, the listings' state, how long ago they
    // went up, the rarity. A change asks the site anew.
    public IReadOnlyList<Choice> CurrencyChoices { get; } = Named(
        ("", "PcCurrencyEquiv"), ("exalted_divine", "PcCurrencyExDiv"), ("exalted", "PcCurrencyExalted"), ("divine", "PcCurrencyDivine"),
        ("chaos", "PcCurrencyChaos"), ("regal", "PcCurrencyRegal"), ("vaal", "PcCurrencyVaal"), ("alch", "PcCurrencyAlch"),
        ("transmute", "PcCurrencyTransmute"), ("aug", "PcCurrencyAug"), ("annul", "PcCurrencyAnnul"), ("mirror", "PcCurrencyMirror"));

    public IReadOnlyList<Choice> StatusChoices { get; } = Named(
        ("securable", "PcStatusSecurable"), ("available", "PcStatusAvailable"), ("online", "PcStatusOnline"), ("any", "PcStatusAny"));

    public IReadOnlyList<Choice> ListedChoices { get; } = Named(
        ("", "PcListedAny"), ("1hour", "PcListed1h"), ("3hours", "PcListed3h"), ("12hours", "PcListed12h"), ("1day", "PcListed1d"),
        ("3days", "PcListed3d"), ("1week", "PcListed1w"), ("2weeks", "PcListed2w"), ("1month", "PcListed1m"), ("2months", "PcListed2m"));

    public IReadOnlyList<Choice> RarityChoices { get; } = Named(
        ("", "PcRarityAny"), ("normal", "PcRarityNormal"), ("magic", "PcRarityMagic"), ("rare", "PcRarityRare"),
        ("nonunique", "PcRarityNonUnique"), ("unique", "PcRarityUnique"));

    private static IReadOnlyList<Choice> Named(params (string Id, string Key)[] pairs) =>
        pairs.Select(pair => new Choice(pair.Id, ForkTexts.Get(pair.Key))).ToArray();

    public Choice CurrencyChoice
    {
        get => Pick(CurrencyChoices, options.Currency);
        set { options = options with { Currency = value?.Id ?? "" }; SearchAgain(); }
    }

    public Choice StatusChoice
    {
        get => Pick(StatusChoices, options.Status);
        set { options = options with { Status = value?.Id ?? "securable" }; SearchAgain(); }
    }

    public Choice ListedChoice
    {
        get => Pick(ListedChoices, options.Listed);
        set { options = options with { Listed = value?.Id ?? "" }; SearchAgain(); }
    }

    public Choice RarityChoice
    {
        get => Pick(RarityChoices, options.Rarity);
        set { options = options with { Rarity = value?.Id ?? "" }; SearchAgain(); }
    }

    // The choice of a list by the option's id; the first when nothing is set.
    private static Choice Pick(IReadOnlyList<Choice> choices, string id) =>
        choices.FirstOrDefault(choice => choice.Id == id) ?? choices[0];

    private static IReadOnlyList<(string Id, string Name)> Choices(params string[] names)
    {
        (string, string)[] ids = [("", ""), ("", "exalted_divine"), ("exalted", ""), ("divine", "chaos"), ("chaos", "regal"), ("vaal", "alch"),
            ("transmute", "aug"), ("annul", "mirror"), ("1hour", "3hours"), ("12hours", "1day"), ("3days", "1week"), ("2weeks", "1month")];
        // The ids of the site, by the order the names come in.
        string[] byName =
        [
            "", "exalted_divine", "exalted", "divine", "chaos", "regal", "vaal", "alch", "transmute", "aug", "annul", "mirror",
            "securable", "available", "online", "any",
            "", "1hour", "3hours", "12hours", "1day", "3days", "1week", "2weeks", "1month", "2months",
            "", "normal", "magic", "rare", "nonunique", "unique",
        ];
        var all = names.Select((name, index) => (Id: byName[index], Name: ForkTexts.Get(name))).ToList();
        all.Reverse();
        return all;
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

    // The search mode the toggles show: "quick", "broad" or "base".
    private string selectedMode = "quick";

    public string SelectedMode
    {
        get => selectedMode;
        private set => SetProperty(ref selectedMode, value);
    }

    // The lines with the selection of a preset. The quick price asks for the exact numbers,
    // the broad one ten percent under them, the craft base the exact ones of the raw lines.
    private void Take(Preset preset, string mode)
    {
        var percent = mode switch { "broad" => 10, _ => 0 };
        Show(StatRules.WithPreset(Item, Stats, percent, preset), keepSelection: false);
        EstimateSignals();
        SelectedMode = mode;
    }

    private int Percent => int.TryParse(range.Trim(), out var parsed) ? Math.Clamp(parsed, 0, 90) : 10;

    private void Show(IReadOnlyList<StatRow> lines, bool keepSelection)
    {
        // What was chosen stays chosen when only the ranges change; a preset chooses anew.
        // Lines of one text may be two (two alike runes): the last one's state stands.
        var chosen = keepSelection
            ? Rows.GroupBy(row => (row.Stat.Type, row.Stat.Text)).ToDictionary(group => group.Key, group => group.Last().Selected)
            : null;
        all = lines;
        // What the user typed by hand stands over the mode's tolerance: carried over to the
        // new rows of the same line.
        var typed = Rows.Where(row => row.MinTouched || row.MaxTouched)
            .GroupBy(row => (row.Stat.Type, row.Stat.Text)).ToDictionary(group => group.Key, group => group.Last());
        Rows.Clear();
        // The rows read top down as the game shows them: the base numbers first, then the
        // implicits, the prefixes, the suffixes - and the totals last. The order of the
        // search is not touched: the same lines go into it, hidden ones included.
        var heads = new List<PriceCheckRow>();
        var mods = new List<PriceCheckRow>();
        var totals = new List<PriceCheckRow>();
        foreach (var pair in lines.Select((line, index) => (line, index)).OrderBy(pair => Rank(pair.line) * 1000 + pair.index)
                     .Where(pair => ShowHidden || !pair.line.Hidden))
        {
            var row = new PriceCheckRow(pair.line);
            if (chosen is not null && chosen.TryGetValue((pair.line.Type, pair.line.Text), out var selected))
                row.Selected = selected;
            if (typed.TryGetValue((pair.line.Type, pair.line.Text), out var old))
            {
                if (old.MinTouched)
                    row.Min = old.Min;
                if (old.MaxTouched)
                    row.Max = old.Max;
            }
            row.PropertyChanged += RowChanged;
            Rows.Add(row);
            switch (Rank(pair.line))
            {
                case 0 or 1:
                    heads.Add(row);
                    break;
                case 4:
                    totals.Add(row);
                    break;
                default:
                    mods.Add(row);
                    break;
            }
        }
        HeadRows = heads;
        HeadRowsLeft = heads.Where((row, index) => index % 2 == 0).ToArray();
        HeadRowsRight = heads.Where((row, index) => index % 2 == 1).ToArray();
        ModRows = mods;
        TotalRows = totals;
        OnPropertyChanged(nameof(HeadRows));
        OnPropertyChanged(nameof(HeadRowsLeft));
        OnPropertyChanged(nameof(HeadRowsRight));
        OnPropertyChanged(nameof(ModRows));
        OnPropertyChanged(nameof(TotalRows));
        OnPropertyChanged(nameof(CanSearch));
        OnPropertyChanged(nameof(Range));
        OnPropertyChanged(nameof(HiddenToggleText));
    }

    // A field of a row changed: the validity of the whole search may have turned.
    private void RowChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(PriceCheckRow.Min) or nameof(PriceCheckRow.Max))
            OnPropertyChanged(nameof(CanSearch));
    }

    // The search stands until every row's numbers make sense.
    public bool CanSearch => !Rows.Any(row => row.Invalid);

    // Where a line stands in the list: the computed numbers, the implicits with the enchants,
    // the runes, the prefixes, the suffixes, the totals.
    private static int Rank(StatRow line) => line.Type switch
    {
        "pseudo" => line.Source == "Property" ? 0 : 5,
        "implicit" => 1,
        "enchant" => 1,
        "rune" => 2,
        "explicit" or "fractured" or "desecrated" or "crafted" =>
            line.TierLabel.StartsWith("S", StringComparison.Ordinal) ? 4 : 3,
        _ => 3,
    };

    // The item's own implicits, as the card's blue lines under the numbers.
    public IReadOnlyList<string> ImplicitLines { get; private set; } = [];

    // The card: the numbers of the head block, the damage a weapon does in a second, the
    // skills the item grants. Nothing for what the item does not have.
    private void MakeCard()
    {
        var rarity = Item.Rarity switch
        {
            ItemRarity.Unique => Frozen("#AF6025"),
            ItemRarity.Rare => Frozen("#FFFF77"),
            ItemRarity.Magic => Frozen("#8888FF"),
            _ => Frozen("#FFFFFF"),
        };
        var defence = Frozen("#8888FF");
        var white = Frozen("#FFFFFF");
        var lines = new List<CardLine>
        {
            // The rarity alone: the item level, the required level, the quality and the
            // sockets are the head's own filter rows now (HeadRows), clickable with their
            // bounds - no duplication.
            new(ForkTexts.Get("PcCardRarity"), ForkTexts.Get("PcRarity" + Item.Rarity), rarity),
        };
        // The defences and the weapon's numbers are no card lines: they are the head's own
        // filter rows (HeadRows), clickable, with their bounds.
        if (Item.CraftedCount > 0)
            lines.Add(new CardLine(ForkTexts.Get("PcCraftedLabel"), ForkTexts.Get("PcCrafted", Item.CraftedCount), Frozen("#88AFFF"), true));
        foreach (var skill in Item.Implicits.Concat(Item.Explicits).Concat(Item.Enchants)
                     .Where(mod => mod.Text.StartsWith("Grants Skill", StringComparison.Ordinal)))
            lines.Add(new CardLine(ForkTexts.Get("PcCardGranted"), skill.Text["Grants Skill:".Length..].Trim(), Frozen("#88AFFF"), true));
        CardLines = lines;
        ImplicitLines = [.. Item.Implicits.Select(mod => mod.Text)];
        OnPropertyChanged(nameof(CardLines));
        OnPropertyChanged(nameof(ImplicitLines));
    }

    private static Brush Frozen(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }

    private static string Shown(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    // What the item's own tiers say of the estimate: the top tiers raise it, the last ones
    // lower it. A plain reckoning of our own - no prices per mod are known here (FORK.md).
    private void EstimateSignals()
    {
        var tiers = all.Where(line => (line.Type is "explicit" or "fractured" or "desecrated" or "crafted")
            && !line.Hidden && line.TierLabel.Length > 1).ToList();
        var raising = tiers.Where(line => line.TierLabel[1..] is "1" or "2")
            .OrderBy(line => line.TierLabel).Take(4).ToList();
        Raises = [.. raising.Select(line => new EstimateSignal(line.Text, line.TierLabel[1..] == "1" ? "×1.10" : "×1.05"))];
        Lowers = [.. tiers.Where(line => line.TierLabel[1..] is "7" or "8")
            .OrderByDescending(line => line.TierLabel).Take(3)
            .Select(line => new EstimateSignal(line.Text, "×0.95"))];
        suggested = [.. raising.Select(line => (line.Type, line.Text))];
        OnPropertyChanged(nameof(Raises));
        OnPropertyChanged(nameof(Lowers));
        OnPropertyChanged(nameof(HasRaises));
        OnPropertyChanged(nameof(HasLowers));
    }

    private void SearchAgain() => _ = SearchAsync();

    public async Task SearchAsync()
    {
        // What is not equipment, not a jewel and not unique is poe.ninja's to say: no rolls
        // to tell apart, and the answer stands there at once.
        if (NinjaPrice is { } ninja)
        {
            Status = ForkTexts.Get("PcNinjaPrice", ninja);
            return;
        }
        // A closed unique of a base with more than one: nothing is asked of the trade until the
        // player picks which unique it is - the picker's grid says what is waited for.
        if (Picking && options.Pick.Length == 0 && choices.Count > 0)
        {
            Status = ForkTexts.Get("PcUnidPick");
            return;
        }
        searching?.Cancel();
        searching?.Dispose();
        searching = new CancellationTokenSource();
        var token = searching.Token;
        Status = ForkTexts.Get("PcSearching");
        try
        {
            // The hidden lines go into the search too: the rules keep them for a reason.
            var taken = Rows.Where(row => !row.Hidden).Select(row => row.Taken())
                .Concat(all.Where(line => line.Hidden && line.Selected)).ToArray();
            var found = await Search(StatRules.Query(Item, taken, options), token);
            if (token.IsCancellationRequested)
                return; // a newer search took over; it tells what came of it
            Apply(found);
        }
        catch (OperationCanceledException)
        {
            // A newer search took over; it tells what came of it.
        }
    }

    // What the search said: the listings of the answer, its id (the trade site opens by it),
    // the estimate out of the priced listings, and the line of the status. The window
    // thread's to call.
    public void Apply(PriceSearch found)
    {
        // A closed unique the book knew nothing about: the search was only the way to learn
        // the base's uniques. The picker's grid is built out of the answer, and nothing of the
        // prices is shown - the pick is what is searched closed.
        if (Picking && options.Pick.Length == 0 && found.Listings.Any(listing => listing.Name is { Length: > 0 }))
        {
            Listings.Clear();
            HasListings = false;
            HasResults = false;
            SearchId = found.SearchId;
            choices = [.. found.Listings
                .Where(listing => listing.Name is { Length: > 0 })
                .GroupBy(listing => listing.Name, StringComparer.Ordinal)
                .Select(group => new UniqueChoice(group.Key, group.Key, group.First().Icon))];
            OnPropertyChanged(nameof(UniqueChoices));
            OnPropertyChanged(nameof(ShowUniqueChoices));
            Status = ForkTexts.Get("PcUnidPick");
            return;
        }
        HasResults = true;
        Listings.Clear();
        foreach (var listing in found.Listings)
            Listings.Add(new PriceCheckListing(listing));
        HasListings = Listings.Count > 0;
        OnPropertyChanged(nameof(HasResults));
        OnPropertyChanged(nameof(HasListings));
        SearchId = found.SearchId;
        Estimate(found.Listings);
        UseHeaderIcon();
        Status = found.Problem is { } problem
            ? ForkTexts.Get("PcFailed", problem)
            : found.Total == 0 ? ForkTexts.Get("PcNoListings") : ForkTexts.Get("PcResults", found.Listings.Count, found.Total);
    }

    // The middle price of the currency most of the priced listings are in, the spread, and
    // how much to trust it: by the count of the sample alone - eight and more are High, four
    // Medium, fewer Low.
    private void Estimate(IReadOnlyList<PriceListing> listings)
    {
        var priced = listings.Where(listing => listing.Amount is { } && listing.Currency is { Length: > 0 })
            .Select(listing => (listing.Amount!.Value, listing.Currency!)).ToArray();
        var currency = priced.GroupBy(listing => listing.Item2)
            .OrderByDescending(group => group.Count()).FirstOrDefault();
        if (currency is not { } group || group.Count() < 2)
        {
            EstimatePrice = EstimateRange = EstimateReliability = "";
            EstimateCurrency = "";
            EstimateReliabilityBrush = Frozen("#7CC06A");
            OnPropertyChanged(nameof(HasEstimate));
            OnPropertyChanged(nameof(EstimatePrice));
            OnPropertyChanged(nameof(EstimateCurrency));
            OnPropertyChanged(nameof(EstimateRange));
            OnPropertyChanged(nameof(EstimateReliability));
            OnPropertyChanged(nameof(EstimateReliabilityBrush));
            return;
        }
        var values = group.Select(listing => listing.Item1).OrderBy(value => value).ToArray();
        var middle = values.Length % 2 == 1 ? values[values.Length / 2] : (values[values.Length / 2 - 1] + values[values.Length / 2]) / 2m;
        EstimatePrice = "≈ " + middle.ToString("0.##", CultureInfo.CurrentCulture);
        EstimateCurrency = group.Key;
        EstimateRange = ForkTexts.Get("PcEstimateRange", values[0].ToString("0.##", CultureInfo.CurrentCulture),
            values[^1].ToString("0.##", CultureInfo.CurrentCulture), Short(group.Key));
        var level = values.Length >= 8 ? "PcReliabilityHigh" : values.Length >= 4 ? "PcReliabilityMedium" : "PcReliabilityLow";
        EstimateReliability = ForkTexts.Get("PcEstimateReliability", ForkTexts.Get(level));
        EstimateReliabilityBrush = Frozen(level == "PcReliabilityHigh" ? "#7CC06A" : level == "PcReliabilityMedium" ? "#E0A44F" : "#C0392B");
        OnPropertyChanged(nameof(HasEstimate));
        OnPropertyChanged(nameof(EstimatePrice));
        OnPropertyChanged(nameof(EstimateCurrency));
        OnPropertyChanged(nameof(EstimateRange));
        OnPropertyChanged(nameof(EstimateReliability));
        OnPropertyChanged(nameof(EstimateReliabilityBrush));
    }

    // The currency's name, cut the way the estimate line shows it: the last word ("Orb").
    private static string Short(string currency)
    {
        var words = currency.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return words.Length > 1 ? words[^1].ToLowerInvariant() : currency.ToLowerInvariant();
    }
}
