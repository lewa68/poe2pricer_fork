using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Poe2Pricer.Core.Fork;
using Poe2Pricer.Core.Market;
using Poe2Pricer.Core.PriceCheck;
using Poe2Pricer.Ui;
using Poe2Pricer.Ui.Fork;

namespace Poe2Pricer.App.Fork;

// Fork: the price check while the program runs (FORK.md). The item comes from the clipboard.
// Ctrl+C - the key set by default - is the game's own copy of the item under the cursor: it
// is watched for while the game is in front. Any other combination is bound on the hook,
// which swallows it; then the item under the cursor is copied for the game, and the watch
// takes only that copy (a plain Ctrl+C pressed in the game is not the price check's key any
// more and stays the game's own). The same item asked again is asked anew - the prices are
// taken again; the window is closed by Esc or by a click in the game.
sealed class PriceCheckFlow : IDisposable
{
    // How often the clipboard and the Esc key are looked at.
    private const int WatchEvery = 30;

    // How long after the bound combination made the game copy its item the clipboard is
    // taken as the price check's own copy.
    private const int CopyWindow = 1500;

    private const uint EscapeKey = 0x1B;

    private const uint LeftButton = 0x01, RightButton = 0x02;

    private readonly Dispatcher ui;
    private readonly Func<bool> inGame;
    private readonly Func<string?> league;
    private readonly Func<PriceBook?> ninja;
    private readonly Func<string> gameLanguage;
    private readonly Action<string> tell;
    private readonly Action<string> log;
    private readonly PriceCheckClient client;
    private readonly CancellationTokenSource stop = new();
    private readonly PriceCheckWindow window = new();
    private bool escapeWas;
    private bool clickWas;
    private volatile bool listenAnyCopy = true;
    private long armedUntil;

    public PriceCheckFlow(Dispatcher ui, Func<bool> inGame, Func<string?> league, Func<PriceBook?> ninja, Func<string> gameLanguage, Action<string> tell, Action<string> log)
    {
        this.ui = ui;
        this.inGame = inGame;
        this.league = league;
        this.ninja = ninja;
        this.gameLanguage = gameLanguage;
        this.tell = tell;
        this.log = log;
        client = new PriceCheckClient(log);
        new Thread(Watch) { IsBackground = true, Name = "Fork price check" }.Start();
    }

    // The key combination set for the price check, when it copies the item itself.
    public void Bind(KeyboardHook keys, ForkSettings settings)
    {
        var listens = Listens(settings.PriceCheckKey);
        listenAnyCopy = listens;
        if (listens)
            return;
        try
        {
            keys.Bind(settings.PriceCheckKey, CopyForPriceCheck);
        }
        catch (Exception e) when (HotKey.Unreadable(e))
        {
            log($"Fork: the key \"{settings.PriceCheckKey}\" of the price check cannot be read; it is not bound.");
        }
    }

    // The bound combination: the game copies the item under the cursor for the price check,
    // and only that copy (within CopyWindow) is taken from the clipboard.
    private void CopyForPriceCheck()
    {
        // The press was accepted and the game is asked to copy: when no item is taken after
        // this line, the game copied nothing - the cursor was on nothing.
        log("Fork: the price check's key - the game is asked to copy the item under the cursor");
        Interlocked.Exchange(ref armedUntil, Environment.TickCount64 + CopyWindow);
        if (!ChatSender.Copy(log))
            Interlocked.Exchange(ref armedUntil, 0);
    }

    // Ctrl+C: the game copies by itself when the user presses it - nothing is bound, the
    // clipboard is listened to.
    internal static bool Listens(string key)
    {
        try
        {
            return HotKey.Parse(key) is { Ctrl: true, Alt: false, Shift: false, Key: Key.C };
        }
        catch (Exception e) when (HotKey.Unreadable(e))
        {
            return false;
        }
    }

    // Whether a clipboard text is an item at all: the price check starts from such a text only.
    internal static bool IsItem(string text) => text.StartsWith("Item Class:", StringComparison.Ordinal) || text.StartsWith("Rarity:", StringComparison.Ordinal);

