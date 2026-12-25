using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

internal sealed partial class SmokeTest
{
    /// <summary>
    /// A lord falls, and the player hears at once what brings them back. Healers do it, and they heal an army that comes home. Both take
    /// two clicks, and everybody can see what it costs and why it is not possible now.
    /// </summary>
    /// <param name="pictures">What the names of the pictures begin with.</param>
    private async Task HaveHealersHelp(string pictures)
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        await WaitUntil(() => main.IsPlayersTurn);
        CampaignState state = session.Truth.State;
        Player player = state.Players[session.HumanPlayer];
        Site capital = session.HumanPlaces.Single();
        (Army army, Army rival) = (session.HumanArmies.Single(), RivalOf(session));
        (GridPoint field, GridPoint far) = ((await OpenTilesNear(session.Truth, capital.Position)).First(), rival.Position);
        const string ToBring = "Bring back: Captain";
        Check(!ButtonsNamed("Healers").Any() && !main.TurnList.Rows.Any(row => row.Text == ToBring), "nobody speaks of healers before somebody needs them");

        // The lord falls with the whole army.
        Squad lord = Squad.Fresh(session.Content, army.Squads[0].Id, "base:captain", level: 3);
        Arrange(session, () => (army.Position, player.Gold) = (field, 300));
        Meet(session, strong: rival, weak: army);
        Arrange(session, () =>
        {
            army.Squads[0] = lord;
            lord.FigureHealth[0] = 40;
        });
        await SendToArmy(rival.Position);
        await Choose("Automatic");
        Check(player.Fallen is [{ Hero: { Level: 3 } fallen }] && fallen.Id == lord.Id && player.Lord is null, "the game remembers the lord who has fallen");
        Check(SaidInDialog($"To bring back your Captain, build Healers at {capital.Name}."), $"the window says what brings them back, not \"{string.Join(" | ", WordsInDialog())}\"");
        await Photograph(pictures + "healers-fallen");
        await Choose("Continue");
        Arrange(session, () => rival.Position = far);
        await LookAt(capital);
        Check(main.TurnList.Rows.SingleOrDefault(row => row.Text == ToBring) is { Kind: TurnRowKind.Goal, Detail: "Build: Mages' tower" } first
            && first.Hint.Contains("For the Captain, level 3, they ask 500 gold.\nWhat it takes: 150 gold, at least 8 turns\nMages' tower: 75 gold, 4 turns\nHealers: 75 gold, 4 turns\n", StringComparison.Ordinal),
            $"the list knows what to build first, and what all of it takes: \"{string.Join(" | ", main.TurnList.Rows.Select(row => $"{row.Text}: {row.Detail}, {row.Hint}"))}\"");

        // Healers need the tower. Their card says what they are good for.
        Arrange(session, () => capital.Buildings.AddRange(["base:mages-tower", "base:smithy"]));
        await LookAt(capital);
        main.TurnList.Rows.Single(row => row.Text == ToBring).Pressed!();
        await NextFrames();
        IReadOnlyList<string> lines = BuildingText.Of(session.View, capital, session.Content.Buildings["base:healers"]);
        Check(main.TownScreen.Town == capital && lines.Contains("Heals armies here, 30% in a turn") && lines.Contains(HealerText.Returns) && ButtonNamed("Healers").TooltipText.Contains("for 10% of what the wounds are worth", StringComparison.Ordinal),
            $"the card in the town says what healers do, not \"{string.Join(" | ", lines)}\"");
        await RestMouseOn(ButtonNamed("Healers"));
        await Photograph(pictures + "healers-to-build");
        await Choose("Healers");
        await Press(Key.Escape);
        Check(main.TurnList.Rows.Single(row => row.Text == ToBring).Detail == "Healers: 4 turns left", "the list says when they are ready");
        LetItStand(session, capital);

        string news = BuildingText.OpenedBy(session.View, capital, [session.Content.Buildings["base:healers"]]);
        Check(news == "Can come back: Captain", $"the news of the first healers say for whom they are good, not \"{news}\"");

