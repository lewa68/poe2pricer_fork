using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using Poe2Pricer.Core.Fork;
using Poe2Pricer.Core.PriceCheck;

namespace Poe2Pricer.Ui.Fork;

// The price check window: the view of PriceCheckModel. Shown by the program where the cursor
// is when the price check's key is pressed - or where the window's head was last dropped
// (PriceCheckPlace) - without taking the focus from the game.
public partial class PriceCheckWindow : Window
{
    private PriceCheckModel? shown;

    public PriceCheckWindow()
    {
        InitializeComponent();
        // Esc closes while the window has the focus; in the game the program closes it on Esc.
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                shown?.CloseCommand.Execute(null);
                e.Handled = true;
            }
        };
    }

    public bool IsOpen => IsVisible;

    // Shows the item - the model's lines are made by Open already - where the cursor is, and
    // looks for its listings (not when the answer is already in the model: the render path).
    public void ShowFor(PriceCheckModel model, Point cursor, bool search = true)
    {
        if (shown is not null)
            shown.CloseAsked -= Hidden;
        shown = model;
        model.CloseAsked += Hidden;
        DataContext = model;
        Place(cursor);
        if (!IsVisible)
            Show();
        if (search)
            _ = model.SearchAsync();
    }

    public void CloseIt()
    {
        if (IsVisible)
            Hide();
    }

    private void Hidden() => CloseIt();

    // The head is where the window is dragged by; where it is dropped is where the price
    // check comes back the next time (PriceCheckPlace).
    private void Drag(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState != MouseButtonState.Pressed)
            return;
        DragMove();
        var dropped = InPixels(new Point(Left, Top));
        PriceCheckPlace.Save(dropped.X, dropped.Y);
    }

    // Where the window comes up: the place its head was last dropped at, or beside the cursor
    // when it was never moved; either way wholly on the work area of the monitor that place
    // is on.
    private void Place(Point cursor)
    {
        var height = ActualHeight > 0 ? ActualHeight : 420;
        if (PriceCheckPlace.Load() is { } kept)
        {
            var saved = InDips(new Point(kept.Left, kept.Top));
            var area = Work(new POINT { X = (int)saved.X, Y = (int)saved.Y });
            Left = Math.Clamp(saved.X, area.Left, Math.Max(area.Left, area.Right - Width - 8));
            Top = Math.Clamp(saved.Y, area.Top, Math.Max(area.Top, area.Bottom - height - 8));
            return;
        }
        var beside = Work(new POINT { X = (int)cursor.X, Y = (int)cursor.Y });
        Left = Math.Clamp(cursor.X + 18, beside.Left, Math.Max(beside.Left, beside.Right - Width - 8));
        Top = Math.Clamp(cursor.Y + 18, beside.Top, Math.Max(beside.Top, beside.Bottom - height - 8));
    }

    // The work area (without the task bar) of the monitor the point is on.
    private static RECT Work(POINT point)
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
    private struct RECT
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int Size;
        public RECT Monitor, Work;
        public uint Flags;
    }

    [DllImport("user32.dll")]
    private static extern nint MonitorFromPoint(POINT point, uint flags);

    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfo(nint monitor, ref MONITORINFO info);

    [DllImport("user32.dll")]
    private static extern int GetDpiForSystem();
}
