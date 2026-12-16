using System.Text.Json;

namespace Poe2Pricer.Core.Fork;

// One command of the game's chat and the key combination that sends it (FORK.md, "Chat
// commands"). Key is stored the way HotKey.Stored writes it ("F5", "Ctrl+Alt+H").
public sealed record ChatCommand(string Key, string Text);

// The fork's settings, in fork-settings.json beside settings.json: a file of the fork's own,
// so that the upstream's file stays what the upstream writes and reads.
public sealed class ForkSettings
{
    public const string FileName = "fork-settings.json";

    public List<ChatCommand> ChatCommands { get; set; } = [new("F5", "/hideout")];

    // The key combination that takes the item under the cursor for the price check.
    public string PriceCheckKey { get; set; } = "Ctrl+C";

    // How far the values of the item under the cursor may lie from those of the listings
    // found, in percent.
    public int SearchRange { get; set; } = 10;

    // What the window and the hook take when the settings are saved.
    public static event Action? Changed;

    private static string FilePath => Path.Combine(Settings.Folder, FileName);

    public static bool Stored => File.Exists(FilePath);

    // The defaults when there is no file. A file that cannot be read gives the defaults too
    // and problem says what is the matter with it: the tab shows the defaults, "Save" writes
    // the file anew.
    public static ForkSettings Load(out string? problem)
    {
        problem = null;
        if (!Stored)
            return new ForkSettings();
        try
        {
            var settings = JsonFiles.Read<ForkSettings>(FilePath);
            // A file written by hand may lack a list or hold an empty entry.
            settings.ChatCommands ??= [];
            settings.ChatCommands.RemoveAll(c => c is null || c.Key is null || c.Text is null);
            settings.PriceCheckKey ??= "";
            return settings;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or NotSupportedException)
        {
            problem = $"{FileName} could not be read: {e.Message}";
            return new ForkSettings();
        }
    }

    // Written whole; Changed tells the running program to take the new keys (tell: false
    // when that is not needed - a value the running program set itself).
    public void Save(bool tell = true)
    {
        Directory.CreateDirectory(Settings.Folder);
        JsonFiles.Write(FilePath, this);
        if (tell)
            Changed?.Invoke();
    }
}
