using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

// How the player learns of weapons and armour for a whole squad, out of a lair or from a merchant, and who puts them on. That happens by itself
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

    private void ShowSet(NewSet set) => _dialog.Ask(SetPicker.TitleFor(set.Set), string.Empty, Nothing, Above([PickerFor(set, hasTitle: false)]), ("Back", Nothing));

    /// <param name="hasTitle">See <see cref="SetPicker"/>.</param>
    private SetPicker PickerFor(NewSet set, bool hasTitle)
    {
        int player = _session.HumanPlayer;
        SetPicker picker = new(set.Set, hasTitle);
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
                [.. _session.View.TakersOf(player, set).Select(squad => new SetTaker(squad.Id, StateThen(squad), HintFor(squad, set.Set)))],
                set.Squad,
                $"{taker.Name}, from the end of this turn: {KitText.Compare(_session.Content, taker, _session.FactionOf(player), now.Kit, KitThen(now))}.");
        }

        // What it wears when the turn has ended.
        Kit? KitThen(Squad squad) =>
            _session.View.NewSetsOf(player).FirstOrDefault(other => other.Squad == squad.Id) is { } its ? _session.Content.PutOn(squad.Kit, its.Set, _session.Content.Units[squad.Unit]) : squad.Kit;

        SquadState StateThen(Squad squad) =>
            StateOf(_session.Content.Units[squad.Unit], SquadLeft.Of(squad), player, _session.View.FullMana(player, squad), IsLord(squad, player), KitThen(squad), squad.Faith);
    }

    /// <summary>The sets that merchants sell, each with the squad that would take it.</summary>
    private IEnumerable<Choice> SetsForSale(Meeting meeting)
    {
        const int Letters = 30;
        PlayerView campaign = _session.View;
        GameContent content = _session.Content;
        int player = _session.HumanPlayer;
        return meeting.Sets.Select(offer =>
        {
            UnitDef? taker = offer.Taker is { } squad ? content.Units[squad.Unit] : null;
            bool isTooDear = offer.Refusal is null && offer.Price > campaign.State.Players[player].Gold;

            // Only infantry fights with these weapons, or with what its race has instead. Riders and archers keep the kind that they have.
            string things = KitText.NameOf(taker is { Arms.Hands: true } ? content.Fit(offer.Set, taker)! : offer.Set);
            string what = taker is { Arms.Hands: false } ? $"for your {taker.Name}, or {things} for infantry"
                : $"{things}, {(taker is not null ? $"for your {taker.Name}" : offer.Refusal == "refusal.no-army-here" ? "for an army that stands here" : "but nobody in your army needs them")}";
            if (offer.Set.Blessing > 0)
            {
                // Whoever has better ones already takes over nothing else.
                bool keepsItsOwn = taker is not null && Kit.Kinds.Where(kind => GameContent.Uses(taker, kind)).All(kind => offer.Taker!.Kit?.StepsOf(kind) >= offer.Set.StepsOf(kind));
                what = $"{EnchantText.NameOf(offer.Set.Blessing)}{(keepsItsOwn ? $". Your {NameOf(offer.Taker!)} would keep their own and take over that" : $", {what}")}";
            }

            string about = $"{SetPicker.TitleFor(offer.Set)}, for a whole squad.\n";
            return new Choice(
                $"Weapons and armour, +{offer.Set.Craft}\n{offer.Price} gold\n{Widgets.Wrapped(Capitalized(what), Letters)}",
                offer.Refusal is null && !isTooDear ? () => BuySet(meeting, offer) : null,
                about + (taker is null ? Text(offer.Refusal!)
                    : $"{HintFor(offer.Taker!, offer.Set)}\nThey put them on when the turn ends. Until then you can give them to others, from the list at the left."),
                taker is null ? null : PersonOf(taker, player, content.PutOn(offer.Taker!.Kit, offer.Set, taker), offer.Taker.Faith, isLord: IsLord(offer.Taker, player)),
                ChoiceState.NotNow,
                isTooDear);
        });
    }

    private void BuySet(Meeting meeting, SetOffer offer)
    {
        CommandResult result = _session.Execute(meeting.BuySet(offer));
        Say(result.Events.OfType<SetBought>().FirstOrDefault() is { } bought
            ? $"Bought: weapons and armour, +{bought.Set.Craft}{(bought.Set.Blessing > 0 ? $", {EnchantText.NameOf(bought.Set.Blessing)}" : string.Empty)}. Your {NameOf(_session.View.FindSquad(bought.Squad)!)} puts them on when the turn ends."
            : Text(result.Refusal!));
        RefreshStatus();
        SeeWhatHappened(meeting.Again);
    }

    /// <summary>What a squad has now, and what it would be like with a set.</summary>
    private string HintFor(Squad squad, Kit set)
    {
        UnitDef unit = _session.Content.Units[squad.Unit];
        FactionDef? faction = _session.FactionOf(_session.HumanPlayer);
        return $"{UnitText.WithKind(NameOf(squad), unit)}, level {squad.Level}\nNow: {KitText.ThingsOf(_session.Content, unit, faction, squad.Kit)}\nWith these: {KitText.Compare(_session.Content, unit, faction, squad.Kit, _session.Content.PutOn(squad.Kit, set, unit))}";
    }

    private UnitDef UnitOf(NewSet set) => _session.Content.Units[_session.View.FindSquad(set.Squad)!.Unit];

    /// <summary>What everybody in a battle is called, by the ids of their squads.</summary>
    private Dictionary<int, string> TitlesAt(PendingBattle battle)
    {
        PlayerView view = _session.View;
        Army attacker = view.FindArmy(battle.AttackingArmy)!;
        (int defender, Site? place) = (view.OwnerAt(battle.Target), view.SiteAt(battle.Target));
        return attacker.Squads.Select(squad => (squad.Id, Title: view.TitleOf(squad, attacker.Owner)))
            .Concat(view.DefendersAt(battle.Target).Select(squad => (squad.Id, Title: view.TitleOf(squad, defender, place)))).ToDictionary(squad => squad.Id, squad => squad.Title);
    }

    /// <summary>Everybody in a battle.</summary>
    private Dictionary<int, Squad> SquadsAt(PendingBattle battle) =>
        _session.View.FindArmy(battle.AttackingArmy)!.Squads.Concat(_session.View.DefendersAt(battle.Target)).ToDictionary(squad => squad.Id);
}
