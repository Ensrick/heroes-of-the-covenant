using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>How a champion takes a path at an academy, and what the player reads and sees of it afterwards.</summary>
internal sealed partial class SmokeTest
{
    private const string WarriorAndMage = "base:warrior-and-mage";
    private const string MageAndWarrior = "base:mage-and-warrior";

    /// <summary>
    /// The cards say what each step of an academy teaches, the list tells once that somebody could take a path, and the window of the schools
    /// offers it. Whoever is on one has it in the line of their level, and learns the later steps wherever they are.
    /// </summary>
    /// <param name="pictures">What the names of the pictures begin with.</param>
    private async Task TakeAPath(string pictures)
    {
        (GameSession session, _, Site capital) = await BeginWithGold(2000);
        Army army = session.HumanArmies.Single();
        Campaign campaign = session.Truth;
        GameContent content = session.Content;
        PathRules rules = content.Rules.Paths;
        BuildingDef[] steps = [BuildingOf(session, "magic-academy"), BuildingOf(session, "magic-academy-2"), BuildingOf(session, "magic-academy-3")];
        (Squad warrior, Squad mage) = (null!, null!);
        Arrange(session, () =>
        {
            capital.Buildings.AddRange(content.NeededFor(steps[0], capital.Buildings).SkipLast(1).Select(step => step.Id));
            army.Position = capital.Position;
            army.Squads.RemoveRange(2, army.Squads.Count - 2);
            warrior = Squad.Fresh(content, campaign.State.TakeId(), "base:warrior", rules.Level);
            mage = Squad.Fresh(content, campaign.State.TakeId(), MageId, level: 5);
            warrior.Skills.AddRange(["base:archery", "base:healing"]);
            mage.Skills.AddRange(["base:archery", "base:fighting", "base:scouting", "base:protection"]);
            (warrior.Specialization, mage.Specialization) = ("base:logistics", "base:healing");
            army.Squads.AddRange([warrior, mage]);
        });
        (string name, string mages) = (content.Units[warrior.Unit].Name, content.Units[mage.Unit].Name);
        PathDef path = content.Paths[WarriorAndMage];
        await LookAt(capital);
        Check(!ButtonsNamed("Study").Any(), "there is no button where nobody teaches");
        await Choose("Enter town");
        await ShowGuildOf(steps[0]);
        foreach ((BuildingDef step, string taught) in steps.Zip((string[])["Mage and warrior: Stand Together", "Mage and warrior: Leads From the Front", "Mage and warrior: Heavy Blows"]))
        {
            string written = string.Join(' ', CardOf(step).Written);
            Check(written.Contains(taught, StringComparison.Ordinal), $"the card of '{step.Name}' says what it teaches, not \"{written}\"");
        }

        await ScrollTo(CardOf(steps[0]));
        await RestMouseOn(CardOf(steps[0]));
        Check(CardOf(steps[0]).TooltipText.Contains($"It takes {rules.Turns} turns and {rules.Price} gold", StringComparison.Ordinal), $"its explanation says what a path takes, not \"{CardOf(steps[0]).TooltipText}\"");
        CheckAllOfItIsSeen("an academy that can be built");
        await Photograph($"{pictures}path-academy");
        await Press(Key.Escape);
        await Press(Key.Escape);

        Arrange(session, () => capital.Buildings.Add(steps[0].Id));
        await LookAt(capital);
        Check(RowOf($"Path: {name}") is { } row && row.Detail == $"At {capital.Name}" && RowOf($"Path: {mages}") is not null && RowOf($"Study: {name}") is null, $"the list tells who could take a path here: {RowsInTheList()}");
        await Photograph($"{pictures}path-place");
        await Choose("Study");
        Check(WordsInDialog().First() == $"{name}, level {rules.Level}: choose what to study", $"whoever could take one comes first: {string.Join(" | ", WordsInDialog())}");
        ChoiceButton[] offered = [.. Find<Button>(main.Dialog).OfType<ChoiceButton>()];
        Check(offered.Length == 1 && offered[0].Text == $"{path.Name}\nTend the Wounded and 60 mana\n{rules.Price} gold, {rules.Turns} turns", $"the window says what it gives and takes: {string.Join(" | ", offered.Select(button => button.Text))}");
        Check(offered.All(button => button.LeastWidth <= button.Size.X), "the words of each of them fit");
        await RestMouseOn(ButtonNamed(path.Name));
        CheckAllOfItIsSeen("a path");
        await Photograph($"{pictures}path");
        await Choose($"Next: {mages}, level 5");
        await RestMouseOn(ButtonNamed(content.Paths[MageAndWarrior].Name));
        CheckAllOfItIsSeen("the path of a mage");
        await Photograph($"{pictures}path-of-a-mage");
        while (WordsInDialog().First() != $"{name}, level {rules.Level}: choose what to study")
        {
            await PressNext();
        }

        await Choose(path.Name);
        int until = session.View.State.Turn + rules.Turns;
        Check(!main.Dialog.Visible && warrior.Study == new Study(capital.Id, null, until, rules.Price, path.Id) && session.View.State.Players[session.HumanPlayer].Gold == 2000 - rules.Price, $"one click pays, and they begin: \"{main.Message}\"");
        Check(main.Message.Contains($"learns the path of {PathText.Small(path.Name)} at {capital.Name}. That takes until turn {until}, and they stay there", StringComparison.Ordinal), $"the line at the top says until when, not \"{main.Message}\"");
        SquadCard card = main.Squads.ElementAt(army.Squads.IndexOf(warrior));
        await RestMouseOn(card);
        Check(!card.ButtonPressed && card.TooltipText.Contains($"Studies {path.Name} until turn {until}", StringComparison.Ordinal), $"the card says what they are about to become, not \"{card.TooltipText}\"");
        await MoveMouse(main.GetViewport().GetVisibleRect().GetCenter(), by: Vector2.One, held: 0);
        for (int turn = 0; turn < rules.Turns; turn++)
        {
            await EndTurn();
        }

        Check(warrior.Path == path.Id && RowOf($"Path: {path.Name}") is not null, $"they are on it, and the list says so: {RowsInTheList()}");
        await Photograph($"{pictures}path-taken");

        // Somebody who knows as much as a champion can has the longest explanation of all.
        Arrange(session, () =>
        {
            capital.Buildings.AddRange([steps[1].Id, steps[2].Id]);
            (mage.Path, mage.PathStep) = (MageAndWarrior, 3);
            mage.Studied.AddRange(["base:healing", "base:concentration", "base:concentration"]);
            (mage.Level, mage.Kit) = (14, new Kit(1, Blessing: 1, Armour: 2));
        });
        await EndTurn();
        Check(warrior.PathStep == 3 && RowOf($"Learned: {PathText.Gives(content, path.Steps[2])}") is not null, $"what the academy teaches now everybody on the path knows: {RowsInTheList()}");
        await LookAt(capital);
        foreach ((Squad champion, string picture) in ((Squad, string)[])[(warrior, "path-card"), (mage, "path-longest")])
        {
            card = main.Squads.ElementAt(army.Squads.IndexOf(champion));
            await ScrollTo(card);
            await MoveMouse(card.GetGlobalRect().GetCenter(), by: Vector2.One, held: 0);
            await main.ToSignal(main.GetTree().CreateTimer(1), SceneTreeTimer.SignalName.Timeout);
            Check(card.TooltipText.Contains($"Level {champion.Level}{PathText.Of(session.View, champion)}", StringComparison.Ordinal) && session.View.AbilitiesOf(champion).All(ability => card.TooltipText.Contains(ability.Name, StringComparison.Ordinal)),
                $"the card says what they are as well, and all that they can do, not \"{card.TooltipText}\"");
            CheckAllOfItIsSeen($"a champion on the path {content.Paths[champion.Path!].Name}");
            await Photograph($"{pictures}{picture}");
        }

        // The panel about them tells of every step, and of those that they have not taken yet.
        Arrange(session, () => mage.PathStep = 2);
        await LookAt(capital);
        card = main.Squads.ElementAt(army.Squads.IndexOf(mage));
        await ScrollTo(card);
        await DoubleClickAt(card.GetGlobalRect().GetCenter());
        await NextFrames();
        UnitPanel panel = PanelOfRecruit ?? throw new InvalidOperationException("No panel opens for a champion of the army.");
        string told = $"Their path: {PathText.Small(content.Paths[MageAndWarrior].Name)}\nStep 1: Stand Together\nStep 2: Leads From the Front\nStep 3, not taken yet: Heavy Blows and 60 mana\n";
        Check(panel.Sheet!.Rest.StartsWith(told, StringComparison.Ordinal), $"the panel tells of their path, not \"{panel.Sheet.Rest}\"");
        CheckPanel(panel);
        await Photograph($"{pictures}path-in-panel");
        await Press(Key.Escape);
        await MoveMouse(main.GetViewport().GetVisibleRect().GetCenter(), by: Vector2.One, held: 0);

        async Task PressNext() => await Choose(Find<Button>(main.Dialog).First(button => button.Text.StartsWith("Next: ", StringComparison.Ordinal)).Text);
    }

