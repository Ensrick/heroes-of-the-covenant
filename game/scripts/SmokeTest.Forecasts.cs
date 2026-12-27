using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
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

        // An army can be a single squad, and nobody gets away from a lost battle without losses.
        foreach ((int squads, int left, string expected) in ((int, int, string)[])
            [
                (5, 0, "nobody would come back"), (5, 30, "few would come back"), (5, 240, "about 2 of 5 squads would get away"),
                (5, 460, "but nearly every squad would get away"), (5, 500, "but every squad would get away"),
                (1, 0, "nobody would come back"), (1, 30, "with little hope to get away"), (1, 70, "but your squad could get away"), (1, 100, "but your squad would get away"),
            ])
        {
            string words = ForecastText.Describe(new Forecast(9, Won: 0, Lost: 9, squads, left, Strength: 0, LordFalls: 0, default, default));
            Check(words == $"Your captains expect: a defeat, {expected}", $"with {left} hundredths of {squads} squads left, captains expect a defeat, {expected}, not \"{words}\"");
        }

        // Of a victory they say what it can cost, because no battle is like the last one.
        foreach ((int left, Span squadsLeft, int strength, int worst, Danger danger, string expected) in ((int, Span, int, int, Danger, string)[])
            [
                (500, new(5, 5), 9500, 9200, Danger.Weaker, "hardly any losses"), (500, new(5, 5), 8200, 7100, Danger.Weaker, "some losses"),
                (500, new(5, 5), 9100, 8500, Danger.Weaker, "hardly any losses, with bad luck some"), (500, new(5, 5), 7500, 6500, Danger.Even, "some losses, with bad luck heavy ones"),
                (480, new(4, 5), 8000, 7000, Danger.Weaker, "some losses, with bad luck a whole squad"), (470, new(3, 5), 7000, 5000, Danger.Even, "some losses, with bad luck 2 of 5 squads"),
                (440, new(4, 5), 6000, 5000, Danger.Even, "up to one squad lost"), (400, new(4, 4), 6000, 5000, Danger.Even, "one squad lost"),
                (300, new(1, 5), 5000, 2000, Danger.Even, "up to 4 of 5 squads lost"), (300, new(1, 4), 5000, 2000, Danger.Even, "1 to 4 of 5 squads lost"),
                (300, new(3, 3), 5000, 4000, Danger.Even, "2 of 5 squads lost"),
            ])
        {
            Forecast forecast = new(9, Won: 9, Lost: 0, 5, left, strength, LordFalls: 0, squadsLeft, new Span(worst, FixedMath.Whole));
            string words = ForecastText.Describe(forecast);
            Check(words == $"Your captains expect: a victory, {expected}" && ForecastText.DangerOf(forecast) == danger, $"captains expect a victory, {expected}, and that is {danger}, not \"{words}\" and {ForecastText.DangerOf(forecast)}");
        }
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

        // Alone against an army that has seen battles, but tough enough to get out of it again. With these levels that does not hang
        // on the dice: in 24 battles out of 24 the captains gave up and got away. This battle always has the
        // same dice, and a race from a pack changes which blows land, so that the rival may give up instead. So here its
        // squads are what the map says, without their race, and the battle is the same with every pack.
        Arrange(session, () =>
        {
            ours.Squads[0] = Squad.Fresh(session.Content, ours.Squads[0].Id, ours.Squads[0].Unit, level: 12);
            for (int squad = 0; squad < rival.Squads.Count; squad++)
            {
                rival.Squads[squad] = Squad.Fresh(session.Content, rival.Squads[squad].Id, session.Map.Starts[rival.Owner].Squads[squad].Unit, level: 4);
            }
        });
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
        Check(SaidInDialog("Your army got away."), $"the window after a battle says who got away, not \"{string.Join(" | ", WordsInDialog())}\"");
        ReadWhatItCost(session, ours);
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
            LeaveUndefended(open);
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

    /// <summary>
    /// A rival takes a village whose guards are alone, or the capital with the army and the guards in it. A capital has the most to
    /// tell, and all of it has to fit.
    /// </summary>
    /// <param name="prefix">Goes before the names of the pictures.</param>
    private async Task LoseAPlace(bool isCapital, string prefix = "")
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        Campaign campaign = session.Truth;
        CampaignState state = campaign.State;
        Site capital = session.HumanPlaces.Single();
        Site village = state.Sites.Where(site => campaign.PlaceOf(site).Kind == PlaceKind.Village && site.Owner == Player.Nobody)
            .MinBy(site => campaign.Map.Grid.Distance(session.HumanStart, site.Position))!;
        Site target = isCapital ? capital : village;
        Army rival = RivalOf(session);
        Arrange(session, () =>
        {
            village.Owner = session.HumanPlayer;
            target.Followers = 6;
            rival.Position = StepsFrom(campaign, target.Position).First();

            // A full army goes for the capital and leaves villages for later. With room for one more squad it takes the closest place.
            int squads = session.Content.Rules.Opponent.FullArmy - (isCapital ? 0 : 1);
            while (rival.Squads.Count < squads)
            {
                rival.Squads.Add(Squad.Fresh(session.Content, state.TakeId(), "base:heavy-cavalry", level: 5));
            }

            if (isCapital)
            {
                // The game goes on, whoever gets out of the capital.
                state.Armies.Add(new Army { Id = state.TakeId(), Owner = session.HumanPlayer, Position = village.Position, Squads = [Squad.Fresh(session.Content, state.TakeId(), "base:light-infantry", level: 1)] });
            }
        });
        await ClickOnArmy(rival.Position, MouseButton.Right);
        await Photograph($"{prefix}danger");
        Check(main.World.GoalNote is { Title: "A defeat" } note && note.Expected.StartsWith("Your captains: ", StringComparison.Ordinal), $"the captains warn of a hopeless attack, not \"{main.World.GoalNote}\"");
        Check(main.World.Plates is [{ Size.X: < 400 }], $"a plate leaves room beside it, whatever the captains say: {string.Join(", ", main.World.Plates)}");

        await Press(Key.Enter);
        await WaitUntil(() => main.Dialog.Visible);
        PendingBattle battle = state.Pending ?? throw new InvalidOperationException("Expected that the rival attacks.");
        Check(battle.Target == target.Position, $"the rival attacks {target.Name}");
        await Photograph($"{prefix}{(isCapital ? "capital" : "village")}-attacked");
        CheckWhereItIs($"Chaos attacks your {target.Name}!", target);

        // The plate on the map speaks of an attack by the player, so it says nothing about this one.
        string warning = WarningInDialog();
        Check(warning.Contains("a defeat, ", StringComparison.Ordinal) && (isCapital || warning.EndsWith("a defeat, nobody would come back", StringComparison.Ordinal)), $"captains expect a defeat, and those who defend a place never come back, not \"{warning}\"");
        string wayOut = isCapital ? "If you retreat, your army moves one tile away. Guards who leave the field are lost." : "Your troops cannot get away this time.";
        Check(SaidInDialog(wayOut), $"the window before a battle says who can get away, not \"{string.Join(" | ", WordsInDialog())}\"");
        string brought = BattleNews.Brings(session.View, target);
        await Choose("Automatic");
        await Photograph($"{prefix}{(isCapital ? "capital" : "village")}-lost");
        CheckItCoversNothing();
        string[] words = [.. WordsInDialog()];
        Check(words.Any(text => text.StartsWith($"{target.Name} is lost. It brought you {brought}.\n", StringComparison.Ordinal)), $"the window after a battle says first what was lost, not \"{string.Join(" | ", words)}\"");
        Check(words.Any(text => text.Contains($"Fled from {target.Name}: ", StringComparison.Ordinal)), $"and what became of the followers, not \"{string.Join(" | ", words)}\"");
        Check(isCapital || (SaidInDialog("Nobody of your side came back.") && SaidInDialog($"Another army can win {target.Name} back.")),
            $"whoever has lost only guards reads that the army can win the place back, not \"{string.Join(" | ", words)}\"");
        CheckNewsOfFollowers(session, target);
        await Choose("Continue");
    }

    /// <summary>One of them goes and several go. Whoever is lost on the way found no town, but there can be villages left.</summary>
    private static void CheckNewsOfFollowers(GameSession session, Site place)
    {
        (int us, string id, string name) = (session.HumanPlayer, place.Id, place.Name);
        FollowerEvent[] events =
        [
            new FollowersFled(us, id, id, Followers: 1, Arrives: 9),
            new FollowersFled(us, id, id, Followers: 2, Arrives: 9),
            new FollowersWentOn(us, id, id, Followers: 1, Arrives: 9),
            new FollowersWentOn(us, id, id, Followers: 2, Arrives: 9),
            new FollowersLost(us, id, id, Followers: 2),
        ];
        string[] expected =
        [
            $"Fled from {name}: 1 follower, who reaches {name} on turn 9.",
            $"Fled from {name}: 2 followers, who reach {name} on turn 9.",
            $"{name} is no longer yours, so 1 follower on the way there goes on to {name}, which they reach on turn 9.",
            $"{name} is no longer yours, so 2 followers on the way there go on to {name}, which they reach on turn 9.",
            $"Lost on the way to {name}: 2 followers, with no town of yours left to go to.",
        ];
        string news = string.Join('\n', FollowerNews.Describe(session, events));
        Check(news == string.Join('\n', expected), $"the news of followers on the way is what it should be, not \"{news}\"");
    }

    /// <summary>Whether one of the lines in the window is this one.</summary>
    private bool SaidInDialog(string line) => WordsInDialog().Any(words => words.Split('\n').Contains(line));

    /// <summary>It says the same as the plate before it, because nothing has changed in between.</summary>
    private void CheckTheWindowBefore(PendingBattle battle)
    {
        string warning = WarningInDialog();
        string plate = ForecastText.Describe(main.World.ForecastAt(battle.Target));
        Check(warning == plate && plate.StartsWith("Your captains ", StringComparison.Ordinal) && plate != ForecastText.Thinking, $"the window before a battle says \"{plate}\" like the map, not \"{warning}\"");
    }

    /// <summary>What captains say in the window before a battle, without the line breaks that only make it fit.</summary>
    private string WarningInDialog()
    {
        ForecastLabel label = main.Dialog.FindChildren("*", nameof(Label), recursive: true, owned: false).OfType<ForecastLabel>().Single();
        Check(label.GetLineCount() == label.Text.Split('\n').Length, $"no word stands alone in a line of its own: \"{label.Text}\"");
        return label.Text.Replace(",\n", ", ", StringComparison.Ordinal);
    }
}
