using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Campaigns;

/// <summary>Who was held captive in a lair, and joins whoever beats the creatures there.</summary>
public sealed partial class Campaign
{
    /// <summary>
    /// Whom these creatures hold captive. Nothing in the state of the game tells that anybody is there, so nobody can know it
    /// before the battle. It only depends on the lair and on the creatures, so waiting or loading a game changes nothing.
    /// </summary>
    /// <returns>Null for nobody.</returns>
    private SquadSpec? CaptiveOf(Site lair)
    {
        PlaceDef place = PlaceOf(lair);
        if (place.Kind != PlaceKind.Lair || lair.Owner != Player.Nobody || lair.Guards.Count == 0 || State.Artifacts.Exists(artifact => artifact.Site == lair.Id)
            || Content.Rules.Captives.FirstOrDefault(captives => captives.Tier == place.Tier) is not { } captives)
        {
            return null;
        }

        Rng dice = Rng.ForPurpose(State.Seed, $"captive-{lair.Id}", lair.Guards.Min(squad => squad.Id));
        if (!dice.Chance(captives.Odds))
        {
            return null;
        }

        string unit = captives.Units[dice.Next(captives.Units.Count)];
        if (Content.Units[unit].Conventional)
        {
            RaceDef[] races = [.. Content.Races.Values.OrderBy(race => race.Id, StringComparer.Ordinal)];
            string version = races[dice.Next(races.Length)].VersionOf(unit);
            unit = Content.Units.ContainsKey(version) ? version : unit;
        }

        // The creatures are as strong as the distance and the turn make them, and so is whoever they could catch.
        return new SquadSpec(unit, lair.Guards.Max(squad => squad.Level));
    }

    /// <summary>A captive joins the army that has won here, or forms a new one beside it. Without any room they go their own way, and nobody hears of them.</summary>
    private void Free(SquadSpec captive, Site lair)
    {
        Army? host = HostAt(lair);
        if (GatheringPoint(lair, host) is not { } position)
        {
            return;
        }

        Squad squad = Squad.Fresh(Content, State.TakeId(), captive.Unit, captive.Level);
        Army army = Gather(lair, host, position, squad);
        _events.Add(new CaptiveFreed(lair.Owner, lair.Id, army.Id, army.Position, squad.Id, squad.Unit, squad.Level));
    }
}
