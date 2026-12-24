using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

internal sealed partial class SmokeTest
{
    /// <summary>In the Delta some Stilters are Low Stilters, and under Air others are Tall Stilters. One reads it before the game, and they are who one leads and recruits.</summary>
    private async Task RecruitForms(string size)
    {
        await Press(Key.Escape);
        await Choose("New game");
        await Choose("Random world");
        Set(row: 0, "Earth", "Earth", "Dwarf", "Elf", "Human", "Delta");
        CheckForms("Low Stilter");
        Set(row: 0, "Air", "Air");
        CheckForms("Low Stilter and Tall Stilter (2 in a squad)");
        Control first = Summary().Explained.First(figure => figure.TooltipText.StartsWith("Low Stilter Light Infantry", StringComparison.Ordinal));
        Check(first.TooltipText.Contains("Low Stilter", StringComparison.Ordinal) && !Summary().Explained.Any(figure => figure.TooltipText.StartsWith("Stilter Light Infantry", StringComparison.Ordinal)), "the first army has the form too");
        await RestMouseOn(first);
        await Photograph($"{size}form-of-a-race");
        await MoveMouse(main.Dialog.Panel.GetGlobalRect().Position + new Vector2(3, 3), by: Vector2.One, held: 0);

        await Choose("Start");
        await WaitUntil(() => main.IsPlayersTurn);
        GameSession session = main.Session!;
        FactionDef faction = session.FactionOf(session.HumanPlayer)!;
        string[] army = [.. session.HumanArmies.Single().Squads.Select(squad => session.Content.Units[squad.Unit]).Where(unit => unit.Type == "base:light-infantry").Select(unit => unit.Name)];
        Check(army.Length > 0 && army.All(name => name == "Low Stilter Light Infantry"), $"the game begins with them, not with \"{string.Join(", ", army)}\"");
        await Choose("Recruit");
        UnitDef[] stilters = [.. session.Content.RecruitsOf(faction).Where(unit => unit.Conventional && unit.Race == faction.LeadingRace)];
        Check(stilters.All(unit => ButtonsNamed(unit.Name).Count() == 1) && !ButtonsNamed("Stilter Heavy Infantry").Any(), "each type of troops has one card, that of the form");
        string tall = ButtonNamed("Tall Stilter Heavy Infantry").TooltipText;
        Check(tall.Contains("2 figures, each with ", StringComparison.Ordinal) && tall.Contains("Tall Stilter", StringComparison.Ordinal), $"two of them make a squad, not \"{tall}\"");
        await RestMouseOn(ButtonNamed("Tall Stilter Heavy Infantry"));
        await Photograph($"{size}recruit-a-form");
        await MoveMouse(main.Dialog.Panel.GetGlobalRect().Position + new Vector2(3, 3), by: Vector2.One, held: 0);
        await Choose("Back");

        void CheckForms(string who)
        {
            string[] lines = Summary().GetChildren().OfType<Label>().First().Text.Split('\n');
            int recruits = Array.FindIndex(lines, line => line.StartsWith("You recruit Stilter, ", StringComparison.Ordinal));
            Check(recruits >= 0 && lines[recruits + 1] == $"Stilter troops here include {who}.", $"one reads which of them live there, not \"{string.Join(" / ", lines)}\"");
        }
    }
}
