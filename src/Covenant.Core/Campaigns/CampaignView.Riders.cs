using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <content>
/// Those who ride out of a castle to protect its land, see <see cref="PlaceDef.Riders"/>. At home they are <see cref="Site.Riders"/>, and outside an
/// <see cref="Army"/> that knows its castle. The rules are in docs/design/world.md, "Castles".
/// </content>
public partial class CampaignView
{
    /// <summary>The units that ride out of a castle for its owner, in the order in which they come. Nobody rides out of one that belongs to nobody.</summary>
    public IReadOnlyList<string> RidersOf(Site castle)
    {
        if (PlaceOf(castle).Riders is not { } riders || castle.Owner == Player.Nobody)
        {
            return [];
        }

        FactionDef people = castle.People ?? State.Players[castle.Owner].Faction;
        return [.. riders.Take(riders.Count * (State.Players[castle.Owner].Home ?? FixedMath.Whole) / FixedMath.Whole).Select(unit => Content.VersionFor(people, unit))];
    }

    /// <summary>Those of a castle who are outside. Null while all of them are at home, or have fallen.</summary>
    public Army? RidersOutside(Site castle) => State.Armies.Find(army => army.Castle == castle.Id);

    /// <summary>Who of the riders of a castle has fallen or has not come yet, in the order in which they will.</summary>
    public IReadOnlyList<string> MissingRiders(Site castle)
    {
        List<string> missing = [.. RidersOf(castle)];
        string[] present = [.. castle.Riders.Concat(RidersOutside(castle)?.Squads ?? []).Select(squad => squad.Unit)];
        int most = Math.Max(0, missing.Count - present.Length);
        foreach (string unit in present)
        {
            missing.Remove(unit);
        }

        return missing.Count > most ? missing[..most] : missing;
    }

    /// <summary>Whether riders of the same player stand on a tile, whom nobody else can join.</summary>
    internal bool AreRidersInTheWay(Army army, GridPoint tile) => army.Castle is null && ArmyAt(tile) is { Castle: not null } riders && riders.Owner == army.Owner;
}
