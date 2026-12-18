using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using Poe2Pricer.Core.PriceCheck;

namespace Poe2Pricer.Ui.Fork;

// The price check window: the view of PriceCheckModel. Shown by the program where the cursor
// is when the price check's key is pressed, without taking the focus from the game.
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

    private void Drag(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
            DragMove();
    }

    // Beside the cursor, on the monitor the cursor is on, and wholly on its work area.
    private void Place(Point cursor)
    {
        var monitor = MonitorFromPoint(new POINT { X = (int)cursor.X, Y = (int)cursor.Y }, 2 /* MONITOR_DEFAULTTONEAREST */);
        var info = new MONITORINFO { Size = Marshal.SizeOf<MONITORINFO>() };
        GetMonitorInfo(monitor, ref info);
        var height = ActualHeight > 0 ? ActualHeight : 420;
        Left = Math.Clamp(cursor.X + 18, info.Work.Left, Math.Max(info.Work.Left, info.Work.Right - Width - 8));
        Top = Math.Clamp(cursor.Y + 18, info.Work.Top, Math.Max(info.Work.Top, info.Work.Bottom - height - 8));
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
}
