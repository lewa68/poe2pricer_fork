using Poe2Pricer.Core.PriceCheck;

namespace Poe2Pricer.Check;

// A ring made by hand for the checks that need a whole item: a rare Gold Ring with texts as
// the trade site lists them (real ids and texts of the stat list).
internal static class SampleRing
{
    public static ClipboardItem Make() => new()
    {
        Rarity = ItemRarity.Rare,
        ItemClass = "Rings",
        BaseType = "Gold Ring",
        Name = "Doom Coil",
        ItemLevel = 68,
        Quality = 0,
        Sockets = 0,
        Implicits =
        [
            new ItemMod { Text = "12% increased Rarity of Items found", Values = [12], Affix = null, Modifier = null, Tier = null, Tags = [] },
        ],
        Explicits =
        [
            new ItemMod { Text = "+55 to maximum Life", Values = [55], Affix = "Prefix", Modifier = "Hale", Tier = 7, Tags = ["Defences", "Life"] },
            new ItemMod { Text = "+10 to Strength", Values = [10], Affix = "Prefix", Modifier = "Stalwart", Tier = 6, Tags = ["Attribute"] },
            new ItemMod { Text = "+28% to Fire Resistance", Values = [28], Affix = "Suffix", Modifier = "of the Whelpling", Tier = 4, Tags = ["Defences", "Elemental", "Fire"] },
            new ItemMod { Text = "15% increased Light Radius", Values = [15], Affix = "Suffix", Modifier = "of Radiance", Tier = 1, Tags = ["Light"] },
        ],
        Enchants = [],
        Runes = [],
        Damage = [],
    };
}
