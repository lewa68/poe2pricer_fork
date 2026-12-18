using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Poe2Pricer.Core;
using Poe2Pricer.Core.Fork;
using Poe2Pricer.Ui.Fork;

namespace Poe2Pricer.Check;

// The Fork tab (FORK.md). It is made from its XAML with the program's look: a style it could
// not find would take the whole program window down with it. Laid out and drawn without a
// window; FORK_TAB_PICTURE=<file> keeps the picture to look at.
public static class ForkTabCheck
{
    [Fact]
    public static void TheTabIsMadeAndDrawn()
    {
        ForkFolder.With(() => OnUiThread(() =>
        {
            var tab = new ForkTab();
            That.True(tab.DataContext is ForkTabModel { Commands.Count: 1 }, "the tab holds its model, with the one default chat command");
            Draw(tab);
        }));
    }

    [Fact]
    public static void TheModelRefusesWhatDoesNotWork()
    {
        ForkFolder.With(() =>
        {
            var model = new ForkTabModel(new ForkSettings(), new Settings { ToggleKey = "Alt+F" });
            That.True(model.Collect() is { ChatCommands.Count: 1 }, "the default row is taken as it is");
            model.Commands.Add(new ChatCommandModel("", "F6"));
            That.Null(model.Collect(), "a row without a command");
            That.Equal(ForkTexts.Get("ProblemEmptyCommand"), model.Problem, "and says what is the matter");

            model.Commands[1].Text = "/global 5";
            model.Commands[1].Key = "Alt+F";
            That.Null(model.Collect(), "the key the program has taken (Alt+F toggles the overlay)");
            That.Equal(ForkTexts.Get("ProblemKeyTaken", "Alt+F"), model.Problem);

            model.Commands[1].Key = "Ctrl+Shift+F6";
            model.Commands[0].Key = "Ctrl+Shift+F6";
            That.Null(model.Collect(), "the key of another row");

            model.Commands[0].Key = "no key at all";
            That.Null(model.Collect(), "a key that cannot be read");
            That.Equal(ForkTexts.Get("ProblemKey", "/hideout"), model.Problem);

            model.Commands[0].Key = "F5";
            That.True(model.Collect() is { ChatCommands: [{ Key: "F5" }, { Key: "Ctrl+Shift+F6", Text: "/global 5" }] }, "rows that work are taken, their keys as they are stored");
            That.Equal("", model.Problem);
        });
    }

    [Fact]
    public static void SavingWithTheFootsSaveWritesTheFileAndTellsTheProgram()
    {
        ForkFolder.With(() =>
        {
            var model = new ForkTabModel(new ForkSettings(), new Settings());
            model.Commands[0].Key = "Ctrl+Alt+H";
            var told = 0;
            ForkSettings.Changed += () => told++;
            That.Null(model.SaveWithProgram(), "what works is saved, with no problem to tell");
            That.Equal(1, told, "the running program is told");
            That.Equal(new ChatCommand("Ctrl+Alt+H", "/hideout"), ForkSettings.Load(out _).ChatCommands.Single(), "stored the way the hook reads it");

            model.Commands[0].Text = "/exit";
            model.Commands.Add(new ChatCommandModel("", ""));
            That.Equal(ForkTexts.Get("ProblemEmptyCommand"), model.SaveWithProgram(), "what does not work is named, not saved");
            That.Equal(1, told, "and the program is not told");
            That.Equal(new ChatCommand("Ctrl+Alt+H", "/hideout"), ForkSettings.Load(out _).ChatCommands.Single(), "what was saved before stands");

            model.Commands[1].Key = "F6";
            model.Commands[1].Text = "/global 5";
            That.Equal("", model.Problem, "a change clears what was refused");
        });
    }

    [Fact]
    public static void TheTextsFollowTheLanguage()
    {
        var before = Texts.Language;
        try
        {
            Texts.Language = "en";
            var english = ForkTexts.Get("GroupChat");
            Texts.Language = "ru";
            var russian = ForkTexts.Get("GroupChat");
            That.Equal("Chat commands", english);
            That.Equal("Команды чата", russian);
        }
        finally
        {
            Texts.Language = before;
        }
    }

    private static void OnUiThread(Action what)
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

    // Measured, arranged and drawn as a window would have it, on the window's background
    // (the tab brings none of its own).
    private static void Draw(ForkTab tab)
    {
        const int Width = 800, Height = 240;
        var place = new Border { Background = (Brush)tab.FindResource("Back"), Child = tab, Width = Width, Height = Height };
        place.Measure(new Size(Width, Height));
        place.Arrange(new Rect(0, 0, Width, Height));
        place.UpdateLayout();
        That.True(tab.ActualHeight > 100, $"the tab has its height ({tab.ActualHeight})");
        var picture = new RenderTargetBitmap(Width, Height, 96, 96, PixelFormats.Pbgra32);
        picture.Render(place);
        if (Environment.GetEnvironmentVariable("FORK_TAB_PICTURE") is { Length: > 0 } file)
        {
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(picture));
            using var stream = File.Create(file);
            encoder.Save(stream);
        }
    }
}
