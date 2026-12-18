using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Poe2Pricer.Core.Fork;
using Poe2Pricer.Core.PriceCheck;

namespace Poe2Pricer.Ui.Fork;

// The price check window: the view of PriceCheckModel. An overlay of the game's own window:
// owned by it (so it stands over the game alone, not over everything, and hides when the
// game hides), anchored to the game's client area - where it was dragged is where it comes
// back, by the game's left top corner (PriceCheckPlace) - and following the game when its
// window moves. Without a game (the render, the checks) it is a plain window at the cursor.
// Shown without taking the focus from the game.
public partial class PriceCheckWindow : Window
{
    private PriceCheckModel? shown;
    private nint game;
    private nint handle;
    private readonly DispatcherTimer follow;
    private (double X, double Y)? anchor;

    public PriceCheckWindow()
    {
        InitializeComponent();
        // Esc closes while the window has the focus; in the game the program closes it.
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                shown?.CloseCommand.Execute(null);
                e.Handled = true;
            }
        };
        SourceInitialized += (_, _) => handle = new WindowInteropHelper(this).Handle;
        follow = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(250) };
        follow.Tick += (_, _) => FollowTheGame();
    }

    public bool IsOpen => IsVisible;

    // The window's own handle, for the click that closes it from the game (PriceCheckFlow).
    public nint Handle => handle;

    // Whether the point of the screen lies on this window or one of its children: the click
    // elsewhere in the game closes the overlay. Any thread's to ask: plain Win32, no
    // dependency property is touched.
    public bool Covers(int x, int y)
    {
        if (handle == 0)
            return true; // nothing to check against: never the reason to close
        var at = new POINT { X = x, Y = y };
        var under = WindowFromPoint(at);
        return under == handle || IsChild(handle, under);
    }

    // Shows the item - the model's lines are made by Open already - beside the cursor within
    // the game's client area, or where the window was last dropped (PriceCheckPlace), and
    // looks for its listings (not when the answer is already in the model: the render path).
    public void ShowFor(PriceCheckModel model, Point cursor, bool search = true, nint gameWindow = 0)
    {
        if (shown is not null)
            shown.CloseAsked -= Hidden;
        shown = model;
        model.CloseAsked += Hidden;
        DataContext = model;
        game = gameWindow;
        Place(cursor);
        if (!IsVisible)
            Show();
        Own();
        follow.IsEnabled = game != 0;
        if (search)
            _ = model.SearchAsync();
    }

    public void CloseIt()
    {
        if (IsVisible)
            Hide();
        follow.IsEnabled = false;
    }

    private void Hidden() => CloseIt();

    // The game's window becomes the owner: the overlay is bound to it - above it alone, gone
    // with it.
    private void Own()
    {
        if (game != 0 && new WindowInteropHelper(this).Owner != game)
            new WindowInteropHelper(this).Owner = game;
    }

    // The head is where the window is dragged by; where it is dropped is where the price
    // check comes back the next time - by the game's corner when it stood on the game.
    private void Drag(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState != MouseButtonState.Pressed)
            return;
        follow.IsEnabled = false;
        DragMove();
        var dropped = InPixels(new Point(Left, Top));
        if (game != 0 && Client(out var area, out var at))
        {
            anchor = (dropped.X - at.X, dropped.Y - at.Y);
            PriceCheckPlace.Save(dropped.X, dropped.Y, anchor.Value.X, anchor.Value.Y);
        }
        else
        {
            anchor = null;
            PriceCheckPlace.Save(dropped.X, dropped.Y);
        }
        if (game != 0)
            follow.IsEnabled = true;
    }

    // Where the window comes up: where it was dropped - relative to the game's client area
    // when it was dropped on one - or beside the cursor within the client area, or beside
    // the cursor on the work area of its monitor when there is no game. Either way wholly
    // where it can be seen.
    private void Place(Point cursor)
    {
        var height = ActualHeight > 0 ? ActualHeight : 420;
        var kept = PriceCheckPlace.Load();
        if (game != 0 && Client(out var area, out var at))
        {
            var point = kept is { RelLeft: { } left, RelTop: { } top }
                ? new Point(at.X + left, at.Y + top)
                : new Point(cursor.X + 18, cursor.Y + 18);
            Left = Math.Clamp(point.X, at.X + 4, Math.Max(at.X + 4, at.X + area.Width - Width - 8));
            Top = Math.Clamp(point.Y, at.Y + 4, Math.Max(at.Y + 4, at.Y + area.Height - height - 8));
            anchor = (Left - at.X, Top - at.Y);
            return;
        }
        if (kept is { } place)
        {
            var saved = InDips(new Point(place.Left, place.Top));
            var frame = Work(new POINT { X = (int)saved.X, Y = (int)saved.Y });
            Left = Math.Clamp(saved.X, frame.Left, Math.Max(frame.Left, frame.Right - Width - 8));
            Top = Math.Clamp(saved.Y, frame.Top, Math.Max(frame.Top, frame.Bottom - height - 8));
            return;
        }
        var beside = Work(new POINT { X = (int)cursor.X, Y = (int)cursor.Y });
        Left = Math.Clamp(cursor.X + 18, beside.Left, Math.Max(beside.Left, beside.Right - Width - 8));
        Top = Math.Clamp(cursor.Y + 18, beside.Top, Math.Max(beside.Top, beside.Bottom - height - 8));
    }

    // The game moved: the window stands where it stood on the game, by the client area's
    // corner, folded back in when the game became smaller.
    private void FollowTheGame()
    {
        if (!IsVisible || anchor is not { } kept)
            return;
        if (!Client(out var area, out var at))
            return;
        var height = ActualHeight > 0 ? ActualHeight : 420;
        Left = Math.Clamp(at.X + kept.X, at.X + 4, Math.Max(at.X + 4, at.X + area.Width - Width - 8));
        Top = Math.Clamp(at.Y + kept.Y, at.Y + 4, Math.Max(at.Y + 4, at.Y + area.Height - height - 8));
    }

    // The game's client area on the screen: its place (at) and its size (area), in screen
    // pixels.
    private bool Client(out SIZE area, out POINT at)
    {
        area = default;
        at = default;
        if (game == 0 || !GetClientRect(game, out var rect) || !ClientToScreen(game, ref at))
            return false;
        area = new SIZE { Width = rect.Right - rect.Left, Height = rect.Bottom - rect.Top };
        return area.Width > 0 && area.Height > 0;
    }

    // The work area (without the task bar) of the monitor the point is on.
    private static FRAME Work(POINT point)
    {
        var info = new MONITORINFO { Size = Marshal.SizeOf<MONITORINFO>() };
        GetMonitorInfo(MonitorFromPoint(point, 2 /* MONITOR_DEFAULTTONEAREST */), ref info);
        return info.Work;
    }

    // The kept place is in screen pixels; the window's Left and Top are in its own units
    // (DIPs), which are pixels at 100 % and scale with the DPI of the screen the window is on.
    private Point InPixels(Point dips) =>
        PresentationSource.FromVisual(this)?.CompositionTarget is { } source ? source.TransformToDevice.Transform(dips) : dips;

    private Point InDips(Point pixels)
    {
        if (PresentationSource.FromVisual(this)?.CompositionTarget is { } source)
            return source.TransformFromDevice.Transform(pixels);
        // Before the window was ever shown there is no source to ask: the system's DPI stands
        // in (the place becomes exact with the next drag, which writes it anew).
        var dpi = GetDpiForSystem();
        return dpi <= 96 ? pixels : new Point(pixels.X * 96 / dpi, pixels.Y * 96 / dpi);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X, Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SIZE
    {
        public int Width, Height;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FRAME
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int Size;
        public FRAME Monitor, Work;
        public uint Flags;
    }

    [DllImport("user32.dll")]
    private static extern nint MonitorFromPoint(POINT point, uint flags);

    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfo(nint monitor, ref MONITORINFO info);

    [DllImport("user32.dll")]
    private static extern int GetDpiForSystem();

    [StructLayout(LayoutKind.Sequential)]
    private struct CLIENTRECT
    {
        public int Left, Top, Right, Bottom;
    }

    [DllImport("user32.dll")]
    private static extern bool GetClientRect(nint hwnd, out CLIENTRECT rect);

    [DllImport("user32.dll")]
    private static extern bool ClientToScreen(nint hwnd, ref POINT point);

    [DllImport("user32.dll")]
    private static extern nint WindowFromPoint(POINT point);

    [DllImport("user32.dll")]
    private static extern bool IsChild(nint parent, nint window);
}
