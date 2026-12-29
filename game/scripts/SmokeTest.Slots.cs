using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>Places where only so many squads of each side fight at once, and how the others come in.</summary>
internal sealed partial class SmokeTest
{
    /// <summary>Eight squads before a den in which only four of them can fight, against more beasts than have room there, too.</summary>
    private async Task FightInADen(string size)
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        Campaign campaign = session.Truth;
        Army army = session.HumanArmies.Single();
        Site den = campaign.State.Sites.Where(site => site.Place == "base:wolf-den" && StepsFrom(campaign, site.Position).Any())
            .MinBy(site => campaign.Map.Grid.Distance(site.Position, army.Position))!;
        Arrange(session, () =>
        {
            army.Position = StepsFrom(campaign, den.Position).MaxBy(tile => tile.Y);
            Gather(session, army.Squads, 8);
            string beast = den.Guards[0].Unit;
            while (den.Guards.Count < 6)
            {
                den.Guards.Add(Squad.Fresh(session.Content, campaign.State.TakeId(), beast, level: 2));
            }
        });

        // What the map says before anybody marches.
        await ClickOn(den.Position, above: 4, MouseButton.Right);
        Check(main.World.GoalNote is { } note && note.Detail.Contains("4 of your 8 squads fight at once\n", StringComparison.Ordinal), $"the map says how many of the army can fight there, not \"{main.World.GoalNote?.Detail}\"");
        await ClickOn(den.Position, above: 4);
        Check(main.Place?.Id == den.Id && main.PlacePanel.Words.Contains("4 squads of each side fight here at once.", StringComparison.Ordinal), $"the panel of a place says how many fight there at once, not \"{main.PlacePanel.Words}\"");
        await ClickOn(den.Position, above: 4, MouseButton.Right);
        await Photograph($"{size}slots-map");
        await ClickOn(den.Position, above: 4, MouseButton.Right);
        await WaitUntil(() => !main.IsArriving && main.Dialog.Visible);

        // What the window says before the battle.
        string[] words = [.. WordsInDialog()];
        Check(words.Contains("Only 4 squads of each side fight here at once. When one has fallen or left, the next one comes in."), $"the window explains slots: {string.Join(" | ", words)}");
        Check(words.Count(text => text.EndsWith("4 at once, and these begin:", StringComparison.Ordinal)) == 2 && words.Count(text => text == "Then in this order:") == 2, "and says for both sides who begins and who waits");
        await Photograph($"{size}slots-offer");
        await Choose("Fight");

        BattleView view = main.CurrentBattle!;
        Battle battle = view.Battle;
        int[] order = [.. army.Squads.Select(squad => squad.Id)];
        await NextFrames();
        Check(OursIn(battle).SequenceEqual(order.Take(4)), "the first four of the army begin");
        CheckWhoWaits(view, ours: 4, theirs: 2);
        Vector2 cards = main.Cards.Ours.Cards.First().Box.Size;
        await Photograph($"{size}slots-start");

        // Somebody falls, and the next one comes in. Seen at a speed at which one can follow it.
        await Choose("Automatic");
        await RunUntil(view, () => battle.IsOver || OursIn(battle).Count() > 4);
        BattleSquad fifth = battle.Squads.Where(squad => squad.Side == view.Side).ElementAt(4);
        Check(fifth.SquadId == order[4] && battle.Squads.Any(squad => squad.Side == view.Side && !squad.IsActive), "the fifth of the army comes in once somebody has fallen or left");
        await WaitUntil(() => fifth.Figures.All(figure => view.FreeArea().HasPoint(view.ToScreen(figure.Position))), "the view opens for whoever comes in");
        (BattleSquad Squad, Rect2 Box, bool IsMarked)[] ours = [.. main.Cards.Ours.Cards];
        Check(ours.Length == 4 && ours.Any(card => card.Squad == fifth) && ours[0].Box.Size == cards, "a card of the same size takes the place of the one that was lost");
        CheckWhoWaits(view, 8 - OursIn(battle).Count(), 6 - battle.Squads.Count(squad => squad.Side != view.Side));
        await Photograph($"{size}slots-reinforcements");

        // They fight, too, although nobody has told them to.
        await RunUntil(view, () => battle.IsOver || fifth.Figures.Any(figure => figure.Health < fifth.MaximumHealth) || !fifth.IsActive);
        await Photograph($"{size}slots-reserve-fights");
        Check(!battle.IsOver, "the battle goes on");

