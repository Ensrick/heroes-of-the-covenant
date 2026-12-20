using Covenant.Core.Definitions;

namespace Covenant.Game;

/// <summary>Says in words what the numbers of spells and artifacts do.</summary>
internal static class EffectText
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
            effects.Add($"{Describe(change)} for {Tenths(spell.DurationMs)} s");
        }

        return $"{target}: {string.Join(", ", effects)}. It takes {Tenths(spell.CastMs)} s.";
    }

    public static string Describe(ArtifactDef artifact)
    {
        (bool IsPresent, string Text)[] effects =
        [
            (artifact.Army is not null, $"{Describe(artifact.Army)} for the whole army"),
            (artifact.Bearer is not null, Describe(artifact.Bearer)),
            (artifact.March > 0, $"+{artifact.March} movement for the army"),
            (artifact.Sight > 0, $"the army sees {Hundredths(artifact.Sight)} tiles farther"),
            (artifact.Healing > 0, $"the army heals {artifact.Healing / 100}% more per turn"),
            (artifact.Mana > 0, $"+{artifact.Mana} mana"),
        ];
        return $"{artifact.Name}: {string.Join(", ", effects.Where(effect => effect.IsPresent).Select(effect => effect.Text))}";
    }

    private static string Describe(SquadChange? change)
    {
        (int Amount, string Text)[] changes =
        [
            (change?.Attack ?? 0, $"{change?.Attack / 100:+0;-0}% damage"),
            (change?.Armour ?? 0, $"{change?.Armour:+0;-0} armour"),
            (change?.Speed ?? 0, $"{change?.Speed / 100:+0;-0}% speed"),
        ];
        return string.Join(", ", changes.Where(entry => entry.Amount != 0).Select(entry => entry.Text));
    }

    /// <summary>Tiles on the battlefield and seconds are counted in thousandths.</summary>
    private static string Tenths(int thousandths) => Number(thousandths / 1000f);

    /// <summary>A tile of open ground on the world map is 100 movement points.</summary>
    private static string Hundredths(int points) => Number(points / 100f);

    private static string Number(float value) => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{value:0.#}");
}
