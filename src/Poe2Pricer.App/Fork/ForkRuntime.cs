using Poe2Pricer.Core.Fork;
using Poe2Pricer.Ui;

namespace Poe2Pricer.App.Fork;

// Fork: what the fork binds on the program's keyboard hook while the program runs - the chat
// commands (FORK.md). The hook's own gate holds for them as for the program's keys: the game
// in front, no key field listening. The hook keeps one list that the program clears and fills
// anew when its settings are saved, so the fork's keys are bound right after the program's,
// each time (Program.cs, Bind); when the fork's settings are saved the same is done anew.
sealed class ForkRuntime : IDisposable
{
    private readonly KeyboardHook keys;
    private readonly Action<string> log;
    private readonly Action rebind;
    private ForkSettings settings;

    public ForkRuntime(KeyboardHook keys, Action<string> log, Action rebind)
    {
        this.keys = keys;
        this.log = log;
        this.rebind = rebind;
        settings = ForkSettings.Load(out var problem);
        if (problem is not null)
            log($"Fork: {problem}. The defaults are in its place.");
        ForkSettings.Changed += Saved;
    }

    // After the program's own keys: it comes second in the hook's list.
    public void Bind()
    {
        foreach (var command in settings.ChatCommands)
        {
            try
            {
                keys.Bind(command.Key, () => _ = ChatSender.SendAsync(command.Text, log));
            }
            catch (Exception e) when (HotKey.Unreadable(e))
            {
                log($"Fork: the key \"{command.Key}\" of the chat command {command.Text} cannot be read; it is not bound.");
            }
        }
    }

    public void Dispose() => ForkSettings.Changed -= Saved;

    private void Saved()
    {
        settings = ForkSettings.Load(out var problem);
        if (problem is not null)
            log($"Fork: {problem}. The defaults are in its place.");
        rebind();
    }
}
