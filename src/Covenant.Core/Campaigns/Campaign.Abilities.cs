using Covenant.Core.Definitions;

namespace Covenant.Core.Campaigns;

/// <content>Saved games from when more champions cast.</content>
public sealed partial class Campaign
{
    /// <summary>Those among the units of the human players who cast in the saved game and do not any more, by name. Empty for every other game.</summary>
    public IReadOnlyList<UnitDef> StoppedCasting { get; private set; } = [];

    /// <summary>
    /// Takes the mana from everybody whose unit has none, wherever they are, also as somebody remembers them. A saved game keeps what a
    /// squad had, and some champions cast until they got abilities instead.
    /// </summary>
    public void ForgetMana()
    {
        HashSet<string> stopped = [];
        foreach ((Squad squad, bool isOfHuman) in Everybody().Where(found => found.Squad.Mana > 0 && Content.Units[found.Squad.Unit].Mana == 0))
        {
            squad.Mana = 0;
            if (isOfHuman)
            {
                stopped.Add(squad.Unit);
            }
        }

        StoppedCasting = [.. stopped.Select(unit => Content.Units[unit]).OrderBy(unit => unit.Name, StringComparer.Ordinal).ThenBy(unit => unit.Id, StringComparer.Ordinal)];
    }

    private IEnumerable<(Squad Squad, bool IsOfHuman)> Everybody()
    {
        IEnumerable<(Squad, bool)> marching = State.Armies.SelectMany(army => army.Squads, (army, squad) => (squad, IsHuman(army.Owner)));
        IEnumerable<(Squad, bool)> guarding = State.Sites.SelectMany(site => site.Defenders(), (site, squad) => (squad, IsHuman(site.Owner)));
        IEnumerable<(Squad, bool)> fallen = State.Players.SelectMany(player => player.Fallen, (player, hero) => (hero.Hero, player.IsHuman));
        IEnumerable<Squad> others =
        [
            .. State.Travellers.SelectMany(traveller => traveller.Squads),
            .. State.Players.SelectMany(player => player.Knowledge.Armies).SelectMany(army => army.Squads),
            .. State.Players.SelectMany(player => player.Knowledge.Sites).SelectMany(seen => seen.Site.Defenders()),
        ];
        return [.. marching, .. guarding, .. fallen, .. others.Select(squad => (squad, false))];

        bool IsHuman(int owner) => owner != Player.Nobody && State.Players[owner].IsHuman;
    }
}
