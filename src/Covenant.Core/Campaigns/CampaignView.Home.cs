using Covenant.Core.Balance;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Campaigns;

/// <content>
/// The people who defend the place where they live, see <see cref="PlaceDef.Home"/>. Nobody recruits or feeds them, and they are
/// no followers, so room, work and needs know nothing of them. Whoever asks who stands in the way asks <see cref="Site.Defenders"/>.
/// </content>
public partial class CampaignView
{
    /// <summary>The units that belong to the home defence of a place under its owner, in the order in which they stand up. Not all of them have to be there.</summary>
    public IReadOnlyList<string> HomeOf(Site site) => HomeOf(site, site.Owner);

    /// <summary>
    /// The same if somebody else held the place. A place whose people follow whoever rules has none for nobody, and neither has
    /// one that creatures hold, because nobody dares to stand up then.
    /// </summary>
    public IReadOnlyList<string> HomeOf(Site site, int owner)
    {
        if (PlaceOf(site).Home is not { } home || (owner == Player.Nobody && (site.People is null || site.Guards.Exists(guard => !Content.Units[guard.Unit].Conventional))))
        {
            return [];
        }

        int share = owner == Player.Nobody ? FixedMath.Whole : State.Players[owner].Home ?? FixedMath.Whole;
        FactionDef people = site.People ?? State.Players[owner].Faction;
        return [.. home.Take(home.Count * share / FixedMath.Whole).Select(unit => Content.VersionFor(people, unit))];
    }

    /// <summary>
    /// Who of the home defence of a place has fallen or has not come yet, in the order in which they will. The guards of a town of nobody
    /// are its own people as well, so they count: a map or an older save can name some.
    /// </summary>
    public IReadOnlyList<string> MissingAt(Site site)
    {
        List<string> missing = [.. HomeOf(site)];
        IEnumerable<string> guards = site.Owner == Player.Nobody && site.People is { } people ? site.Guards.Select(guard => Content.VersionFor(people, guard.Unit)) : [];
        string[] present = [.. site.Home.Select(squad => squad.Unit), .. guards];
        int most = Math.Max(0, missing.Count - present.Length);
        foreach (string unit in present)
        {
            missing.Remove(unit);
        }

        // Whoever stands there under another name takes a place as well. That can only be in a save from before a change of the content.
        return missing.Count > most ? missing[..most] : missing;
    }

    /// <summary>The turn on which the next squad of the home defence of a place stands up. Null while everybody is there. Only its owner knows.</summary>
    public int? HomeIsBackOn(Site site) => MissingAt(site).Count == 0 ? null : Math.Max(State.Turn + 1, site.HomeBack ?? 0);

    /// <summary>
    /// Whether more or stronger people defend a place by now than on a turn on which somebody saw it: all of them have gained a
    /// level since then, or some were missing and have had the time to come back. Nobody is there right after a conquest, and the
    /// first one takes longest.
    /// </summary>
    private bool HomeHasGrownSince(Site site, int turn)
    {
        GarrisonRules rules = Content.Rules.Garrisons;
        int every = rules.HomeLevelTurns;
        return (site.Home.Count > 0 && every > 0 && (State.Turn - 1) / every > (turn - 1) / every)
            || (MissingAt(site).Count > 0 && State.Turn - turn >= (site.Home.Count > 0 ? rules.HomeTurns : rules.HomeNewOwner));
    }

    /// <summary>
    /// The level of the home defence of a place: that of guards who come there now, and one more every time that so many turns have
    /// passed. Places of nobody have their turn last, so theirs is there when the next turn begins, like that of everybody else.
    /// </summary>
    public int LevelOfHome(Site site, UnitDef unit)
    {
        int turns = Content.Rules.Garrisons.HomeLevelTurns;
        int later = turns == 0 ? 0 : (site.Owner == Player.Nobody ? State.Turn : State.Turn - 1) / turns;
        return Math.Min(Combat.MaximumLevel, (site.Owner == Player.Nobody ? 1 : LevelOfRecruits(site, unit)) + later);
    }
}
