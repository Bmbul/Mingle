using System.Collections.Immutable;
using Mingle.Engine;

namespace Mingle.API.Rooms;

/// <summary>Names for bots: parts of a robot, so nobody takes one for a person.</summary>
public static class BotNames
{
    private static readonly ImmutableArray<string>
        Hy = ["Պտուտակ", "Չիպ", "Մարտկոց", "Զսպանակ", "Լամպիկ", "Մագնիս", "Կոճակ", "Անիվիկ", "Պիքսել", "Շարժիչ", "Ալեհավաք"],
        Ru = ["Винтик", "Чип", "Батарейка", "Пружинка", "Лампочка", "Магнит", "Кнопка", "Колёсико", "Пиксель", "Моторчик", "Антенна"],
        En = ["Bolt", "Chip", "Battery", "Spring", "Bulb", "Magnet", "Button", "Wheel", "Pixel", "Motor", "Antenna"];

    /// <summary>The first name nobody in the room has.</summary>
    public static string Next(Lang lang, IReadOnlyCollection<string> taken) =>
        (lang switch { Lang.Hy => Hy, Lang.Ru => Ru, _ => En })
            .Concat(Enumerable.Range(1, taken.Count + 1).Select(n => $"Bot {n}")).First(n => !taken.Contains(n, StringComparer.OrdinalIgnoreCase));
}
