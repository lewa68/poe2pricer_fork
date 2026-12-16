using System.Globalization;
using System.Resources;

namespace Poe2Pricer.Core.Fork;

// The texts of the parts the fork adds to the window (the Fork tab, the price check window),
// in the language of the window: Fork/ForkStrings.resx is English, ForkStrings.ru.resx is
// Russian; what a language lacks is taken from English. A file of the fork's own, so that the
// upstream's language files stay what the upstream writes.
public static class ForkTexts
{
    private static readonly ResourceManager Resources = new("Poe2Pricer.Core.Fork.ForkStrings", typeof(ForkTexts).Assembly);

    // A name without a text is shown as it is, in brackets: seen at once, nothing breaks.
    public static string Get(string name, params object?[] args)
    {
        var culture = CultureInfo.GetCultureInfo(Texts.Language);
        var text = Resources.GetString(name, culture) ?? Resources.GetString(name, CultureInfo.InvariantCulture) ?? $"[{name}]";
        return args.Length == 0 ? text : string.Format(culture, text, args);
    }
}
