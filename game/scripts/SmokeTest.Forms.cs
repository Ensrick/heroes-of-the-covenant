using System.Collections.Frozen;
using Covenant.Core.Campaigns;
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
        CheckForms("Low Stilter: light infantry, heavy infantry and archers. All others are plain Stilter troops.");
        Set(row: 0, "Air", "Air");
        const string Both = "Low Stilter: light infantry and archers. Tall Stilter (2 in a squad): heavy infantry. All others are plain Stilter troops.";
        CheckForms(Both);
        CheckWhom(row: 0, "Primary race", Both);
        if (size.Length > 0)
        {
            await ReadWhomAPickBrings("Stilter", Both, "three-");
        }

        CheckWordsForForms(GameSession.LoadContent(), Summary().Faction!);
        GameContent content = GameSession.LoadContent();
        UnitDef low = content.Units.Values.Single(unit => unit.Name == "Low Stilter Light Infantry");
        string lowest = UnitText.WithKind(content.TitleOf(low, Summary().Faction), low);
        string[] infantry = [.. Summary().Explained.Select(figure => figure.TooltipText.Split(':')[0]).Where(name => name.TrimEnd(')').EndsWith("Light Infantry", StringComparison.Ordinal))];
        Check(infantry.Length > 0 && infantry.All(name => name == lowest), $"the first army has the form too, not \"{string.Join(", ", infantry)}\"");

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
        UnitDef[] stilters = [.. session.Content.RecruitsOf(faction).Where(unit => unit.Conventional && !unit.Elite && unit.Race == faction.LeadingRace)];
        Site capital = session.HumanPlaces.Single();
        Check(stilters.All(unit => ButtonsNamed(TitleOf(unit, capital)).Count() == 1) && !Find<Button>(main.Dialog).Any(button => button.Text.Split('\n').Contains("Stilter Heavy Infantry")), "each type of troops has one card, that of the form");
        string tall = await ReadAbout(TitleOf(stilters.Single(unit => unit.Name == "Tall Stilter Heavy Infantry"), capital));
        Check(tall.Contains("\nFigures\n2\n", StringComparison.Ordinal) && tall.Contains("Tall Stilter", StringComparison.Ordinal), $"two of them make a squad, not \"{tall}\"");
        await Photograph($"{size}recruit-a-form");
        await Choose("Back");

        void CheckForms(string expected)
        {
            string[] lines = Summary().GetChildren().OfType<Label>().First().Text.Split('\n');
            int recruits = Array.FindIndex(lines, line => line.StartsWith("You recruit Stilter, ", StringComparison.Ordinal));
            Check(recruits >= 0 && lines[recruits + 1] == expected, $"one reads which of them come as which form, not \"{string.Join(" / ", lines)}\"");
        }
    }

    /// <summary>Packs can have forms for all types, for most of them, or some without a name, and the line about them is still right and short. Those of the scene above need only one way to say it.</summary>
    private static void CheckWordsForForms(GameContent content, FactionDef faction)
    {
        RaceTypeDef form = new(Form: "old", Follows: [new AllegianceDef()]);
        RaceTypeDef old = form with { Adjective = "Old Stilter" };
        RaceTypeDef high = form with { Adjective = "High Stilter", Form = "high" };
        string[] all = [.. TypesIn(content).Select(type => type.Id)];
        string[] riders = [.. TypesIn(content).Where(type => type.Role == UnitRole.Cavalry).Select(type => type.Id)];
        string[] onFoot = [.. TypesIn(content).Where(type => type.Role == UnitRole.Missile).Select(type => type.Id)];
        const string Heavy = "base:heavy-infantry";
        const string Archer = "base:archer";
        CheckLine("All Stilter troops here are Old Stilter troops (1 in a squad).", old with { Types = all, Figures = 1 });
        CheckLine("Old Stilter (1 to 3 in a squad): heavy infantry and archers. All others are plain Stilter troops.", old with { Type = Heavy, Figures = 1 }, old with { Type = Archer, Figures = 3 });

        // However many types there are, nobody reads a list of most of them.
        CheckLine("Old Stilter: all Stilter troops except heavy infantry.", old with { Types = [.. all.Except([Heavy])] });
        CheckLine("Old Stilter (2 in a squad): all Stilter troops except riders and archers.", old with { Types = [.. all.Except([.. riders, Archer])], Figures = 2 });
        CheckLine("High Stilter: archers on foot. Old Stilter: riders. All others are plain Stilter troops.", old with { Types = riders }, high with { Types = onFoot });
        CheckLine(
            "Old Stilter: riders. High Stilter (1 in a squad): heavy infantry. Low Stilter: all other Stilter troops.",
            old with { Types = riders }, high with { Type = Heavy, Figures = 1 }, form with { Types = all, Form = "low", Adjective = "Low Stilter" });
        CheckLine("Plain Stilter: riders. High Stilter: heavy infantry. Old Stilter: all other Stilter troops.", high with { Type = Heavy }, old with { Types = [.. all.Except(riders)] });

        // Usual troops can have a name of their own, too, but alone they are no news. Neither is a form that has none.
        CheckLine("Old Stilter: archers. Great Stilter: heavy infantry. All others are plain Stilter troops.", new RaceTypeDef(Heavy, Adjective: "Great Stilter"), old with { Type = Archer });
        CheckLine(string.Empty, form with { Types = all, Figures = 1 });
        CheckLine(string.Empty, new RaceTypeDef(Archer, Adjective: "Great Stilter"), form with { Type = Archer, Figures = 1 });
        CheckLine(string.Empty, old with { Types = all, Follows = [] });

        void CheckLine(string expected, params RaceTypeDef[] own)
        {
            GameContent other = WithForms(content, faction.LeadingRace, own);
            string line = RaceText.Forms(other, other.Races[faction.LeadingRace], faction);
            Check(line == expected, $"forms are told as \"{expected}\", not as \"{line}\"");
        }
    }

    private static UnitDef[] TypesIn(GameContent content) => [.. content.Units.Values.Where(unit => unit is { Conventional: true, Elite: false } && unit.Id == unit.Type)];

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
