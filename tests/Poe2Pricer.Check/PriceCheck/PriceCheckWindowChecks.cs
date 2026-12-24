using Poe2Pricer.Core.Fork;
using Poe2Pricer.Core.PriceCheck;
using Poe2Pricer.Ui.Fork;

namespace Poe2Pricer.Check;

// The price check window (FORK.md): made from its XAML with the program's look - a resource
// it could not find would be seen here - and laid out from the rules' lines. Drawn without
// being shown; FORK_PICTURE=<file> keeps the picture to look at. Where it comes up is the
// place its head was last dropped at (PriceCheckPlace), or beside the cursor without one.
public static class PriceCheckWindowChecks
{
    [Fact]
    public static void TheWindowIsDrawnWithTheItemsLines()
    {
        ForkFolder.With(() => RunOnTheWindowThread(() =>
        {
            var model = ModelOfTheRing();
            var window = new PriceCheckWindow();
            window.ShowFor(model, new System.Windows.Point(40, 40));
            try
            {
                That.True(window.IsOpen, "the window is shown");
                That.True(model.Rows.Count >= 4, $"the item's lines are in the window ({model.Rows.Count})");
                That.Equal(37, asked?.Total, "the search was asked for by itself");
                That.Equal(3, model.Listings.Count, "the listings are shown");
                That.True(model.HasEstimate, "the priced listings give an estimate");
                That.Equal("≈ 14", model.EstimatePrice, "the middle price of the currency most of them are in");
                That.Equal("Divine Orb", model.EstimateCurrency);
                That.True(model.EstimateReliability.Contains("Low"), "two listings are a small sample");
                That.True(model.CardLines.Count >= 1, "the card says the rarity");
                That.True(model.HeadRows.Any(row => row.Text == "Item Level: 68"), "the item level is a clickable filter row of the head");
                window.UpdateLayout();
                if (Environment.GetEnvironmentVariable("FORK_PICTURE") is { Length: > 0 } file)
                    Write(window, file);
            }
            finally
            {
                window.Close();
            }
        }));
    }

    [Fact]
    public static void TheWindowComesBackWhereItsHeadWasDropped()
    {
        ForkFolder.With(() => RunOnTheWindowThread(() =>
        {
            PriceCheckPlace.Save(900, 700);
            var window = new PriceCheckWindow();
            window.ShowFor(ModelOfTheRing(), new System.Windows.Point(120, 120));
            try
            {
                // The dropped place is in screen pixels and the window's is in DIPs: at any
                // DPI the two sit well apart, and the dropped one is far from beside the
                // cursor, where the window would come up without a place (the dropped one is
                // folded back into the work area when the screen is small: 244 on a 1024 px
                // one).
                That.True(window.Left > 200, $"the window comes back where it was left, not beside the cursor ({window.Left})");
                That.True(window.Top > 250, $"the window comes back where it was left, not beside the cursor ({window.Top})");
            }
            finally
            {
                window.Close();
            }
        }));
    }

    [Fact]
    public static void WithoutADroppedPlaceItComesUpBesideTheCursor()
    {
        ForkFolder.With(() => RunOnTheWindowThread(() =>
        {
            var window = new PriceCheckWindow();
            window.ShowFor(ModelOfTheRing(), new System.Windows.Point(120, 120));
            try
            {
                That.True(window.Left > 120 && window.Left < 200, $"beside the cursor ({window.Left})");
                That.True(window.Top > 120 && window.Top < 200, $"beside the cursor ({window.Top})");
            }
            finally
            {
                window.Close();
            }
        }));
    }

