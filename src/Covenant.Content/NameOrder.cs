using System.Collections.Frozen;

namespace Covenant.Content;

/// <summary>
/// The order in which names stand wherever a person reads them. A pack can use letters like Ł or Š, and in the order of their
/// numbers those come after Z. Here they stand beside the plain letters that they are made of. Names of plain letters keep the
/// order of <see cref="StringComparer.Ordinal"/>. This is only for names: ids decide dice, so they are never sorted by it.
/// </summary>
public sealed class NameOrder : IComparer<string>
{
    /// <summary>
    /// Every letter of Latin-1 and of Latin Extended-A, and how it is written without its accent. What .NET knows about languages is
    /// of no help: the game runs without it, so that it does the same on every computer.
    /// </summary>
    private static readonly (string Plain, string Letters)[] Alphabet =
    [
        ("A", "ÀÁÂÃÄÅĀĂĄ"), ("Ae", "Æ"), ("C", "ÇĆĈĊČ"), ("D", "ÐĎĐ"), ("E", "ÈÉÊËĒĔĖĘĚ"), ("G", "ĜĞĠĢ"), ("H", "ĤĦ"), ("I", "ÌÍÎÏĨĪĬĮİ"),
        ("Ij", "Ĳ"), ("J", "Ĵ"), ("K", "Ķ"), ("L", "ĹĻĽĿŁ"), ("N", "ÑŃŅŇ"), ("Ng", "Ŋ"), ("O", "ÒÓÔÕÖØŌŎŐ"), ("Oe", "Œ"), ("R", "ŔŖŘ"),
        ("S", "ŚŜŞŠ"), ("T", "ŢŤŦ"), ("Th", "Þ"), ("U", "ÙÚÛÜŨŪŬŮŰŲ"), ("W", "Ŵ"), ("Y", "ÝŶŸ"), ("Z", "ŹŻŽ"),
        ("a", "àáâãäåāăą"), ("ae", "æ"), ("c", "çćĉċč"), ("d", "ðďđ"), ("e", "èéêëēĕėęě"), ("g", "ĝğġģ"), ("h", "ĥħ"), ("i", "ìíîïĩīĭįı"),
        ("ij", "ĳ"), ("j", "ĵ"), ("k", "ķĸ"), ("l", "ĺļľŀł"), ("n", "ñńņňŉ"), ("ng", "ŋ"), ("o", "òóôõöøōŏő"), ("oe", "œ"), ("r", "ŕŗř"),
        ("s", "śŝşšſ"), ("ss", "ß"), ("t", "ţťŧ"), ("th", "þ"), ("u", "ùúûüũūŭůűų"), ("w", "ŵ"), ("y", "ýÿŷ"), ("z", "źżž"),
    ];

    private static readonly FrozenDictionary<char, string> Spelling =
        Alphabet.SelectMany(entry => entry.Letters, (entry, letter) => (Letter: letter, entry.Plain)).ToFrozenDictionary(entry => entry.Letter, entry => entry.Plain);

    private NameOrder()
    {
    }

    public static NameOrder Instance { get; } = new();

    public int Compare(string? x, string? y)
    {
        // Two names can be the same without their accents. Then the accents decide, so that the order never depends on luck.
        int order = string.CompareOrdinal(Plain(x ?? string.Empty), Plain(y ?? string.Empty));
        return order != 0 ? order : string.CompareOrdinal(x, y);
    }

    /// <summary>A name in plain letters, like "Stilwater" for "Štilwater". Whatever has no plain letter stays as it is.</summary>
    public static string Plain(string name) =>
        name.Any(Spelling.ContainsKey) ? string.Concat(name.Select(letter => Spelling.GetValueOrDefault(letter) ?? letter.ToString())) : name;
}
