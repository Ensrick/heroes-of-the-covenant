using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

// How the player learns of weapons and armour for a whole squad that lay in a lair, and who puts them on. That happens by itself
// at the end of the turn, so all of this can be left alone.
public partial class Main
{
    private IEnumerable<SetFound> SetsIn(CommandResult result) => result.Events.OfType<SetFound>().Where(found => found.Player == _session.HumanPlayer);

    /// <summary>For the window after the battle.</summary>
    private IEnumerable<string> DescribeSets(CommandResult result) =>
        SetsIn(result).Select(_ => "You find weapons and armour for a whole squad.");

    /// <summary>Who takes them, above everything else in that window.</summary>
    private IEnumerable<Control> PickersOf(CommandResult result) =>
        SetsIn(result).SelectMany(found => _session.View.NewSetsOf(_session.HumanPlayer).Where(set => set.Squad == found.Squad)).Select(set => PickerFor(set, hasTitle: true));

    /// <summary>One line in the list at the left until the turn ends. Nothing has to be done about it.</summary>
    private IEnumerable<TurnRow> NewSets() => _session.View.NewSetsOf(_session.HumanPlayer).Select(set => new TurnRow(
        TurnRowKind.News,
        $"New weapons +{set.Set.Craft}: {UnitOf(set).Name}",
        "They put on new weapons and armour when the turn ends. A click shows what they are, and who else could take them.",
        () => ShowSet(set)));

    private void ShowSet(NewSet set) => _dialog.Ask(SetPicker.TitleFor(set.Set.Craft), string.Empty, Nothing, Above([PickerFor(set, hasTitle: false)]), ("Back", Nothing));

    /// <param name="hasTitle">See <see cref="SetPicker"/>.</param>
    private SetPicker PickerFor(NewSet set, bool hasTitle)
    {
        int player = _session.HumanPlayer;
        SetPicker picker = new(set.Set.Craft, hasTitle);
        picker.Given += squad =>
        {
            if (squad != set.Squad && _session.Execute(new GiveSet(set.Squad, squad)).IsDone)
            {
                set = set with { Squad = squad };
                RefreshTurnList();
            }

            Refresh();
        };
        Refresh();
        return picker;

        void Refresh()
        {
            UnitDef taker = UnitOf(set);
            Squad now = _session.View.FindSquad(set.Squad)!;
            picker.Show(
                [.. _session.View.TakersOf(player, set).Select(squad => new SetTaker(squad.Id, StateThen(squad), HintFor(squad)))],
                set.Squad,
                $"{taker.Name}, from the end of this turn: {KitText.Compare(_session.Content, taker, _session.FactionOf(player), now.Kit, KitThen(now))}.");
        }

        // What it wears when the turn has ended.
        Kit? KitThen(Squad squad) =>
            _session.View.NewSetsOf(player).FirstOrDefault(other => other.Squad == squad.Id) is { } its ? _session.Content.Fit(its.Set, _session.Content.Units[squad.Unit]) : squad.Kit;

        SquadState StateThen(Squad squad) =>
            StateOf(_session.Content.Units[squad.Unit], SquadLeft.Of(squad), player, _session.View.FullMana(player, squad), IsLord(squad, player), KitThen(squad));

        string HintFor(Squad squad)
        {
            UnitDef unit = _session.Content.Units[squad.Unit];
            FactionDef? faction = _session.FactionOf(player);
            return $"{unit.Name}, level {squad.Level}\nNow: {KitText.ThingsOf(_session.Content, unit, faction, squad.Kit)}\nWith these: {KitText.Compare(_session.Content, unit, faction, squad.Kit, _session.Content.Fit(set.Set, unit))}";
        }
    }

    private UnitDef UnitOf(NewSet set) => _session.Content.Units[_session.View.FindSquad(set.Squad)!.Unit];

    /// <summary>What everybody in a battle carries instead of the usual things.</summary>
    private Dictionary<int, Kit> KitsAt(PendingBattle battle) => _session.View.FindArmy(battle.AttackingArmy)!.Squads.Concat(_session.View.DefendersAt(battle.Target))
        .Where(squad => squad.Kit is not null).ToDictionary(squad => squad.Id, squad => squad.Kit!);
}