    private void Watch()
    {
        uint sequence = 0;
        var fresh = true;
        while (!stop.IsCancellationRequested)
        {
            try
            {
                if (inGame())
                {
                    var now = GetClipboardSequenceNumber();
                    // What lies on the clipboard when the game comes in front is not taken:
                    // only a copy made in the game is.
                    if (fresh)
                    {
                        sequence = now;
                        fresh = false;
                    }
                    else if (now != sequence)
                    {
                        sequence = now;
                        // With Ctrl+C the game copies for itself and every copy is taken; with
                        // another key only the copy made right after it was pressed is.
                        var take = listenAnyCopy || Environment.TickCount64 <= Interlocked.Read(ref armedUntil);
                        if (take && !ChatSender.Busy && ClipboardText.Get() is { Length: > 0 } text && IsItem(text))
                        {
                            Interlocked.Exchange(ref armedUntil, 0);
                            // The price check has read the item: that entry is deleted from
                            // the clipboard (the very same text only - a copy the user has
                            // made since stays), so that no later command runs into it.
                            if (ClipboardText.Get() == text)
                                ClipboardText.Clear();
                            ui.InvokeAsync(() => Taken(text));
                        }
                    }
                    var escape = (GetAsyncKeyState(EscapeKey) & 0x8000) != 0;
                    if (escape && !escapeWas)
                        ui.InvokeAsync(window.CloseIt);
                    escapeWas = escape;
                    // A click in the game - on anything but the overlay itself - closes it,
                    // as the game's own price checks do.
                    var click = (GetAsyncKeyState(LeftButton) & 0x8000) != 0 || (GetAsyncKeyState(RightButton) & 0x8000) != 0;
                    if (click && !clickWas && window.Handle != 0)
                    {
                        GetCursorPos(out var at);
                        if (!window.Covers(at.X, at.Y))
                            ui.InvokeAsync(window.CloseIt);
                    }
                    clickWas = click;
                }
                else
                {
                    fresh = true;
                    escapeWas = false;
                    clickWas = false;
                }
                Thread.Sleep(WatchEvery);
            }
            catch (Exception e)
            {
                log($"Fork: the price check's watch: {e.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    // On the program's thread: the item is priced. The very same item asked again is priced
    // anew - the prices are taken again; the window is closed by Esc or by a click in the
    // game, never by the very key that opened it.
    private void Taken(string text)
    {
        log("Fork: the price check took " + (text.Split('\n').FirstOrDefault(line => line.StartsWith("Item Class:", StringComparison.Ordinal)) ?? text.Split('\n').FirstOrDefault() ?? "an item"));
        var item = ClipboardItemParser.Parse(text);
        // An unidentified unique is priced too: the base is known, and the window asks which
        // of the base's uniques it is - a grid to pick from, and the pick is searched closed.
        // Everything else unidentified has no stats to go by.
        if (item is null || (item.Unidentified && item.Rarity != ItemRarity.Unique))
            return;
        _ = ShowAsync(item, text);
    }

    private async Task ShowAsync(ClipboardItem item, string text)
    {
        PriceCheckModel model;
        try
        {
            var settings = ForkSettings.Load(out _);
            model = new PriceCheckModel
            {
                Item = item,
                Stats = await client.StatsAsync(),
                League = () => league() ?? "",
                Search = (query, token) => SearchAsync(query, token),
                NinjaPrice = NinjaPriceOf(item),
                BaseUniques = NinjaUniques.Of(ninja(), item, Poe2Pricer.Core.GameLanguage.Known(gameLanguage())),
            };
            model.PropertyChanged += (_, change) =>
            {
                // The tolerance the user typed is the one of the next price check.
                if (change.PropertyName == nameof(PriceCheckModel.Range) && int.TryParse(model.Range.Trim(), out var percent) && percent != settings.SearchRange)
                {
                    settings.SearchRange = Math.Clamp(percent, 0, 90);
                    settings.Save(tell: false);
                }
            };
            model.WhisperAsked += message =>
            {
                // The whisper goes to the game: the window gives way.
                window.CloseIt();
                _ = ChatSender.SendAsync(message, log);
            };
            model.CloseAsked += window.CloseIt;
            model.Open(settings.SearchRange);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException or IOException or UnauthorizedAccessException)
        {
            log($"Fork: the price check found no stat texts: {e.Message}");
            tell(ForkTexts.Get("PcNoStats", e.Message));
            return;
        }
        GetCursorPos(out var cursor);
        window.ShowFor(model, new Point(cursor.X, cursor.Y), search: true, Poe2Pricer.Core.GameCapture.FindGame());
    }

    private async Task<PriceSearch> SearchAsync(PriceQuery query, CancellationToken token)
    {
        if (league() is not { Length: > 0 } name)
            return PriceSearch.Refused(ForkTexts.Get("PcNoLeague"));
        return await client.SearchAsync(name, query, token);
    }

    // The price from poe.ninja for what is not equipment, not a jewel and not unique, or
    // null: the trade asks for it. The book is the ritual's own (poe.ninja is read while the
    // program runs); the name is taken in the language the client runs in.
    private string? NinjaPriceOf(ClipboardItem item) =>
        NinjaPrice.Of(ninja(), item, Poe2Pricer.Core.GameLanguage.Known(gameLanguage()));

    public void Dispose()
    {
        stop.Cancel();
        client.Dispose();
        window.Close();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X, Y;
    }

    [DllImport("user32.dll")]
    private static extern uint GetClipboardSequenceNumber();

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(uint key);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT point);
}
