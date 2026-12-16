using System.ComponentModel;
using System.Windows.Data;
using System.Windows.Markup;
using Poe2Pricer.Core;
using Poe2Pricer.Core.Fork;

namespace Poe2Pricer.Ui.Fork;

// A text of the fork's parts of the window by its name in the fork's language files, like
// Views/Text.cs does it for the upstream's: "{fork:ForkText GroupChat}". Bound, not copied:
// when the language changes, the text follows (Texts.Changed).
[MarkupExtensionReturnType(typeof(object))]
public sealed class ForkTextExtension(string key) : MarkupExtension
{
    public string Key { get; } = key;

    public override object ProvideValue(IServiceProvider serviceProvider) =>
        new Binding($"[{Key}]") { Source = ForkTextSource.Instance, Mode = BindingMode.OneWay }.ProvideValue(serviceProvider);
}

// What the bindings of ForkTextExtension read from.
public sealed class ForkTextSource : INotifyPropertyChanged
{
    public static ForkTextSource Instance { get; } = new();

    private ForkTextSource() => Texts.Changed += () => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(Binding.IndexerName));

    public string this[string key] => ForkTexts.Get(key);

    public event PropertyChangedEventHandler? PropertyChanged;
}
