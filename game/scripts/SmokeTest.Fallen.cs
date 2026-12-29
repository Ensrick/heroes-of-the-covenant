using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <content>Who is dead and who is only injured, and how the dead come back.</content>
internal sealed partial class SmokeTest
{
    /// <summary>
    /// A lord and two squads go ahead of a strong army. All three go down, and the field, the cards and the line at the top say what has
    /// become of each: two are dead, and one lives if the player wins. The other lord goes down as well, and would only live if the
    /// others won. The player wins, and reads in the window after it that their own lord is dead all the same, what brings them back
    /// and what it costs. A temple does it, in two clicks.
    /// </summary>
    /// <param name="pictures">What the names of the pictures begin with.</param>
    private async Task LoseAHeroInAVictory(string pictures)
    {
        const int Level = 5;
        GameSession session = NewGame("Order");
        main.StartSession(session);
        await WaitUntil(() => main.IsPlayersTurn);
        string captain = TitleOf("base:captain");
        string toBring = $"Bring back: {captain}";
        CampaignState state = session.Truth.State;
        Player player = state.Players[session.HumanPlayer];
        Site capital = session.HumanPlaces.Single();
        (Army army, Army rival) = (session.HumanArmies.Single(), RivalOf(session));
        Player loser = state.Players[rival.Owner];
        GridPoint field = (await OpenTilesNear(session.Truth, capital.Position)).First();
        Arrange(session, () =>
        {
            army.Position = field;
            GiveGold(session, 300);
        });
        Meet(session, strong: rival, weak: army);
        Arrange(session, () =>
        {
            Squad lord = Fallible("base:captain", Level, isInjured: false);
            lord.FigureHealth[0] = 60;
            army.Squads.Clear();
            army.Squads.AddRange([lord, Fallible("base:light-infantry", level: 2, isInjured: true), Fallible("base:archer", level: 1, isInjured: false)]);
            army.Squads.AddRange(Enumerable.Range(0, 5).Select(_ => Squad.Fresh(session.Content, state.TakeId(), "base:heavy-cavalry", Level)));
            player.Lord = lord.Id;

            // Their lord has nowhere to go, so they stay until they go down.
            Squad other = Fallible("base:captain", level: 1, isInjured: true);
            (loser.Lord, rival.HasFled) = (other.Id, true);
            rival.Squads.Clear();
            rival.Squads.Add(other);
            rival.Squads.AddRange(Enumerable.Range(0, 3).Select(_ => Squad.Fresh(session.Content, state.TakeId(), "base:ogre", level: 1)));
        });
        await Press(Key.Tab);
        await LookAt(field);
        Check(!main.TurnList.Rows.Any(row => row.Text == toBring) && !ButtonsNamed("Bring back").Any(), "nobody speaks of the dead before somebody is");

        // The card of the army says it before any battle.
        string chance = $"Survives a fall in a victory: 29% at level {Level}";
        SquadCard champion = main.Squads.First();
        Check(champion.TooltipText.Contains(", your lord: 1% health", StringComparison.Ordinal) && champion.TooltipText.Contains($"\n{chance}\n", StringComparison.Ordinal), $"the card of a champion who is nearly dead says \"{chance}\", not \"{champion.TooltipText}\"");
        await RestMouseOn(champion);
        await Photograph(pictures + "fallen-chance");
        await SendToArmy(rival.Position);
        await Choose("Fight");

        // The three go ahead alone, and nobody comes to help them.
        BattleView view = main.CurrentBattle!;
        Battle battle = view.Battle;
        BattleSquad[] ours = [.. battle.Squads.Where(squad => squad.Side == view.Side)];
        (BattleSquad hero, BattleSquad injured, BattleSquad dead) = (ours[0], ours[1], ours[2]);
        foreach (BattleSquad squad in ours)
        {
            BattleSquad ogre = battle.Squads.Last(other => other.Side != view.Side);
            battle.Give(new BattleCommand(view.Side, squad.Index, squad == hero || squad == injured || squad == dead ? SquadOrder.AttackSquad(ogre.Index) : SquadOrder.Hold));
        }

        await RunUntil(view, () => battle.IsOver || hero.IsDown);
        Check(!battle.IsOver && view.Notice == "Your lord is dead." && view.Effects.Tellings.Any(telling => telling.Squad == hero && telling.Text == "Dead"), $"nobody can miss that the lord is dead: \"{view.Notice}\"");
        await Photograph(pictures + "fallen-lord");
        await RunUntil(view, () => battle.IsOver || injured.IsDown);
        Check(!battle.IsOver && injured.IsInjured && view.Effects.Tellings.Where(telling => telling.Squad == injured).All(telling => telling.Text == "Injured: lives if you win"), "a squad is only injured, and the field says what that means");
        await Photograph(pictures + "fallen-injured");
        await RunUntil(view, () => battle.IsOver || dead.IsDown);
        Check(!battle.IsOver && !dead.IsInjured, "the other one is dead");
        await RunUntil(view, () => battle.IsOver || view.Effects.Tellings.All(telling => telling.Squad != injured));
        string[] cards = [.. Find<Control>(main.Cards.Ours).Select(card => card.TooltipText).Where(text => text.Length > 0)];
        Check(cards.Any(text => text.Contains(": injured, lives if you win", StringComparison.Ordinal)) && cards.Any(text => text.Contains(", your lord: dead", StringComparison.Ordinal)) && cards.Any(text => text.Contains(": lost", StringComparison.Ordinal)),
            $"the cards say what has become of everybody: \"{string.Join(" | ", cards.Select(text => string.Join(' ', text.Split('\n').Take(4))))}\"");
        await Photograph(pictures + "fallen-battle");

        // Of the others one learns just as much.
        BattleSquad theirs = battle.Squads.Single(squad => squad.SquadId == loser.Lord);
        foreach (BattleSquad squad in ours.Where(squad => squad.IsActive))
        {
            battle.Give(new BattleCommand(view.Side, squad.Index, SquadOrder.AttackSquad(theirs.Index)));
        }

        const string Theirs = "Their lord is injured, and lives if they win.";
        await RunUntil(view, () => battle.IsOver || theirs.IsDown);
        Check(!battle.IsOver && view.Effects.Tellings.Any(telling => telling.Squad == theirs && telling.Text == "Injured: lives if they win"),
            $"the field says of the lord of the others what would save them, not \"{string.Join(" | ", view.Effects.Tellings.Select(telling => telling.Text))}\"{(battle.IsOver ? ", but the battle is over" : string.Empty)}");

        // At the top one is told of one champion after the other, each for as long as it takes to read it. The battle must not be over by then.
        double speed = Settings.BattleSpeed;
        Settings.BattleSpeed = 1;
        await RunUntil(view, () => battle.IsOver || view.Notice == Theirs);
        Settings.BattleSpeed = speed;
        Check(!battle.IsOver, "so does the line at the top, while the others still fight");
        await Photograph(pictures + "fallen-theirs");
        await Choose("Automatic");
        await RunUntil(view, () => battle.IsOver);
        Check(!battle.HasLost(view.Side) && battle.Outcome != BattleOutcome.Stalemate, "the others win");
        await WaitUntil(() => main.CurrentBattle is null && main.Dialog.Visible);

        // The window after a victory begins with the dead.
        string help = $"A temple can bring them back for 700 gold, but you have none. Build Town temple at {capital.Name}: 75 gold, 5 turns.";
        Check(WordsInDialog().First() == "Victory, but your lord is dead" && SaidInDialog($"Your lord is dead: the {captain}, level {Level}. {help}")
            && SaidInDialog($"Went down and was only injured: {TitleOf("base:light-infantry")}. What is left of them is hardly alive.") && WordsInDialog().Any(words => words.Contains("You have no lord now, and without one your army needs more goods. ", StringComparison.Ordinal)),
            $"the window says who is dead, who was only injured and what helps, not \"{string.Join(" | ", WordsInDialog())}\"");
        await Photograph(pictures + "fallen-victory");
        await Choose("Continue");
        Check(player.Fallen is [{ Hero: { Level: >= Level } fallen }] && fallen.Id == hero.SquadId && player.Lord is null && army.Squads.Exists(squad => squad.Id == injured.SquadId && squad.FigureHealth is [1]) && !army.Squads.Exists(squad => squad.Id == dead.SquadId),
            "the game remembers the lord, the injured are back with the army, and the dead are not");
        Check(loser.Lord is null && loser.Fallen.Exists(lost => lost.Hero.Id == theirs.SquadId), "whoever was only injured and has lost is dead");
        await LookAt(capital);
        Check(main.TurnList.Rows.SingleOrDefault(row => row.Text == toBring) is { Kind: TurnRowKind.Goal, Detail: "Build: Town temple" } first
            && first.Hint.Contains($"The {captain}, level {Level}, comes back for 700 gold.\nWhat it takes: 75 gold, at least 5 turns\nTown temple: 75 gold, 5 turns", StringComparison.Ordinal),
            $"the list knows what to build, and what it takes: \"{string.Join(" | ", main.TurnList.Rows.Select(row => $"{row.Text}: {row.Detail}, {row.Hint}"))}\"");
        Check(session.View.State.Players[session.HumanPlayer].Chronicle.Entries.Exists(entry => ChronicleText.Sum(session, entry).StartsWith("Your lord fell", StringComparison.Ordinal)), "the chronicle tells of it");

        // While the only place for it is damaged, the same line says why nothing begins there.
        Arrange(session, () => capital.IsResting = true);
        await LookAt(capital);
        Check(main.TurnList.Rows.Single(row => row.Text == toBring).Hint.Contains($"\n{DeedText.Damaged}\nA click opens", StringComparison.Ordinal), "the list says that nothing is built at a damaged place");
        Arrange(session, () => capital.IsResting = false);
        await LookAt(capital);

        // The card in the town says what the building is good for.
        main.TurnList.Rows.Single(row => row.Text == toBring).Pressed!();
        await NextFrames();
        BuildingDef temple = session.Content.Buildings["base:town-temple"];
        IReadOnlyList<string> lines = BuildingText.Of(session.View, capital, temple);
        Check(main.TownScreen.Town == capital && lines.Contains(FallenText.Returns) && ButtonNamed("Town temple").TooltipText.Contains("It brings back champions who are dead and share the faith of the town", StringComparison.Ordinal),
            $"the card in the town says what a temple does, not \"{string.Join(" | ", lines)}\"");
        await RestMouseOn(ButtonNamed("Town temple"));
        await Photograph(pictures + "fallen-to-build");
        await Choose("Town temple");
        await Press(Key.Escape);
        Check(main.TurnList.Rows.Single(row => row.Text == toBring).Detail == "Town temple: 5 turns left", "the list says when it is ready");
        LetItStand(session, capital);
        string news = BuildingText.OpenedBy(session.View, capital, [temple]);
        Check(news.Split('\n').Contains($"Can come back: {captain}"), $"the news of the first temple say for whom it is good, not \"{news}\"");
        await BringTheHeroBack(session, capital, toBring, Level, pictures);

        Squad Fallible(string unit, int level, bool isInjured) => Squad.Fresh(session.Content, IdFor(session, unit, level, isInjured), unit, level);
    }

