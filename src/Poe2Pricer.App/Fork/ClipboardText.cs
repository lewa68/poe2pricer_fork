using System.Runtime.InteropServices;

namespace Poe2Pricer.App.Fork;

// The text of the clipboard through Windows' own functions. They work from any thread, so
// the text can be put back from a pause on a background thread (ChatSender) and read where
// an item lands - the clipboard of WPF wants the program's own thread for both.
static class ClipboardText
{
    private const uint UnicodeText = 13;

    // The clipboard is taken by one program at a time, and only for a moment: asked again.
    private const int Tries = 20;

    private const uint GmemMoveable = 0x0002, GmemZeroInit = 0x0040;

    public static string Get()
    {
        for (var i = 0; i < Tries; i++)
        {
            if (OpenClipboard(0))
            {
                try
                {
                    var handle = GetClipboardData(UnicodeText);
                    if (handle == 0)
                        return "";
                    var pointer = GlobalLock(handle);
                    if (pointer == 0)
                        return "";
                    try
                    {
                        return Marshal.PtrToStringUni(pointer) ?? "";
                    }
                    finally
                    {
                        GlobalUnlock(handle);
                    }
                }
                finally
                {
                    CloseClipboard();
                }
            }
            Thread.Sleep(10);
        }
        return "";
    }

    // False when the clipboard stayed taken.
    public static bool Set(string text)
    {
        // The clipboard keeps the memory itself and frees it; it wants movable memory,
        // closed by a zero character (ZeroInit gives it).
        var bytes = (nuint)(text.Length + 1) * 2;
        var memory = GlobalAlloc(GmemMoveable | GmemZeroInit, bytes);
        if (memory == 0)
            return false;
        var target = GlobalLock(memory);
        if (target == 0)
        {
            GlobalFree(memory);
            return false;
        }
        try
        {
            Marshal.Copy(text.ToCharArray(), 0, target, text.Length);
        }
        finally
        {
            GlobalUnlock(memory);
        }
        for (var i = 0; i < Tries; i++)
        {
            if (OpenClipboard(0))
            {
                try
                {
                    EmptyClipboard();
                    // From here the clipboard owns the memory; when it did not take it, it is
                    // still this program's.
                    if (SetClipboardData(UnicodeText, memory) == 0)
                        GlobalFree(memory);
                }
                finally
                {
                    CloseClipboard();
                }
                return true;
            }
            Thread.Sleep(10);
        }
        GlobalFree(memory);
        return false;
    }

    // Empties the clipboard: the entry that was there is gone.
    public static bool Clear()
    {
        for (var i = 0; i < Tries; i++)
        {
            if (OpenClipboard(0))
            {
                try
                {
                    EmptyClipboard();
                }
                finally
                {
                    CloseClipboard();
                }
                return true;
            }
            Thread.Sleep(10);
        }
        return false;
    }

    [DllImport("user32.dll")]
    private static extern bool OpenClipboard(nint owner);

    [DllImport("user32.dll")]
    private static extern bool CloseClipboard();

    [DllImport("user32.dll")]
    private static extern bool EmptyClipboard();

    [DllImport("user32.dll")]
    private static extern nint GetClipboardData(uint format);

    [DllImport("user32.dll")]
    private static extern nint SetClipboardData(uint format, nint memory);

    [DllImport("kernel32.dll")]
    private static extern nint GlobalAlloc(uint flags, nuint bytes);

    [DllImport("kernel32.dll")]
    private static extern nint GlobalLock(nint memory);

    [DllImport("kernel32.dll")]
    private static extern bool GlobalUnlock(nint memory);

    [DllImport("kernel32.dll")]
    private static extern nint GlobalFree(nint memory);
}
