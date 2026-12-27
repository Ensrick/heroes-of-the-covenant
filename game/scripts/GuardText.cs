using Covenant.Core.Balance;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Game;

/// <summary>Says of enemies what an army needs against them, if it needs anything out of the ordinary.</summary>
internal static class GuardText
{
    /// <summary>Champions parry a fifth of what would hit them. Only what goes far beyond that is worth a word, in basis points.</summary>
    private const int Elusive = 4000;

    /// <summary>
    /// The army that stood there when the player last saw this place, like "5 squads, strength 812". Nobody knows whether it still does.
    /// Empty if there was none, or if the player sees who is there.
    /// </summary>
    public static string ArmySeenAt(PlayerView view, GridPoint place) => view.LastSeenAt(place) is { } army
        ? $"{army.Squads.Count} {(army.Squads.Count == 1 ? "squad" : "squads")}, strength {view.StrengthOf(army.Squads)}" : string.Empty;

    /// <summary>One line, or nothing. It only comes up if at least a quarter of their strength is like that.</summary>
    public static string Warning(PlayerView campaign, IReadOnlyCollection<Squad> enemies)
    {
        if (enemies.Where(IsElusive).ToArray() is not { Length: > 0 } few || campaign.StrengthOf(few) * 4 < campaign.StrengthOf(enemies))
        {
            return string.Empty;
        }

        UnitDef unit = campaign.Content.Units[few[0].Unit];
        int missed = MissedBy(unit);
        return $"{unit.Name}: {(missed == FixedMath.Whole / 2 ? "half" : $"{missed / 100}%")} of blows and shots miss. Spells do not.";

        bool IsElusive(Squad squad) => MissedBy(campaign.Content.Units[squad.Unit]) >= Elusive;

        int MissedBy(UnitDef unit) => FixedMath.Whole - Combat.Landing(campaign.Content.Rules, unit);
    }
}