        // Whoever orders everybody to leave leaves those who wait outside.
        await Choose("Automatic");
        int waiting = battle.Waiting(view.Side).Count;
        await Press(Key.A);
        await Choose("Retreat");
        await NextFrames();
        Check(battle.IsCalledOff(view.Side) && main.Reserves.Ours.Words == $"All retreat: {waiting} stay out", $"the player reads that nobody else comes in, not \"{main.Reserves.Ours.Words}\"");
        await Photograph($"{size}slots-retreat");
        await RunUntil(view, () => battle.IsOver);
        await WaitUntil(() => main.CurrentBattle is null && main.Dialog.Visible);
        await Photograph($"{size}slots-result");
        Check(battle.HasLost(view.Side) && army.Squads.Select(squad => squad.Id).Intersect(order.TakeLast(waiting)).Count() == waiting, "those who never came in are still with their army");
        await Choose("Continue");
    }

    /// <summary>
    /// More than thirty squads come for the capital, and as many defend it: an army, guards, and the people who live there. Thirty of
    /// each side fight at once, and the people come in last.
    /// </summary>
    private async Task FightForACapital(string size)
    {
        const int Many = 34;
        GameSession session = NewGame("Order");
        main.StartSession(session);
        Campaign campaign = session.Truth;
        Site capital = session.HumanPlaces.Single();
        Army army = session.HumanArmies.Single();
        Army rival = RivalOf(session);
        Arrange(session, () =>
        {
            army.Position = capital.Position;
            rival.Position = StepsFrom(campaign, capital.Position).First();
            Gather(session, army.Squads, Many - capital.Defenders().Count);

            // Nobody comes for a capital without more than stands there, and here it cannot be more squads.
            Gather(session, rival.Squads, Many, level: 5);
        });
        int odds = (int)(campaign.StrengthAt(capital.Position, rival.Squads) * (long)FixedMath.Whole / campaign.StrengthAt(capital.Position, campaign.DefendersAt(capital.Position)));
        Check(odds >= session.Content.Rules.Opponent.SiegeOdds, $"the rival is strong enough to come for the capital, not {odds} of {session.Content.Rules.Opponent.SiegeOdds}");
        await Press(Key.Enter);
        await WaitUntil(() => main.Dialog.Visible);
        await Photograph($"{size}slots-capital-offer");
        await Choose("Fight");
        BattleView view = main.CurrentBattle!;
        Battle battle = view.Battle;
        await NextFrames();
        Check(battle.Slots == 30 && battle.Squads.Count == 60 && battle.Waiting(0).Count + battle.Waiting(1).Count == 8, $"thirty of each side begin a battle for a capital, not {battle.Squads.Count} together");
        CheckWhoWaits(view, ours: 4, theirs: 4);
        Check(battle.Waiting(view.Side).Select(squad => squad.SquadId).SequenceEqual(capital.Home.TakeLast(4).Select(squad => squad.Id)), "those who defend their homes come in after the army and the guards");
        await Photograph($"{size}slots-capital-start");
        await Choose("Automatic");
        await RunUntil(view, () => battle.IsOver || battle.Waiting(view.Side).Count == 0);
        int fighting = battle.Squads.Count(squad => squad.IsActive && squad.Side == view.Side);
        Check(!battle.IsOver && fighting <= 30, $"the last one comes in while the battle goes on, and never more than thirty of a side are there, not {fighting} after {battle.Tick / Battle.TicksPerSecond} s");
        Check(main.Reserves.Ours.Words == "Nobody waits any more", $"the player reads that everybody has come in, not \"{main.Reserves.Ours.Words}\"");
        await Photograph($"{size}slots-capital-fight");
        await RunUntil(view, () => battle.IsOver);
        await WaitUntil(() => main.CurrentBattle is null && main.Dialog.Visible);
        await Photograph($"{size}slots-capital-result");
    }

    private static IEnumerable<int> OursIn(Battle battle) => battle.Squads.Where(squad => squad.Side == Battle.Attacker).Select(squad => squad.SquadId);

    /// <summary>The player reads on both sides how many wait and who is next.</summary>
    private void CheckWhoWaits(BattleView view, int ours, int theirs)
    {
        (ReserveLine our, ReserveLine their) = main.Reserves;
        CheckLine(our, view.Side, ours);
        CheckLine(their, 1 - view.Side, theirs);

        void CheckLine(ReserveLine line, int side, int waiting)
        {
            string expected = waiting == 0 ? "Nobody waits any more" : $"{waiting} wait, next: {TitleInBattle(view.Battle.Waiting(side)[0].SquadId, side)}";
            Check(line.IsVisibleInTree() && line.Words == expected, $"the player reads \"{expected}\", not \"{line.Words}\"");
        }
    }
}
