using System.Collections.Frozen;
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
        CheckWordsForForms(GameSession.LoadContent(), Summary().Faction!);
        string[] infantry = [.. Summary().Explained.Select(figure => figure.TooltipText.Split(':')[0]).Where(name => name.EndsWith("Light Infantry", StringComparison.Ordinal))];
        Check(infantry.Length > 0 && infantry.All(name => name == "Low Stilter Light Infantry"), $"the first army has the form too, not \"{string.Join(", ", infantry)}\"");

        // The spells stand below the text, so all of it is in sight as soon as the last one of them is.
        await ScrollTo(Summary().Explained[^1]);
        await Photograph($"{size}forms-of-a-race");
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

    /// <summary>Packs can have forms for all types, or some without a name, and the line about them is still right. Those of the scene above need only one way to say it.</summary>
    private static void CheckWordsForForms(GameContent content, FactionDef faction)
    {
        RaceTypeDef form = new(Form: "old", Follows: [new AllegianceDef()]);
        string[] all = [.. TypesIn(content).Select(type => type.Id)];
        CheckLine("Stilter troops here are Old Stilter (1 in a squad).", form with { Types = all, Adjective = "Old Stilter", Figures = 1 });
        CheckLine(
            "Stilter troops here include Old Stilter (1 to 3 in a squad).",
            form with { Type = "base:heavy-infantry", Adjective = "Old Stilter", Figures = 1 },
            form with { Type = "base:archer", Adjective = "Old Stilter", Figures = 3 });
        CheckLine(string.Empty, form with { Types = all, Figures = 1 });
        CheckLine(string.Empty, new RaceTypeDef("base:archer", Adjective: "Great Stilter"), form with { Type = "base:archer", Figures = 1 });
        CheckLine(string.Empty, form with { Types = all, Follows = [], Adjective = "Old Stilter" });

        void CheckLine(string expected, params RaceTypeDef[] own)
        {
            GameContent other = WithForms(content, faction.LeadingRace, own);
            string line = RaceText.Forms(other, other.Races[faction.LeadingRace], faction);
            Check(line == expected, $"forms are told as \"{expected}\", not as \"{line}\"");
        }
    }

    private static UnitDef[] TypesIn(GameContent content) => [.. content.Units.Values.Where(unit => unit.Conventional && unit.Id == unit.Type)];

    /// <summary>The same content with a race whose types are others.</summary>
    private static GameContent WithForms(GameContent content, string id, params IReadOnlyList<RaceTypeDef> own)
    {
        RaceDef race = content.Races[id] with { Types = own };
        UnitDef[] versions = [.. TypesIn(content).SelectMany(type => race.FormsOf(type.Id).Prepend<RaceTypeDef?>(null).Select(one => race.VersionOf(type, one)))];
        return content with
        {
            Races = content.Races.Values.Where(kept => kept.Id != id).Append(race).ToFrozenDictionary(kept => kept.Id),
            Units = content.Units.Values.Where(kept => kept.Race != id).Concat(versions).ToFrozenDictionary(kept => kept.Id),
        };
    }
}
