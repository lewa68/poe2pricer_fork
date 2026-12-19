using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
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
    private Point? lastOrigin;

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

    // Where the price check window's results have come back: the view turns down to them.
    private void ModelChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PriceCheckModel.HasResults))
        {
            ListingPopup.IsOpen = false;
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, () => RootScroll.ScrollToEnd());
        }
    }

    // Shows the item - the model's lines are made by Open already - beside the cursor within
    // the game's client area, or where the window was last dropped (PriceCheckPlace), and
    // looks for its listings (not when the answer is already in the model: the render path).
    public void ShowFor(PriceCheckModel model, Point cursor, bool search = true, nint gameWindow = 0)
    {
        if (shown is not null)
        {
            shown.CloseAsked -= Hidden;
            shown.PropertyChanged -= ModelChanged;
        }
        shown = model;
        model.CloseAsked += Hidden;
        model.PropertyChanged += ModelChanged;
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
        ListingPopup.IsOpen = false;
    }

    private void Hidden() => CloseIt();

    // The hovered listing shows the item's own frame in the popup, always at the same fixed
    // place: right of the whole window, over the game. The popup is a window of its own:
    // with the game in front it would hide behind it, so its own window is made topmost
    // while it stands.
    private void ListingEnter(object sender, MouseEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: PriceCheckListing listing } && listing.HasFrame)
        {
            ListingPopup.DataContext = listing;
            ListingPopup.PlacementTarget = RootScroll;
            ListingPopup.Placement = System.Windows.Controls.Primitives.PlacementMode.Right;
            ListingPopup.VerticalOffset = 40;
            ListingPopup.IsOpen = true;
        }
    }

    private void ListingOpened(object? sender, EventArgs e)
    {
        if (ListingPopup.Child is null ||
            System.Windows.PresentationSource.FromVisual(ListingPopup.Child) is not System.Windows.Interop.HwndSource source)
            return;
        SetWindowLongPtrW(source.Handle, -20, GetWindowLongPtrW(source.Handle, -20) | 0x8); // WS_EX_TOPMOST
    }

    private void ListingLeave(object sender, MouseEventArgs e)
    {
        // Unconditionally: the frame lives only while the cursor is on the listing's row.
        ListingPopup.IsOpen = false;
    }

    private void FrameLeave(object sender, MouseEventArgs e)
    {
        if (!ListingPopup.IsMouseOver)
            ListingPopup.IsOpen = false;
    }

    [DllImport("user32.dll")]
    private static extern nint GetWindowLongPtrW(nint hwnd, int index);

    [DllImport("user32.dll")]
    private static extern nint SetWindowLongPtrW(nint hwnd, int index, nint value);

    // A click into a bound field must not tick the row over (the click bubbles to the row's
    // own binding) - and a field the user starts typing in takes the row into the search.
    private void BoundsInput(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (sender is FrameworkElement { DataContext: PriceCheckRow row } && row.Searchable && !row.Selected)
            row.Selected = true;
    }

    // The game's window becomes the owner: the overlay is bound to it - above it alone, gone
    // with it.
    private void Own()
    {
        if (game != 0 && new WindowInteropHelper(this).Owner != game)
            new WindowInteropHelper(this).Owner = game;
    }

    // The head is where the window is dragged by; where it is dropped is where the price
    // check comes back the next time, on the screen as it was left (PriceCheckPlace keeps
    // the screen place in pixels).
    private void Drag(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState != MouseButtonState.Pressed)
            return;
        follow.IsEnabled = false;
        DragMove();
        var dropped = InPixels(new Point(Left, Top));
        PriceCheckPlace.Save(dropped.X, dropped.Y);
        if (game != 0)
        {
            Client(out _, out var at);
            lastOrigin = AtDips(at.X, at.Y);
            follow.IsEnabled = true;
        }
    }

    // Where the window comes up: where it was last dropped on the screen, or beside the
    // cursor when it was never moved - folded back into the game's client area when there
    // is a game, into the work area of the monitor when there is none.
    private void Place(Point cursor)
    {
        var height = ActualHeight > 0 ? ActualHeight : 420;
        var kept = PriceCheckPlace.Load();
        var point = kept is { } place ? InDips(new Point(place.Left, place.Top)) : new Point(cursor.X + 18, cursor.Y + 18);
        if (game != 0 && Client(out var area, out var at) && PresentationSource.FromVisual(this)?.CompositionTarget is { } source)
        {
            var origin = AtDips(at.X, at.Y, source);
            var size = AtDips(area.Width, area.Height, source);
            Left = Math.Clamp(point.X, origin.X + 4, Math.Max(origin.X + 4, origin.X + size.X - Width - 8));
            Top = Math.Clamp(point.Y, origin.Y + 4, Math.Max(origin.Y + 4, origin.Y + size.Y - height - 8));
            lastOrigin = origin;
            return;
        }
        var frame = Work(new POINT { X = (int)point.X, Y = (int)point.Y });
        Left = Math.Clamp(point.X, frame.Left, Math.Max(frame.Left, frame.Right - Width - 8));
        Top = Math.Clamp(point.Y, frame.Top, Math.Max(frame.Top, frame.Bottom - height - 8));
    }

    // The game's window moved: the overlay moves by the same shift and stays folded into
    // the client area. The shift is in the window's units, whatever the screen's DPI is.
    private void FollowTheGame()
    {
        if (!IsVisible || !Client(out var area, out var at) || PresentationSource.FromVisual(this)?.CompositionTarget is not { } source)
            return;
        var origin = AtDips(at.X, at.Y, source);
        if (lastOrigin is { } was)
        {
            Left += origin.X - was.X;
            Top += origin.Y - was.Y;
        }
        lastOrigin = origin;
        var height = ActualHeight > 0 ? ActualHeight : 420;
        var size = AtDips(area.Width, area.Height, source);
        Left = Math.Clamp(Left, origin.X + 4, Math.Max(origin.X + 4, origin.X + size.X - Width - 8));
        Top = Math.Clamp(Top, origin.Y + 4, Math.Max(origin.Y + 4, origin.Y + size.Y - height - 8));
    }

    // The screen point in the window's units (DIPs), by the composition of the screen the
    // window is on.
    private Point AtDips(int x, int y, CompositionTarget? target = null) =>
        (target ?? PresentationSource.FromVisual(this)?.CompositionTarget) is { } composition
            ? composition.TransformFromDevice.Transform(new Point(x, y))
            : new Point(x, y);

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