        // Whoever is not wanted back is out of the list with a right-click. For the best of the others it says how much gold is missing.
        Squad unwanted = Squad.Fresh(session.Content, 9999, "base:warrior", level: 1);
        unwanted.FigureHealth.Clear();
        Arrange(session, () =>
        {
            player.Gold = 499;
            player.Fallen.Add(new FallenHero(1, unwanted));
        });
        await LookAt(capital);
        Check(main.TurnList.Rows.Single(row => row.Text.StartsWith("Bring back: ", StringComparison.Ordinal)) is { Kind: TurnRowKind.Order, Text: "Bring back: Warrior", Detail: "Level 1, for 300 gold" }, "the list names somebody for whom there is enough gold");
        main.TurnList.Rows.Single(row => row.Text == "Bring back: Warrior").Hide!();
        await NextFrames();
        Check(main.TurnList.Rows.Single(row => row.Text.StartsWith("Bring back: ", StringComparison.Ordinal)) is { Kind: TurnRowKind.Goal, Text: ToBring, Detail: "1 gold missing" }, $"the list says how much is missing: \"{string.Join(" | ", main.TurnList.Rows.Select(row => $"{row.Text}: {row.Detail}"))}\"");
        Arrange(session, () => player.Fallen.RemoveAll(fallen => fallen.Hero == unwanted));

        // Without enough gold the card says what it costs.
        main.TurnList.Rows.Single(row => row.Text == ToBring).Pressed!();
        await NextFrames();
        Check(ButtonNamed("Captain, level 3") is { Disabled: true } card && card.Text.Contains("\nBring back: 500 gold", StringComparison.Ordinal) && WordsInDialog().Any(words => words.Contains("No army of yours stands here.", StringComparison.Ordinal)),
            $"the window says whom they could bring back for how much: \"{string.Join(" | ", WordsInDialog())}\"");
        await Photograph(pictures + "healers-too-dear");
        await Press(Key.Escape);

        // Two clicks bring the captain back, as a champion who can become the lord again.
        Arrange(session, () => player.Gold = 800);
        await LookAt(capital);
        Check(main.TurnList.Rows.Single(row => row.Text == ToBring) is { Kind: TurnRowKind.Order, Detail: "Level 3, for 500 gold" }, "the list leads to healers who can bring somebody back");
        await Choose("Healers");
        await RestMouseOn(ButtonNamed("Captain, level 3"));
        Check(ButtonNamed("Captain, level 3").TooltipText.Contains($"\nFell in turn {state.Turn}. Joins the army here, or forms a new one", StringComparison.Ordinal), $"it says where they come back, not \"{ButtonNamed("Captain, level 3").TooltipText}\"");
        await Photograph(pictures + "healers-bring-back");
        await Choose("Captain, level 3");
        army = session.HumanArmies.Single();
        Check(player.Gold == 300 && player.Fallen.Count == 0 && player.Lord is null && army.Position == capital.Position && army.Squads is [{ Level: 3, Movement: 0, FigureHealth: [1] }] && main.Message == $"Captain, level 3, is back at {capital.Name}, hardly alive. They can be your lord now.",
            $"a champion is back, and nobody is the lord yet: \"{main.Message}\"");
        Check(main.TurnList.Rows.First(row => row.Kind == TurnRowKind.Order).Text == "Choose a lord", "the list says first that they can lead again");
        await Photograph(pictures + "healers-back");

        // An army with half of its health comes home, and hears of the healers on the plate over the town.
        Arrange(session, () =>
        {
            (player.Gold, army.Position) = (5000, StepsFrom(session.Truth, capital.Position).First());
            army.Squads.Clear();
            army.Squads.AddRange(ManySquads.Select(unit => Squad.Fresh(session.Content, state.TakeId(), unit, level: 1)));
            foreach (Squad squad in army.Squads)
            {
                squad.FigureHealth.RemoveRange(0, squad.FigureHealth.Count / 2);
                squad.FigureHealth[0] /= squad.FigureHealth.Count == 1 ? 2 : 1;
            }
        });
        await LookAt(capital.Position);
        await SendTo(capital.Position);
        await WaitUntil(() => !main.World.IsMarching);
        int price = session.View.HealingOfferAt(capital).Price;
        Check(main.World.Answer is { } arrived && arrived.Detail.Contains($"Healers can heal your army for {EffectText.Gold(price)} gold", StringComparison.Ordinal), $"the map says what the healers can do, not \"{main.World.Answer}\"");
        await SavePicture(pictures + "healers-arrived");
        await WaitUntil(() => main.World.Answer is null);
        await LookAt(capital);
        Check(main.TurnList.Rows.Single(row => row.Text == $"Heal: {capital.Name}").Detail == $"For {EffectText.Gold(price)} gold", "the list leads to them too");
        await Photograph(pictures + "healers-place");

