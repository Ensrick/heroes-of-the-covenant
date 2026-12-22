using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>What the game says about a battle before and after it.</summary>
internal sealed partial class SmokeTest
{
    /// <summary>The swords on the map and the words on the plates come from the same captains.</summary>
    private void CheckSignsAgree()
    {
        PlayerView view = main.World.Session.View;
        int guarded = 0;
        foreach (Site site in view.State.Sites)
        {
            Danger danger = main.World.DangerAt(site.Position);
            string words = ForecastText.Describe(main.World.ForecastAt(site.Position));
            guarded += danger == Danger.None ? 0 : 1;
            Check(danger switch
            {
                Danger.None => site.Owner == view.Viewer || view.DefendersAt(site.Position).Count == 0,
                Danger.Weaker => words.StartsWith("Your captains expect: a victory, ", StringComparison.Ordinal) && !words.Contains("heavy", StringComparison.Ordinal) && !words.Contains("lord", StringComparison.Ordinal),
                Danger.Even => !words.Contains("defeat", StringComparison.Ordinal) && words != ForecastText.Thinking,
                Danger.Stronger => words.Contains("a defeat, ", StringComparison.Ordinal),
                _ => false,
            }, $"the swords of {site.Name}, {danger}, do not contradict the words \"{words}\"");
        }

        Check(guarded > 0, "the player knows somebody to fight");
    }

    /// <summary>Captains know when a battle is lost. Whoever leads by themselves decides by themselves.</summary>
    private async Task RetreatInTime()
    {
        double before = Settings.BattleSpeed;
        Settings.BattleSpeed = 1;
        GameSession session = NewGame("Order");
        main.StartSession(session);
        Army ours = session.HumanArmies.Single();
        Army rival = RivalOf(session);
        Meet(session, strong: rival, weak: ours);

        // Alone against an army, but tough enough to get out of it again.
        Arrange(session, () => ours.Squads[0] = Squad.Fresh(session.Content, ours.Squads[0].Id, ours.Squads[0].Unit, level: 8));
        await SendToArmy(rival.Position);
        await Photograph("hopeless");
        CheckTheWindowBefore(session.Truth.State.Pending!);
        await Choose("Fight");
        BattleView view = main.CurrentBattle!;
        await Press(Key.Space);
        await WaitUntil(() => view.Battle.Tick > Battle.TicksPerSecond);
        BattleSquad alone = view.Battle.Squads.Single(squad => squad.Side == view.Side);
        Check(alone.Order.Kind != OrderKind.Retreat && view.Notice is null, "nobody orders a retreat for a player who leads the battle");
        await Choose("Automatic");
        await WaitUntil(() => view.Notice is not null);
        Check(alone.Order.Kind == OrderKind.Retreat && view.Notice == "Your captains give up the battle and retreat.", $"captains order a retreat from a lost battle and say so, not \"{view.Notice}\"");
        await Photograph("captains-give-up");
        await WaitUntil(() => view.ResultStrength == 1);
        await Click(view.FreeArea().GetCenter());
        await Photograph("got-away");
        Check(SaidInDialog("Your army got away, nobody is lost."), $"the window after a battle says who got away, not \"{string.Join(" | ", WordsInDialog())}\"");
        Check(session.HumanArmies.Contains(ours) && session.Truth.State.Players[session.HumanPlayer].Lord is not null, "an army whose captains retreat survives, and so does the lord");
        Settings.BattleSpeed = before;
    }

    /// <summary>What a place brings shows wherever the player gets one, with a battle or without.</summary>
    private async Task TakeAnOpenPlace()
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        Site village = session.View.State.Sites.Where(site => session.View.PlaceOf(site).Kind == PlaceKind.Village && site.Owner == Player.Nobody)
            .MinBy(site => session.View.Map.Grid.Distance(session.HumanStart, site.Position))!;
        Site open = session.Truth.State.Sites.Single(site => site.Id == village.Id);
        Arrange(session, () =>
        {
            open.Guards.Clear();
            session.HumanArmies.Single().Position = StepsFrom(session.Truth, open.Position).First();
        });
        await ClickOn(open.Position, above: 28, MouseButton.Right);
        await ClickOn(open.Position, above: 28, MouseButton.Right);
        await WaitUntil(() => !main.IsArriving);
        string brings = BattleNews.Brings(session.View, open);
        Check(open.Owner == session.HumanPlayer && brings.Contains(" per turn", StringComparison.Ordinal) && main.Message.StartsWith($"{open.Name} is yours: {brings}.", StringComparison.Ordinal),
            $"whoever walks into a place without guards reads what it brings, not \"{main.Message}\"");
        await Photograph("open-place");
    }

    /// <summary>Whether one of the lines in the window is this one.</summary>
    private bool SaidInDialog(string line) => WordsInDialog().Any(words => words.Split('\n').Contains(line));

    /// <summary>It says the same as the plate before it, because nothing has changed in between.</summary>
    private void CheckTheWindowBefore(PendingBattle battle)
    {
        ForecastLabel label = main.Dialog.FindChildren("*", nameof(Label), recursive: true, owned: false).OfType<ForecastLabel>().Single();
        string plate = ForecastText.Describe(main.World.ForecastAt(battle.Target));
        Check(label.Text == plate && plate.StartsWith("Your captains ", StringComparison.Ordinal) && plate != ForecastText.Thinking, $"the window before a battle says \"{plate}\" like the map, not \"{label.Text}\"");
    }
}
