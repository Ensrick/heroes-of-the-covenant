using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

// How the player learns whom the creatures of a lair held captive. Nobody hears whom others have freed.
public partial class Main
{
    private IEnumerable<CaptiveFreed> FreedIn(CommandResult result) => result.Events.OfType<CaptiveFreed>().Where(freed => freed.Player == _session.HumanPlayer);

    /// <summary>For the window after the battle: who it is, and to which army they belong now.</summary>
    private IEnumerable<string> DescribeCaptives(CommandResult result) => FreedIn(result).SelectMany(freed =>
    {
        UnitDef unit = _session.Content.Units[freed.Unit];
        return (string[])
        [
            $"You free {(unit.Figures == 1 ? "a captive" : "a captive squad")}: {unit.Name}, level {freed.Level}.{OwnSkillOf(freed.Squad)} They join your army.",
            ThemeText.OfCaptive(_session.View, freed),
        ];
    });

    /// <summary>Their card, above those of the squads that have fought, because nobody expects it.</summary>
    private IEnumerable<Control> CardsOfCaptives(CommandResult result) => FreedIn(result).Select(freed =>
    {
        Squad squad = _session.View.FindArmy(freed.Army)!.Squads.Single(squad => squad.Id == freed.Squad);
        string hint = Explain(
            _session.Content.Units[squad.Unit], squad.Level, freed.Player, _session.View.NeedsOf(freed.Player, squad), skills: SkillText.About(_session.View, squad), faith: squad.Faith,
            abilities: _session.View.AbilitiesOf(squad), path: PathText.Of(_session.View, squad));
        return Fighters.Show("Freed, and on your side now", [(StateOf(squad, freed.Player), hint)]);
    });

    /// <summary>One line in the list at the left until the turn ends. A click on it shows where they are.</summary>
    private void NoteCaptives(CommandResult result) =>
        _told.AddRange(FreedIn(result).Select(freed => new News($"Freed at {LairOf(freed).Name}: {_session.Content.Units[freed.Unit].Name}", freed.Position)));

    private Site LairOf(CaptiveFreed freed) => _session.View.State.Sites.Single(site => site.Id == freed.Site);
}
