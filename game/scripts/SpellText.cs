using Covenant.Core.Definitions;

namespace Covenant.Game;

/// <summary>Says in words what the numbers of a spell do.</summary>
internal static class SpellText
{
    /// <param name="strengthOf">What becomes of damage and healing at the level of the caster.</param>
    public static string Describe(SpellDef spell, Func<int, int> strengthOf)
    {
        bool isFriendly = spell.Target == SpellTarget.Friend;
        string target = (isFriendly ? "One of your squads" : "One enemy squad")
            + (spell.Radius > 0 ? $" and all others within {Tenths(spell.Radius)} tiles" : string.Empty);
        List<string> effects = [];
        if (spell.Damage > 0)
        {
            effects.Add($"{strengthOf(spell.Damage)} damage");
        }

        if (spell.Healing > 0)
        {
            effects.Add($"heals {strengthOf(spell.Healing)}");
        }

        if (spell.Change is { } change)
        {
            (int Amount, string Text)[] changes =
            [
                (change.Attack, $"{change.Attack / 100:+0;-0}% damage"),
                (change.Armour, $"{change.Armour:+0;-0} armour"),
                (change.Speed, $"{change.Speed / 100:+0;-0}% speed"),
            ];
            effects.Add($"{string.Join(", ", changes.Where(entry => entry.Amount != 0).Select(entry => entry.Text))} for {Tenths(change.DurationMs)} s");
        }

        return $"{target}: {string.Join(", ", effects)}. It takes {Tenths(spell.CastMs)} s.";
    }

    /// <summary>Both tiles and seconds are counted in thousandths.</summary>
    private static string Tenths(int thousandths) =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{thousandths / 1000f:0.#}");
}