    /// <summary>A mage with every spell and the orders of a warrior has the most buttons of all, and all of them can be read and used.</summary>
    private async Task FightWithMoreAbilities(string pictures)
    {
        Squad mage = null!;
        GameSession session = await WalkIntoBattle($"{pictures}path-world", before: session =>
        {
            Site capital = session.HumanPlaces.Single();
            Arrange(session, () => capital.Buildings.AddRange(session.Content.Buildings.Values.Where(session.Content.Teaches)
                .SelectMany(session.Content.WayTo).Select(building => building.Id).Distinct().Except(capital.Buildings).ToArray()));
            mage = AddMages(session, capital)[0];
            Arrange(session, () => (mage.Path, mage.PathStep) = (MageAndWarrior, 3));
        });
        (bool actAlone, double speed) = (Settings.ChampionsActAlone, Settings.BattleSpeed);
        Settings.ChampionsActAlone = false;
        await Choose("Fight");
        BattleView view = main.CurrentBattle!;
        Settings.BattleSpeed = 1;
        BattleSquad caster = view.Battle.Squads.Single(squad => squad.SquadId == mage.Id);
        await SelectByCard(view, caster);
        string[] orders = [.. caster.Abilities.Select(ability => ability.Name)];
        string[] names = [.. orders, .. caster.Spells.Select(spell => spell.Name)];
        Check(orders.Length == 2 && caster.Spells.Count > 1, $"the mage has orders beside the spells: {string.Join(", ", names)}");
        Rect2 screen = main.GetViewport().GetVisibleRect();
        foreach (string name in names)
        {
            ActionButton button = SkillNamed(name);
            Check(screen.Encloses(button.GetGlobalRect()) && (!orders.Contains(name) || ActionBar.HasRoomForName(button)), $"the button of {name} can be seen and its name read, but it is at {button.GetGlobalRect()} on {screen}");
        }

        await RestMouseOn(SkillNamed(StandTogether));
        CheckAllOfItIsSeen(StandTogether);
        await Photograph($"{pictures}path-in-battle");
        await Click(SkillNamed(StandTogether).GetGlobalRect().GetCenter());
        await NextFrames();
        Check(caster.Voices.Any(voice => voice.Ability.Name == StandTogether), "a mage can use what they learned from warriors");
        await MoveMouse(EmptiestSpot(view), Vector2.One, 0);
        await Choose("Automatic");
        Settings.BattleSpeed = Settings.FastestSpeed;
        await RunUntil(view, () => view.Battle.IsOver);
        await WaitUntil(() => main.CurrentBattle is null);
        await Choose("Continue");
        (Settings.ChampionsActAlone, Settings.BattleSpeed) = (actAlone, speed);
    }
}
