using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Poe2Pricer.Core;
using Poe2Pricer.Core.Fork;

namespace Poe2Pricer.Ui.Fork;

// A row of the chat command list: the command, and the key that sends it as its field shows it.
public sealed class ChatCommandModel : ObservableObject
{
    private string text;
    private string key;

    public ChatCommandModel(string text, string key)
    {
        this.text = text;
        this.key = key;
    }

    public string Text { get => text; set => SetProperty(ref text, value); }
    public string Key { get => key; set => SetProperty(ref key, value); }
}

// The Fork tab: the fork's settings (ForkSettings), saved by the window's own "Save" (the
// foot's button, SettingsViewModel.ForkSave → SaveWithProgram). That save refuses what does
// not work and says what is the matter (Problem); what it takes, it writes and the running
// program binds at once (ForkSettings.Changed).
public sealed class ForkTabModel : ObservableObject
{
    // The tolerance of the price check: a whole number in this range, in percent.
    public const int LeastRange = 0, MostRange = 90;

    private readonly ForkSettings stored;
    private readonly HotKey[] takenByProgram;
    private string priceCheckKey;
    private string searchRange;
    private string problem = "";

    public ObservableCollection<ChatCommandModel> Commands { get; }

    public IRelayCommand AddCommand { get; }
    public IRelayCommand<ChatCommandModel> RemoveCommand { get; }

    // The program's own "check for updates" run: the hook is set by the program at its start
    // and the button on this tab fires it - no restart is needed for a new offer.
    public static Action? CheckUpdatesHook { get; set; }

    public IRelayCommand CheckUpdatesCommand { get; }

    // Settings is the program's own: the keys it has taken do not work for the fork either,
    // its hook keeps the first binding of a key and drops the rest.
    public ForkTabModel(ForkSettings settings, Settings program, string? fileProblem = null)
    {
        stored = settings;
        takenByProgram = [.. new[] { program.ToggleKey, program.DiagnoseKey, program.ExactKey }.Select(Read).OfType<HotKey>().Distinct()];
        Commands = [.. settings.ChatCommands.Select(c => new ChatCommandModel(c.Text, Shown(c.Key)))];
        priceCheckKey = Shown(settings.PriceCheckKey);
        searchRange = settings.SearchRange.ToString(CultureInfo.InvariantCulture);
        AddCommand = new RelayCommand(() => Commands.Add(new ChatCommandModel("", "")));
        CheckUpdatesCommand = new RelayCommand(() => CheckUpdatesHook?.Invoke());        RemoveCommand = new RelayCommand<ChatCommandModel>(row =>
        {
            if (row is not null)
                Commands.Remove(row);
        });
        Commands.CollectionChanged += RowsChanged;
        foreach (var row in Commands)
            Watch(row);
        if (fileProblem is not null)
            problem = ForkTexts.Get("ProblemFile", fileProblem);
    }

    // The key combination of the price check, as its field shows it.
    public string PriceCheckKey
    {
        get => priceCheckKey;
        set
        {
            if (SetProperty(ref priceCheckKey, value))
                Changed();
        }
    }

    // The tolerance of the price check in percent, as its field shows it.
    public string SearchRange
    {
        get => searchRange;
        set
        {
            if (SetProperty(ref searchRange, value))
                Changed();
        }
    }

    public string Problem
    {
        get => problem;
        private set => SetProperty(ref problem, value);
    }

    // What the window's "Save" of the foot does for this tab (SettingsViewModel.ForkSave):
    // the settings written and null, or the problem text when a field does not hold what
    // works - the whole save refuses then, as it does for the Waystones and Tablets tabs.
    public string? SaveWithProgram()
    {
        if (Collect() is { } taken)
        {
            taken.Save();
            return null;
        }
        return Problem;
    }

    // The settings as the fields hold them; null and Problem set when a field does not hold
    // what works.
    public ForkSettings? Collect()
    {
        var commands = new List<ChatCommand>();
        var taken = new HashSet<HotKey>(takenByProgram);
        foreach (var row in Commands)
        {
            var text = row.Text.Trim();
            var shown = row.Key.Trim();
            if (text.Length == 0)
                return Refused(ForkTexts.Get("ProblemEmptyCommand"));
            if (Read(shown) is not { } key)
                return Refused(ForkTexts.Get("ProblemKey", text));
            if (!taken.Add(key))
                return Refused(ForkTexts.Get("ProblemKeyTaken", shown));
            commands.Add(new ChatCommand(key.Stored, text));
        }
        var priceShown = PriceCheckKey.Trim();
        if (Read(priceShown) is not { } priceKey)
            return Refused(ForkTexts.Get("ProblemKeyPrice"));
        if (!taken.Add(priceKey))
            return Refused(ForkTexts.Get("ProblemKeyTaken", priceShown));
        if (!int.TryParse(SearchRange.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var range) || range < LeastRange || range > MostRange)
            return Refused(ForkTexts.Get("ProblemRange"));
        stored.ChatCommands = commands;
        stored.PriceCheckKey = priceKey.Stored;
        stored.SearchRange = range;
        return stored;
    }

    private ForkSettings? Refused(string text)
    {
        Problem = text;
        return null;
    }

    // Any change clears what was refused: the fields are judged anew on saving.
    private void Changed()
    {
        Problem = "";
    }

    private void RowsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems is not null)
            foreach (ChatCommandModel row in e.NewItems)
                Watch(row);
        Changed();
    }

    private void Watch(ChatCommandModel row) => row.PropertyChanged += (_, _) => Changed();

    // A key as its field shows it; garbage from a file written by hand is shown as it stands.
    private static string Shown(string stored)
    {
        try
        {
            return HotKey.Shown(stored);
        }
        catch (Exception e) when (HotKey.Unreadable(e))
        {
            return stored;
        }
    }

    private static HotKey? Read(string shown)
    {
        try
        {
            return HotKey.Parse(shown);
        }
        catch (Exception e) when (HotKey.Unreadable(e))
        {
            return null;
        }
    }
}