    /// <summary>With a temple the list, the panel of the town and the town lead to the window where a click brings somebody back.</summary>
    private async Task BringTheHeroBack(GameSession session, Site capital, string toBring, int level, string pictures)
    {
        CampaignState state = session.Truth.State;
        Player player = state.Players[session.HumanPlayer];
        Army army = session.HumanArmies.Single();

        // Whoever is not wanted back is out of the list with a right-click. For the best of the others it says how much gold is missing.
        Squad unwanted = Squad.Fresh(session.Content, 9999, "base:warrior", level: 1);
        unwanted.FigureHealth.Clear();
        string notWanted = $"Bring back: {TitleOf(unwanted)}";
        Arrange(session, () =>
        {
            GiveGold(session, 699);
            player.Fallen.Add(new FallenHero(1, unwanted));
        });
        await LookAt(capital);
        Check(main.TurnList.Rows.Single(row => row.Text.StartsWith("Bring back: ", StringComparison.Ordinal)) is { Kind: TurnRowKind.Order, Detail: "Level 1, for 300 gold" } other && other.Text == notWanted, "the list names somebody for whom there is enough gold");
        main.TurnList.Rows.Single(row => row.Text == notWanted).Hide!();
        await NextFrames();
        Check(main.TurnList.Rows.Single(row => row.Text.StartsWith("Bring back: ", StringComparison.Ordinal)) is { Kind: TurnRowKind.Goal, Detail: "1 gold missing" } missing && missing.Text == toBring, $"the list says how much is missing: \"{string.Join(" | ", main.TurnList.Rows.Select(row => $"{row.Text}: {row.Detail}"))}\"");
        Arrange(session, () => player.Fallen.RemoveAll(fallen => fallen.Hero == unwanted));

        // Without enough gold the card says what it costs.
        string card = OnCard("base:captain", level);
        main.TurnList.Rows.Single(row => row.Text == toBring).Pressed!();
        await NextFrames();
        Check(ButtonNamed(card) is { Disabled: true } dear && dear.Text.Contains("\nBring back: 700 gold", StringComparison.Ordinal) && WordsInDialog().First() == $"Bring back: {capital.Name}", $"the window says whom it can bring back for how much: \"{string.Join(" | ", WordsInDialog())}\"");
        await Photograph(pictures + "fallen-too-dear");
        await Press(Key.Escape);

        // Two clicks bring the captain back, as a champion who can become the lord again.
        Arrange(session, () =>
        {
            army.Position = capital.Position;
            GiveGold(session, 1000);
        });
        await LookAt(capital);
        Check(main.TurnList.Rows.Single(row => row.Text == toBring) is { Kind: TurnRowKind.Order, Detail: "Level 5, for 700 gold" }, "the list leads to the temple that can bring somebody back");
        string[] rows = [.. main.TurnList.Rows.Select(row => row.Text)];
        Check(Array.IndexOf(rows, toBring) == Array.IndexOf(rows, "Recruit a champion") + 1, $"without a lord that stands right below the other way to have one: \"{string.Join(" | ", rows)}\"");
        Check(ButtonNamed("Bring back").TooltipText == "The temple can bring back 1 champion of yours who is dead.", $"the button in the panel says for whom, not \"{ButtonNamed("Bring back").TooltipText}\"");
        await Photograph(pictures + "fallen-place");

        // Where a rogue has damaged something, the temple is closed today like everything else, and nobody has to build another one.
        Arrange(session, () => capital.IsResting = true);
        await LookAt(capital);
        Check(ButtonNamed("Bring back") is { Disabled: true, TooltipText: "This place is damaged. Nobody can come back here today." } && !main.TurnList.Rows.Any(row => row.Text == toBring),
            "nobody comes back at a damaged place, and the button says why");
        Arrange(session, () => capital.IsResting = false);
        await LookAt(capital);
        await Choose("Bring back");
        await RestMouseOn(ButtonNamed(card));
        Check(ButtonNamed(card).TooltipText.Contains($"\nFell in turn {state.Turn}. Joins the army here, or forms a new one", StringComparison.Ordinal), $"it says where they come back, not \"{ButtonNamed(card).TooltipText}\"");
        await Photograph(pictures + "fallen-bring-back");
        await Choose(card);
        Check(player.Gold == 300 && player.Fallen.Count == 0 && player.Lord is null && army.Squads[^1] is { Level: >= 5, Movement: 0, FigureHealth: [1] } && main.Message == $"{card}, is back at {capital.Name}, hardly alive. They can be your lord now.",
            $"a champion is back, and nobody is the lord yet: \"{main.Message}\"");
        Check(main.TurnList.Rows.First(row => row.Kind == TurnRowKind.Order).Text == "Choose a lord" && !ButtonsNamed("Bring back").Any(), "the list says first that they can lead again");
        await Photograph(pictures + "fallen-back");

        // However many they are, the window fits on the screen, and those of another faith come last.
        Arrange(session, () =>
        {
            foreach (int number in Enumerable.Range(1, 20))
            {
                Squad hero = Squad.Fresh(session.Content, 9999 + number, "base:warrior", level: number);
                hero.FigureHealth.Clear();
                player.Fallen.Add(new FallenHero(number, hero));
            }
        });
        await LookAt(capital);
        await Choose("Enter town");
        await Choose("Bring back");
        Rect2 panel = main.Dialog.Panel.GetGlobalRect();
        Check(main.Dialog.GetGlobalRect().Encloses(panel) && panel.Encloses(ButtonNamed("Back").GetGlobalRect()) && Find<Button>(main.Dialog.Panel).Count(button => button.Text.StartsWith($"{TitleOf("base:warrior")}, level ", StringComparison.Ordinal)) == 20,
            $"there is room for all who are dead, not {panel} in {main.Dialog.GetGlobalRect()}");
        await Photograph(pictures + "fallen-many");
        await Press(Key.Escape);
        await Press(Key.Escape);
        await NeedAnotherTemple(session, capital);
    }

