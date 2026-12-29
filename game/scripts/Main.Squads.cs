using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Game;

// All about a squad that is there already, in the same panel as whoever can join.
public partial class Main
{
    /// <param name="squad">Id of one in the selected army.</param>
    private void LookAtSquad(int squad)
    {
        if (Selected is { } army && army.Squads.Find(other => other.Id == squad) is { } known)
        {
            ShowAllAbout(known, army.Owner);
        }
    }

    /// <param name="at">The place that it defends, if there is one.</param>
    private void ShowAllAbout(Squad squad, int owner, Site? at = null)
    {
        if (_isWatching)
        {
            return;
        }

        _dialog.Ask(at is null ? "In your army" : $"At {at.Name}", string.Empty, Nothing, new SquadWindow(_largeSheet, PageOf(squad, owner, at)), ("Back", Nothing));
    }

    private UnitPage PageOf(Squad squad, int owner, Site? at)
    {
        PlayerView view = _session.View;
        GameContent content = _session.Content;
        UnitDef unit = content.Units[squad.Unit];
        FactionDef? faction = _session.FactionOf(owner);
        bool isLord = IsLord(squad, owner);
        bool isOurs = owner == _session.HumanPlayer;
        string title = view.TitleOf(squad, owner, at);
        Goods needs = isOurs ? view.NeedsOf(owner, squad) : default;
        string now = Capitalized(Describe(unit, SquadLeft.Of(squad), owner, isLord).TrimStart(' ', ',', ':'));
        string[] rest =
        [
            PathText.About(view, squad),
            EffectText.Besides(content, unit, squad.Level, faction, SkillText.About(view, squad), squad.Kit, squad.Faith, view.AbilitiesOf(squad)),
            isOurs ? CasterText.Learned(view, squad, isShort: false).Trim() : string.Empty,
        ];
        return new UnitPage(
            PersonOf(unit, owner, squad.Kit, squad.Faith, isLord: isLord),
            content.PicturesOf(unit, faction, squad.Kit, isLord),
            title,
            UnitText.About(content, unit, title, squad.Level),
            UnitText.GoodFor(content, unit),
            view.StoryOf(squad, owner, at),
            view.StoryOfPeople(squad, owner, at),
            UnitNumbers.Of(content.Rules, unit, squad.Level),
            string.Join('\n', rest.Where(line => line.Length > 0)),
            needs == default ? [("Now", now)] : [("Now", now), ("Needs", EffectText.Amounts(0, needs))],
            Action: null);
    }
}