        // Whoever cannot pay for it reads what it costs, and only then of those who have fallen, whose cards are below. However many
        // they are, the window fits on the screen.
        Arrange(session, () =>
        {
            player.Gold = price - 1;
            foreach (int number in Enumerable.Range(1, 20))
            {
                Squad hero = Squad.Fresh(session.Content, 9999 + number, "base:warrior", level: number);
                hero.FigureHealth.Clear();
                player.Fallen.Add(new FallenHero(number, hero));
            }
        });
        await LookAt(capital);
        await Choose("Healers");
        Check(WordsInDialog().Any(words => words.Contains($" need it now, for {EffectText.Gold(price)} gold.\n", StringComparison.Ordinal) && words.EndsWith("without artifacts:", StringComparison.Ordinal)) && !Find<Button>(main.Dialog.Panel).Any(button => button.Text.StartsWith("Heal ", StringComparison.Ordinal)),
            $"the window says what is missing to heal the army: \"{string.Join(" | ", WordsInDialog())}\"");
        Rect2 panel = main.Dialog.Panel.GetGlobalRect();
        Check(main.Dialog.GetGlobalRect().Encloses(panel) && panel.Encloses(ButtonNamed("Back").GetGlobalRect()) && Find<Button>(main.Dialog.Panel).Count(button => button.Text.StartsWith("Warrior, level ", StringComparison.Ordinal)) == 20,
            $"there is room for all who have fallen, not {panel} in {main.Dialog.GetGlobalRect()}");
        await Photograph(pictures + "healers-many");
        await Press(Key.Escape);
        Arrange(session, () =>
        {
            player.Gold = 5000;
            player.Fallen.Clear();
        });

        // Where a rogue has damaged something, there are no healers today.
        Arrange(session, () => capital.IsResting = true);
        await LookAt(capital);
        Check(ButtonNamed("Healers") is { Disabled: true, TooltipText: "This place is damaged. Healers can help nobody here today." } && !main.TurnList.Rows.Any(row => row.Text.StartsWith("Heal: ", StringComparison.Ordinal)),
            "healers can do nothing at a damaged place, and the button says why");
        Arrange(session, () => capital.IsResting = false);
        await LookAt(capital);

        // One answer heals everybody. That works once in a turn.
        int before = army.Squads.Sum(squad => squad.FigureHealth.Sum());
        await Choose("Healers");
        string heal = $"Heal {army.Squads.Count} squads: {EffectText.Gold(price)} gold";
        Check(WordsInDialog().First() == $"Healers: {capital.Name}" && ButtonsNamed(heal).Any(), $"the window has a price for all of them, not \"{string.Join(" | ", Find<Button>(main.Dialog.Panel).Select(button => button.Text))}\"");
        await Photograph(pictures + "healers");
        await Choose(heal);
        Check(!main.Dialog.Visible && player.Gold == 5000 - price && army.Squads.Sum(squad => squad.FigureHealth.Sum()) > before && army.Squads.TrueForAll(squad => squad is { HealedToday: true, Movement: 0 }), $"the army is healed and stays: \"{main.Message}\"");
        Check(!main.TurnList.Rows.Any(row => row.Text.StartsWith("Heal: ", StringComparison.Ordinal)) && ButtonNamed("Healers") is { Disabled: true } done && done.TooltipText.StartsWith("They have healed everybody here today.", StringComparison.Ordinal), "after that they can do nothing more today, and the button says so");
        await Photograph(pictures + "healers-done");
        await Choose("Enter town");
        Check(ButtonsNamed("Healers").Any(button => button is not BuildingCard && button.Disabled) && ButtonsNamed("Equip").Any(), "the town has the same buttons");
        await Photograph(pictures + "healers-town");
        await Press(Key.Escape);
    }
}
