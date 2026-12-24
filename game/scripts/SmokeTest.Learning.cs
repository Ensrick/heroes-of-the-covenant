using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

internal sealed partial class SmokeTest
{
    /// <summary>
    /// After the first battle of a game the window says in one line what everybody has learned, and on each card what that was
    /// for this squad.
    /// </summary>
    /// <param name="sharing">How many squads the army had before the battle.</param>
    private void CheckWhatTheyLearned(int sharing)
    {
        GameSession session = main.Session!;
        PlayerView view = session.View;
        List<Squad> army = session.HumanArmies.Single().Squads;
        Squad lord = army.Single(squad => squad.Id == view.State.Players[view.Viewer].Lord);
        string[] lines = [.. WordsInDialog().SelectMany(words => words.Split('\n')).Where(line => line.StartsWith("Experience", StringComparison.Ordinal))];
        Check(lines is [{ } line] && line.StartsWith($"Experience, shared by {sharing}: ", StringComparison.Ordinal) && line.Contains($" {lord.Experience} for your lord.", StringComparison.Ordinal),
            $"the window after a battle says how many shared the experience, and what the lord got, not \"{string.Join(" | ", lines)}\"");
        SquadCard[] cards = [.. main.Dialog.FindChildren("*", "Button", recursive: true, owned: false).OfType<SquadCard>()];
        Check(army.TrueForAll(squad => cards.Any(card => card.TooltipText.EndsWith(
            $"\nLearned {squad.Experience} experience, {Combat.ExperienceFor(session.Content.Rules, squad.Level + 1) - squad.Experience} more until level {squad.Level + 1}", StringComparison.Ordinal))),
            $"and each card what that means for its squad, not \"{string.Join(" | ", cards.Select(card => card.TooltipText.Split('\n')[^1]))}\"");
        CheckWordsAboutLearning(view, army);
    }

    /// <summary>The mouse on the card of the lord tells it. Then it goes away again.</summary>
    private async Task ReadWhatACardSays(string pictures)
    {
        await RestMouseOn(main.Dialog.FindChildren("*", "Button", recursive: true, owned: false).OfType<SquadCard>().First());
        await Photograph($"{pictures}result-explained");
        await MoveMouse(main.Dialog.Panel.GetGlobalRect().Position + new Vector2(20, 20), by: Vector2.One, held: 0);
    }

    /// <summary>What the line says of battles that are hard to arrange. Nobody sees any of them.</summary>
    private static void CheckWordsAboutLearning(PlayerView view, List<Squad> army)
    {
        int lord = view.State.Players[view.Viewer].Lord!.Value;
        int[] troops = [.. army.Select(squad => squad.Id).Where(squad => squad != lord)];
        int[] gone = [.. Enumerable.Range(1, 2).Select(number => -number)];
        CheckLearning(view, "Experience: 50 for your lord.", new() { [lord] = 50 });
        CheckLearning(view, "Experience: 40 for your " + view.Content.Units[army.Single(squad => squad.Id == troops[0]).Unit].Name + ".", new() { [troops[0]] = 40 });
        CheckLearning(view, "Experience, shared by 2: 32 each, 50 for your lord.", new() { [lord] = 50, [troops[0]] = 32 });
        CheckLearning(view, "Experience, shared by 3: 32 each, 50 for your lord. One squad is lost, and its share with it.", new() { [lord] = 50, [troops[0]] = 32, [gone[0]] = 0 });
        CheckLearning(view, "Experience, shared by 4: 32 each, 50 for your lord. 2 squads are lost, and their shares with them.", new() { [lord] = 50, [troops[0]] = 32, [gone[0]] = 0, [gone[1]] = 0 });
        CheckLearning(view, "Experience: 50 for your lord. One squad was not on the field and learns nothing.", new() { [lord] = 50 }, troops[0]);
        CheckLearning(view, string.Empty, new() { [lord] = 0, [troops[0]] = 0 });

        // The card of a squad that only waited. No explanation has longer lines than this.
        BattleResolved without = BattleWith(view, new() { [lord] = 50 }, troops[0]);
        string card = LearningText.About(view, without, without.Left[^1]);
        Check(card.StartsWith("\nLearned nothing off the field, ", StringComparison.Ordinal) && card.EndsWith($" more until level {army.Single(squad => squad.Id == troops[0]).Level + 1}", StringComparison.Ordinal) && card.Length <= 60, $"a card says who was not on the field, not \"{card}\"");
        Check(LearningText.About(view, BattleWith(view, new() { [lord] = 50, [gone[0]] = 0 }), new SquadLeft(gone[0], Level: 1, Figures: 0, Health: 0, Mana: 0)).Length == 0, "and nothing about the fallen");
    }

    /// <summary>Compares the line about a battle that never was.</summary>
    /// <param name="learned">What each squad has learned, by its id. Ids below 0 are those of the fallen.</param>
    /// <param name="waiting">Squads that were not on the field.</param>
    private static void CheckLearning(PlayerView view, string expected, Dictionary<int, int> learned, params int[] waiting)
    {
        BattleResolved battle = BattleWith(view, learned, waiting);
        string said = LearningText.Describe(view, battle, new Fighters(string.Empty, Strength: 1, [.. battle.Left.Select(squad => new Fighter(squad, _ => default))], Slots: null));
        Check(said == expected, $"the line about experience should be \"{expected}\", not \"{said}\"");
    }

    private static BattleResolved BattleWith(PlayerView view, Dictionary<int, int> learned, params int[] waiting)
    {
        SquadLeft[] left = [.. learned.Keys.Concat(waiting).Select(squad => new SquadLeft(squad, Level: 1, Figures: squad < 0 ? 0 : 1, Health: squad < 0 ? 0 : 1, Mana: 0))];
        ArmyForce any = new(Strength: 1, Squads: 1, Figures: 1);
        return new(view.Viewer, Player.Nobody, new GridPoint(0, 0), BattleOutcome.AttackerWins, AttackerExperience: 1, DefenderExperience: 0, Loot: 0, left)
        {
            Attacking = any,
            Defending = any,
            Learned = learned,
        };
    }
}
