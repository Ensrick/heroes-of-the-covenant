using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>How a player sends a champion to a school, and what they see until the champion has learned something there.</summary>
internal sealed partial class SmokeTest
{
    /// <summary>
    /// The cards say what each step of a school teaches, the list tells once that somebody could study, and a button there opens the window.
    /// Whoever studies stays behind when the army marches, and the game asks before anything is lost.
    /// </summary>
    /// <param name="pictures">What the names of the pictures begin with.</param>
    private async Task StudyAtASchool(string pictures)
    {
        (GameSession session, _, Site capital) = await BeginWithGold(1000);
        Army army = session.HumanArmies.Single();
        Campaign campaign = session.Truth;
        GameContent content = session.Content;
        StudyRules rules = content.Rules.Studies;
        BuildingDef[] steps = [BuildingOf(session, "military-academy"), BuildingOf(session, "military-academy-2"), BuildingOf(session, "military-academy-3")];
        Squad[] champions = [];
        Arrange(session, () =>
        {
            capital.Buildings.AddRange(content.NeededFor(steps[0], capital.Buildings).SkipLast(1).Select(step => step.Id));
            army.Position = capital.Position;
            army.Squads.RemoveRange(2, army.Squads.Count - 2);
            champions = [.. ((string[])["base:warrior", "base:warrior", MageId]).Select(unit => Squad.Fresh(content, campaign.State.TakeId(), unit, level: 5))];

            // Somebody who knows as much as a champion can has the longest explanation, and what they study has to fit into it.
            champions[0].Skills.AddRange(["base:archery", "base:healing", "base:scouting", "base:fighting"]);
            (champions[0].Specialization, champions[1].Specialization, champions[2].Specialization) = ("base:logistics", "base:archery", "base:healing");
            champions[1].Skills.AddRange(Enumerable.Repeat("base:scouting", 2).Concat(Enumerable.Repeat("base:healing", 2)));
            champions[2].Skills.AddRange(["base:archery", "base:fighting", "base:scouting", "base:protection"]);
            Array.ForEach(champions, champion => champion.Movement = content.Units[champion.Unit].March);
            army.Squads.AddRange(champions);
        });
        (Squad hero, Squad mage) = (champions[0], champions[2]);
        string lord = content.Units[army.Squads[0].Unit].Name;
        string warrior = content.Units[hero.Unit].Name;
        await LookAt(capital);
        Check(!ButtonsNamed("Study").Any(), "there is no button where nobody teaches");
        await Choose("Enter town");
        await ShowGuildOf(steps[0]);
        foreach ((BuildingDef step, string taught) in steps.Zip((string[])["Teaches champions Protection and Logistics", "Teaches champions Fighting", "Teaches its skills up to rank 3"]))
        {
            string written = string.Join(' ', CardOf(step).Written);
            Check(written.Contains(taught, StringComparison.Ordinal), $"the card of '{step.Name}' says what it teaches, not \"{written}\"");
            Check(CardOf(step).TooltipText.Contains($"Each rank takes {rules.Turns} turns and at least {rules.Next} gold", StringComparison.Ordinal), $"its explanation says what that takes, not \"{CardOf(step).TooltipText}\"");
        }

        await ScrollTo(CardOf(steps[0]));
        await RestMouseOn(CardOf(steps[0]));
        CheckAllOfItIsSeen("a school that can be built");
        await Photograph($"{pictures}school-to-build");
        await Press(Key.Escape);
        await Press(Key.Escape);

        // It stands since this turn, among as many other services as a town can have, so there is the least room for its button.
        Arrange(session, () =>
        {
            capital.Buildings.AddRange(campaign.BuildingsFor(capital).Where(building => building.WorksForSquads || building.Healing > 0 || building.Scries > 0).Select(building => building.Id).Except(capital.Buildings).ToArray());
            capital.Buildings.Add(steps[0].Id);
        });
        await LookAt(capital);
        string row = $"Study: {warrior}";
        Check(main.TurnList.Rows.Count(entry => entry.Text == row && entry.Detail == $"At {capital.Name}") == 2 && RowOf($"Study: {content.Units[MageId].Name}") is null, $"the list tells who could study here, and nobody from another guild: {RowsInTheList()}");
        await Photograph($"{pictures}school-place");
        await Choose("Study");
        Check(WordsInDialog().First() == $"{lord}, level 1: choose what to study", $"the window says who studies: {string.Join(" | ", WordsInDialog())}");
        await Choose($"Next: {warrior}, level 5");
        ChoiceButton[] offered = [.. Find<Button>(main.Dialog).OfType<ChoiceButton>()];
        Check(offered.Length == 2 && ButtonNamed("Protection 1").Text.EndsWith($"\n{rules.First} gold, {rules.Turns} turns", StringComparison.Ordinal) && ButtonNamed("Logistics 2 (specialization)").Text.EndsWith($"\n{rules.Next} gold, {rules.Turns} turns", StringComparison.Ordinal),
            $"each skill has its price and its time: {string.Join(" | ", offered.Select(button => button.Text))}");
        Check(offered.All(button => button.LeastWidth <= button.Size.X), "the words of each of them fit");
        await RestMouseOn(ButtonNamed("Protection 1"));
        await Photograph($"{pictures}school");
        await Choose($"Next: {warrior}, level 5");
        await Choose($"Next: {lord}, level 1");
        await Choose($"Next: {warrior}, level 5");
        await Choose("Protection 1");
        int until = session.View.State.Turn + rules.Turns;
        Check(!main.Dialog.Visible && hero.Study == new Study(capital.Id, "base:protection", until, rules.First) && session.View.State.Players[session.HumanPlayer].Gold == 1000 - rules.First, $"one click pays, and they begin: \"{main.Message}\"");
        Check(main.Message.Contains($"studies Protection 1 at {capital.Name} until turn {until}", StringComparison.Ordinal), $"the line at the top says until when, not \"{main.Message}\"");

        // The card says it too, and the squad stays behind.
        SquadCard card = main.Squads.ElementAt(army.Squads.IndexOf(hero));
        await RestMouseOn(card);
        Check(!card.ButtonPressed && card.TooltipText.Contains($"Studies Protection 1 until turn {until}. A click takes it along", StringComparison.Ordinal), $"the card says what they study, not \"{card.TooltipText}\"");
        CheckAllOfItIsSeen("a champion who studies");
        await Photograph($"{pictures}school-studying");
        SquadCard longest = main.Squads.ElementAt(army.Squads.IndexOf(mage));
        await RestMouseOn(longest);
        CheckAllOfItIsSeen("a mage with five skills");

        // Somebody can know even more, and then the lines get longer than those that are easy to read. The screen still has to show all of them.
        Arrange(session, () =>
        {
            mage.Studied.AddRange(["base:healing", "base:concentration", "base:concentration"]);
            (mage.Level, mage.Kit) = (14, new Kit(1, Blessing: 1, Armour: 2));
        });
        await LookAt(capital);
        longest = main.Squads.ElementAt(army.Squads.IndexOf(mage));
        Check(longest.TooltipText.Contains("Concentration 2", StringComparison.Ordinal) && longest.TooltipText.Contains("Can learn one more: click on the plus", StringComparison.Ordinal), $"the card lists what has been studied with everything else, not \"{longest.TooltipText}\"");
        await ScrollTo(longest);
        await MoveMouse(longest.GetGlobalRect().GetCenter(), by: Vector2.One, held: 0);
        await main.ToSignal(main.GetTree().CreateTimer(1), SceneTreeTimer.SignalName.Timeout);
        CheckAllOfItIsSeen("a mage who knows six skills, carries something and can learn more");
        await Photograph($"{pictures}school-longest");
        await Choose("Study");
        Check(WordsInDialog().First() == $"{lord}, level 1: choose what to study", "whoever does not study yet comes first in the window");
        await Choose($"Next: {warrior}, level 5");
        Check(ButtonNamed("Protection 1") is ChoiceButton { State: ChoiceState.NotNow, Disabled: true } under && under.Text == $"Protection 1\nuntil turn {until}", $"the window says what is under way, not \"{ButtonNamed("Protection 1").Text}\"");
        await Photograph($"{pictures}school-under-way");
        await Choose("Back");

        // Nobody breaks it off by mistake. The others march without a question.
        GridPoint beside = await LookAtOpen(campaign.Map.Grid.TilesWithin(capital.Position, 4 * Torus.StraightStep)
            .Where(tile => campaign.SiteAt(tile) is null && campaign.ArmyAt(tile) is null && campaign.PlanTravel(army, tile) is { } plan && plan.ReachableSteps == plan.Path.Steps.Count)
            .OrderBy(tile => campaign.Map.Grid.Distance(capital.Position, tile)));
        card = main.Squads.ElementAt(army.Squads.IndexOf(hero));
        await RestMouseOn(card);
        await Click(card.GetGlobalRect().GetCenter());
        await SendTo(beside);
        Check(main.Dialog.Visible && WordsInDialog().Any(words => words.Contains($"{rules.First} gold is lost", StringComparison.Ordinal)) && hero.Study is not null, $"the game asks before a study is lost: {string.Join(" | ", WordsInDialog())}, and \"{main.Message}\"");
        await Photograph($"{pictures}school-break-off");
        await Choose("Go on studying");
        Check(army.Position == capital.Position && hero.Study is not null, "nobody has marched, and nothing is lost");

        // Four turns later they know it, and the list says so.
        for (int turn = 0; turn < rules.Turns; turn++)
        {
            await EndTurn();
        }

        const string Learned = "Learned: Protection 1";
        Check(hero.Study is null && session.View.RankOf(hero, "base:protection") == 1, "they have learned it");
        Check(main.Message.Contains($"Your {warrior} at {capital.Name} knows Protection 1 now.", StringComparison.Ordinal), $"the top line says it at the beginning of the turn, not \"{main.Message}\"");
        await Photograph($"{pictures}school-learned");

        // A click on the line opens the school. The town has the same button.
        (RowOf(Learned) ?? throw new InvalidOperationException($"The list does not say what has been learned: {RowsInTheList()}")).Pressed!();
        await NextFrames();
        Check(main.Place?.Id == capital.Id && WordsInDialog().First() == $"{warrior}, level 5: choose what to study", $"the line leads to the next thing to study: {string.Join(" | ", WordsInDialog())}");
        await Choose("Back");
        await Choose("Enter town");
        Check(ButtonsNamed("Study").Any(button => button is { Disabled: false }), "the town has the same button");
        await Photograph($"{pictures}school-in-the-town");
        await Press(Key.Escape);

        // After that the top line is empty, and only then there is room for the list beside a town with all services.
        await CheckNewsInTheList(Learned, $"{warrior}, at {capital.Name}");
        Check(RowOf(row) is null, $"the list does not tell again who could study: {RowsInTheList()}");
    }
}
