using System.Runtime.InteropServices;

namespace Poe2Pricer.App.Fork;

// Sends a line to the game's chat (FORK.md, "Chat commands"): Enter opens the chat, Ctrl+V
// pastes the line from the clipboard, Enter sends it. The modifiers of the combination that
// triggered this are let go first - the user may still hold them, and Enter with Ctrl held
// does not open the chat. The text that was on the clipboard is put back a moment later, when
// the game has read the line (the game reads it when it pastes, in the moments after Ctrl+V).
static class ChatSender
{
    // Windows' own keys: Shift, Ctrl, Alt and the two Windows keys; Enter; V.
    private static readonly ushort[] Modifiers = [0x10, 0x11, 0x12, 0x5B, 0x5C];
    private const ushort Enter = 0x0D, VKey = 0x56;

    // The pauses are as short as the game still takes them: a frame or two for the chat to
    // open (a longer pause and the chat is there to be seen), the same for the line to be
    // sent, and the pasted line read before the old clipboard text goes back.
    private const int Pause = 50, ReadBy = 80;

    private static int busy;

    // True from the moment a command goes to the clipboard until the old text is back: what
    // ChatSender writes is no item the price check should take.
    public static bool Busy => Volatile.Read(ref busy) > 0;

    public static async Task SendAsync(string text, Action<string> log)
    {
        Interlocked.Increment(ref busy);
        try
        {
            var before = ClipboardText.Get();
            if (!ClipboardText.Set(text))
            {
                log($"Fork: the chat command \"{text}\" was not sent - the clipboard stayed taken by another program.");
                return;
            }
            foreach (var modifier in Modifiers)
                Key(modifier, up: true);
            Tap(Enter);
            await Task.Delay(Pause).ConfigureAwait(false);
            Key(0x11, up: false);
            Tap(VKey);
            Key(0x11, up: true);
            await Task.Delay(Pause).ConfigureAwait(false);
            Tap(Enter);
            await Task.Delay(ReadBy).ConfigureAwait(false);
            // The old text goes back only when it is no item: an item that laid on the
            // clipboard before the command - a price check's - is deleted instead, so that
            // no later command (or its restore) runs into it again.
            if (before.Length == 0 || PriceCheckFlow.IsItem(before))
                ClipboardText.Clear();
            else
                ClipboardText.Set(before);
        }
        catch (Exception e)
        {
            log($"Fork: the chat command \"{text}\" was not sent: {e.Message}");
        }
        finally
        {
            Interlocked.Decrement(ref busy);
        }
    }

    // Ctrl+C to the game: the item under the cursor goes to the clipboard. What the price
    // check's key combination does when it is not Ctrl+C itself - the hook swallows the
    // combination, so the copy is given to the game here. False when the game took no keys.
    public static bool Copy(Action<string> log)
    {
        try
        {
            foreach (var modifier in Modifiers)
                Key(modifier, up: true);
            Key(0x11, up: false);
            Tap(0x43);
            Key(0x11, up: true);
            return true;
        }
        catch (Exception e)
        {
            log($"Fork: the item was not copied: {e.Message}");
            return false;
        }
    }

    private static void Tap(ushort key)
    {
        Key(key, up: false);
        Key(key, up: true);
    }

    private static void Key(ushort key, bool up)
    {
        var input = new Input { Type = 1, Data = new InputUnion { Keyboard = new KeyboardInput { Key = key, Flags = up ? 2u : 0u } } };
        // 0 events: Windows keeps the keys from a program with fewer rights than the one in
        // front (a game started as administrator).
        if (SendInput(1, [input], Marshal.SizeOf<Input>()) == 0)
            throw new InvalidOperationException("the game did not take the keys - it runs with more rights than poe2pricer, or no window of it is in front");
    }

    // INPUT: which kind (1: keyboard), then the keyboard's part of it.
    [StructLayout(LayoutKind.Sequential)]
    private struct Input
    {
        public uint Type;
        public InputUnion Data;
    }

    // The keyboard's part, as large as the mouse's (the largest), for the size is fixed by Windows.
    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)]
        public MouseInput Mouse;
        [FieldOffset(0)]
        public KeyboardInput Keyboard;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInput
    {
        public int X, Y;
        public uint Data, Flags, Time;
        public nint ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardInput
    {
        public ushort Key, Scan;
        public uint Flags, Time;
        public nint ExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, Input[] inputs, int size);
}