    [Fact]
    public static void ATotalCanBeToggledOutOfTheSearch()    {
        ForkFolder.With(() => RunOnTheWindowThread(() =>
        {
            PriceQuery? asked = null;
            var stats = TradeStats.FromApi(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "trade-stats-sample.json")));
            var model = new PriceCheckModel
            {
                Item = SampleRing.Make(),
                Stats = stats,
                League = () => "Standard",
                Search = (query, _) =>
                {
                    asked = query;
                    return Task.FromResult(new PriceSearch(1, [], "search-1"));
                },
            };
            model.Open(10);
            var life = That.NotNull(model.Rows.FirstOrDefault(row => row.Text == "+75 total maximum Life"), "the life total is shown as a chip");
            That.True(life.Selected, "the total comes pre-selected");
            model.ToggleCommand.Execute(life);
            That.False(life.Selected, "a click on the chip unticks the total");
            model.SearchAsync().GetAwaiter().GetResult();
            That.NotNull(asked);
            That.False(asked!.Json.Contains("pseudo_total_life"), "the unticked total is out of the search");
            model.ToggleCommand.Execute(life);
            That.True(life.Selected, "a second click ticks it back");
            model.SearchAsync().GetAwaiter().GetResult();
            That.True(asked.Json.Contains("pseudo_total_life"), "and back into the search");
        }));
    }

    // The stackable currency: poe.ninja's price stands in the status at once, and the trade
    // is not asked at all.
    [Fact]
    public static void TheCurrencyIsPricedByNinjaWithoutAskingTheTrade()
    {
        ForkFolder.With(() => RunOnTheWindowThread(() =>
        {
            var stats = TradeStats.FromApi(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "trade-stats-sample.json")));
            var core = That.NotNull(ClipboardItemParser.Parse(ParserSamples.SoulCore), "the soul core");
            PriceQuery? asked = null;
            var model = new PriceCheckModel
            {
                Item = core,
                Stats = stats,
                League = () => "Standard",
                NinjaPrice = "1.5 ex",
                Search = (query, _) =>
                {
                    asked = query;
                    return Task.FromResult(new PriceSearch(1, [], "search-1"));
                },
            };
            model.Open(10);
            model.SearchAsync().GetAwaiter().GetResult();
            That.Null(asked, "the trade was not asked");
            That.True(model.Status.Contains("1.5 ex"), $"the ninja price is the status ({model.Status})");
        }));
    }

    // The unique's picture stands at the name once the listings carry it; an unidentified
    // unique has none there while it is not picked - the pictures then belong to the list of
    // the base's uniques, and the pick puts the picked one's picture at the name.
    [Fact]
    public static void TheUniqueCarriesItsPictureAtTheName()
    {
        ForkFolder.With(() => RunOnTheWindowThread(() =>
        {
            var stats = TradeStats.FromApi(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "trade-stats-sample.json")));
            var icon = "https://web.poecdn.com/gen/image/test.png";
            PriceSearch Found() => new(2,
            [
                new PriceListing("a", "Perandus Seal", "Gold Ring", 5, "Divine Orb", "seller", "Char", true, "@seller Hi", Icon: icon),
            ], "search-1");
            var identified = new PriceCheckModel
            {
                Item = SampleRing.Make() with { Rarity = ItemRarity.Unique, Name = "Perandus Seal", BaseType = "Gold Ring" },
                Stats = stats,
                League = () => "Standard",
                Search = (_, _) => Task.FromResult(Found()),
            };
            identified.Open(10);
            identified.SearchAsync().GetAwaiter().GetResult();
            That.NotNull(identified.HeaderIcon, "the identified unique's picture is at the name");

            var unid = new PriceCheckModel
            {
                Item = SampleRing.Make() with { Rarity = ItemRarity.Unique, Name = null, BaseType = "Gold Ring", Unidentified = true },
                Stats = stats,
                League = () => "Standard",
                Search = (_, _) => Task.FromResult(Found()),
            };
            unid.Open(10);
            unid.SearchAsync().GetAwaiter().GetResult();
            That.Null(unid.HeaderIcon, "an unidentified unique's head has no picture before the pick");
            // The closed unique says so: before the pick, and after it, that the prices are
            // the unidentified ones'.
            That.NotNull(unid.UnidentifiedNote, "the closed unique says it is closed");
            That.False(unid.UnidentifiedNote!.Contains('['), $"the note is a real text ({unid.UnidentifiedNote})");
            var before = unid.UnidentifiedNote;
            That.Equal(1, unid.UniqueChoices.Count, "the base's uniques stand in the picker's grid");
            unid.PickUniqueCommand.Execute(unid.UniqueChoices[0]);
            unid.SearchAsync().GetAwaiter().GetResult();
            That.NotNull(unid.HeaderIcon, "the picked unique's picture is at the name");
            That.True(unid.UnidentifiedNote != before, "after the pick the note says the prices are the unidentified ones'");
            That.Null(identified.UnidentifiedNote, "an identified unique says nothing of the kind");
        }));
    }

    // The picker's grid of a closed unique of a base with more than one: the base's uniques
    // laid out in the window, and nothing searched while none of them is picked.
    [Fact]
    public static void ThePickerGridOfAClosedUniqueIsDrawn()
    {
        ForkFolder.With(() => RunOnTheWindowThread(() =>
        {
            var stats = TradeStats.FromApi(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "trade-stats-sample.json")));
            var asked = 0;
            var model = new PriceCheckModel
            {
                Item = SampleRing.Make() with { Rarity = ItemRarity.Unique, Name = null, BaseType = "Shortsword", Unidentified = true },
                Stats = stats,
                League = () => "Standard",
                Search = (query, _) => { asked++; return Task.FromResult(new PriceSearch(1, [], "search-" + asked)); },
                BaseUniques =
                [
                    new UnidentifiedUnique("Redbeak", "Redbeak", ""),
                    new UnidentifiedUnique("Bluetongue", "Bluetongue", ""),
                ],
            };
            model.Open(10);
            var window = new PriceCheckWindow();
            window.ShowFor(model, new System.Windows.Point(40, 40));
            try
            {
                That.Equal(2, window.UniqueGrid.Items.Count, "the base's uniques stand in the picker's grid");
                That.True(window.UniqueGrid.Visibility == System.Windows.Visibility.Visible, "the grid is shown");
                window.UpdateLayout();
                That.Equal(0, asked, "nothing is searched while the unique is not picked");
                if (Environment.GetEnvironmentVariable("FORK_PICTURE") is { Length: > 0 } file)
                    Write(window, file);
            }
            finally
            {
                window.Close();
            }
        }));
    }

    private static PriceSearch? asked;

    // The model of the sample ring, with a search that answers at once.
    private static PriceCheckModel ModelOfTheRing()
    {
        var stats = TradeStats.FromApi(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "trade-stats-sample.json")));
        var item = SampleRing.Make();
        asked = null;
        var model = new PriceCheckModel
        {
            Item = item,
            Stats = stats,
            League = () => "Standard",
            Search = (query, _) =>
            {
                asked = new PriceSearch(37,
                [
                    new PriceListing("a", "Doom Coil", "Gold Ring", 12, "Divine Orb", "seller", "Char", true, "@seller Hi", 81, 20, DateTime.UtcNow - TimeSpan.FromHours(10)),
                    new PriceListing("b", "Grim Band", "Gold Ring", 16, "Divine Orb", "other", null, false, null),
                    new PriceListing("c", "", "Gold Ring", 340, "Chaos Orb", "third", "Three", false, "@third Hi"),
                ], "search-1");
                return Task.FromResult(asked);
            },
        };
        model.Open(10);
        return model;
    }

    private static void Write(System.Windows.Window window, string file)
    {
        // The frame is composed a beat after the layout asks for it: the dispatcher's idle
        // is when the composition has it all (PriceCheckRender waits the same way).
        window.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ContextIdle);
        var width = (int)Math.Ceiling(window.ActualWidth);
        var height = (int)Math.Ceiling(window.ActualHeight);
        var picture = new System.Windows.Media.Imaging.RenderTargetBitmap(width, height, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        picture.Render((System.Windows.Media.Visual)window.Content);
        var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(picture));
        using var stream = File.Create(file);
        encoder.Save(stream);
    }

    private static void RunOnTheWindowThread(Action what)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                what();
            }
            catch (Exception e)
            {
                failure = e;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null)
            throw failure;
    }
}
