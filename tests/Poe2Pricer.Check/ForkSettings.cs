using Poe2Pricer.Core;
using Poe2Pricer.Core.Fork;

namespace Poe2Pricer.Check;

// The fork's settings file, fork-settings.json (FORK.md): in a folder of its own for the
// check (POE2PRICER_FOLDER), so that the program's real folder is not touched.
public static class ForkSettingsCheck
{
    [Fact]
    public static void WithoutAFileThereAreTheDefaults()
    {
        ForkFolder.With(() =>
        {
            var settings = ForkSettings.Load(out var problem);
            That.Null(problem, "no file is no problem");
            That.False(ForkSettings.Stored, "nothing is stored yet");
            That.Equal(new ChatCommand("F5", "/hideout"), settings.ChatCommands.Single(), "the default chat command");
            That.Equal("Ctrl+C", settings.PriceCheckKey, "the key of the price check");
            That.Equal(10, settings.SearchRange, "how far the values may lie apart, in percent");
        });
    }

    [Fact]
    public static void WhatIsSavedIsReadAgain()
    {
        ForkFolder.With(() =>
        {
            var saved = new ForkSettings { ChatCommands = [new("Ctrl+Alt+H", "/hideout"), new("F9", "/global 5")], SearchRange = 25 };
            var told = 0;
            ForkSettings.Changed += () => told++;
            saved.Save();
            That.Equal(1, told, "the running program is told of the save");
            var read = ForkSettings.Load(out var problem);
            That.Null(problem, "the file was written by the program");
            That.Equal(saved.ChatCommands.ToArray().Select(c => c), read.ChatCommands.Select(c => c), "the chat commands");
            That.Equal(25, read.SearchRange);
            That.Equal("Ctrl+C", read.PriceCheckKey, "what was not set stays at its default");
        });
    }

    [Fact]
    public static void AFileThatCannotBeReadGivesTheDefaultsAndSaysSo()
    {
        ForkFolder.With(() =>
        {
            Directory.CreateDirectory(Settings.Folder);
            File.WriteAllText(Path.Combine(Settings.Folder, ForkSettings.FileName), "{ not json");
            var read = ForkSettings.Load(out var problem);
            That.NotNull(problem, "what is the matter with the file");
            That.Equal(new ChatCommand("F5", "/hideout"), read.ChatCommands.Single(), "the defaults are in its place");
        });
    }
}
