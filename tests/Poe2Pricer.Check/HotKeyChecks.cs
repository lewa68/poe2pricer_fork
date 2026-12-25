using System.Runtime.InteropServices;
using System.Windows.Input;
using Poe2Pricer.Ui;

namespace Poe2Pricer.Check;

// The keys are taken by the button, not by the letter of a language: the hook sees virtual
// keys, and the text of a key is read whatever the layout is - the place's own word
// ("Tilde"), Windows' own name ("Oem3") and the sign the key types on any of the keyboards
// Windows has installed ("`", "Ё", "ö").
public static class HotKeyChecks
{
    [Fact]
    public static void TheButtonIsAskedForNotTheLetterOfALanguage()
    {
        That.Equal("Oem3", HotKey.Parse("Tilde").Stored, "the tilde by its place's own word");
        That.Equal("Alt+Oem3", HotKey.Parse("Alt+Tilde").Stored, "the place's word with a modifier");
        That.Equal("Oem3", HotKey.Parse("Backquote").Stored, "the other word of the same place");
        That.Equal("Oem3", HotKey.Parse("Oem3").Stored, "Windows' own name");
        That.Equal("Alt+C", HotKey.Parse("Alt+C").Stored, "a letter stands for its button in every layout");
    }

    // Every keyboard installed must read its own sign of the tilde: the layout the program
    // runs under now is one of them, the one the text was typed under may be another.
    [Fact]
    public static void ASignTypedOnOneKeyboardIsReadOnAnother()
    {
        var layouts = new nint[16];
        var count = (int)GetKeyboardLayoutList(layouts.Length, layouts);
        That.True(count > 0, "there is at least one keyboard installed");
        for (var i = 0; i < count; i++)
        {
            uint sign = MapVirtualKeyExW((uint)KeyInterop.VirtualKeyFromKey(Key.Oem3), 2, layouts[i]) & 0x7FFF;
            if (sign <= ' ')
                continue;
            var typed = char.ToUpperInvariant((char)sign).ToString();
            That.Equal("Oem3", HotKey.Parse(typed).Stored,
                $"the sign \"{typed}\" typed on one installed keyboard is read whatever layout is in use now");
        }
    }

    [DllImport("user32.dll")]
    private static extern uint GetKeyboardLayoutList(int size, nint[] layouts);

    [DllImport("user32.dll")]
    private static extern uint MapVirtualKeyExW(uint code, uint mapType, nint layout);
}