    /// <summary>
    /// Somebody of another faith is dead, and a place whose people share it has room for a temple. So the temple of the capital takes
    /// nobody, and says what they need.
    /// </summary>
    private async Task NeedAnotherTemple(GameSession session, Site capital)
    {
        Player player = session.Truth.State.Players[session.HumanPlayer];
        string ours = session.Truth.FaithAt(capital);
        BuildingDef temple = session.Content.Buildings["base:town-temple"];
        Site town = session.Truth.State.Sites.First(site => site.Owner == Player.Nobody && site.People is { } people && people.Faith != ours && session.Truth.PlaceOf(site).HasRoomFor(temple));
        Squad stranger = Squad.Fresh(session.Content, 9998, "base:warrior", level: 1, town.People!.Faith);
        stranger.FigureHealth.Clear();
        Arrange(session, () =>
        {
            town.Owner = session.HumanPlayer;
            GiveGold(session, 5000);
            player.Fallen.Clear();
            player.Fallen.Add(new FallenHero(1, stranger));
        });
        await LookAt(capital);
        Check(ButtonNamed("Bring back").TooltipText == "The temple can bring back nobody of yours.\n1 champion needs a temple of another faith.", $"the button says that nobody can come back here, not \"{ButtonNamed("Bring back").TooltipText}\"");
        await Choose("Bring back");
        Check(ButtonNamed(OnCard(stranger)) is { Disabled: true } card && card.Text.Contains($"\nNeeds a temple of {session.Content.Faiths[town.People!.Faith].Name}", StringComparison.Ordinal), $"the window says which temple they need: \"{string.Join(" | ", WordsInDialog())}\"");
        await Press(Key.Escape);
        Check(main.TurnList.Rows.SingleOrDefault(row => row.Text == $"Bring back: {TitleOf(stranger)}") is { Kind: TurnRowKind.Goal } row && row.Hint.Contains($" of {town.Name}.", StringComparison.Ordinal), $"the list leads to the place of their faith: \"{string.Join(" | ", main.TurnList.Rows.Select(row => $"{row.Text}: {row.Hint}"))}\"");
    }

    /// <summary>
    /// An id with which the dice of the next battle say what a scene needs if all of a squad goes down: that it is dead, or only injured.
    /// Everything else about them stays as the rules have it.
    /// </summary>
    private static int IdFor(GameSession session, string unit, int level, bool isInjured)
    {
        CampaignState state = session.Truth.State;
        ulong dice = Rng.ForPurpose(state.Seed, "battle", state.BattleCount).Save().State;
        int chance = session.Content.Rules.Injuries.ChanceOf(session.Content.Units[unit], level);
        int id = state.TakeId();
        while (Rng.ForPurpose(dice, "injured", id).Chance(chance) != isInjured)
        {
            id = state.TakeId();
        }

        return id;
    }
}
