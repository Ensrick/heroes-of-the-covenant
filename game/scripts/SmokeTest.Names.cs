using Covenant.Content;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>
/// What things are called. A pack can give the cultures and races of the open set other names, add more of both, and let its own
/// races stand in for others. The test has to pass with it, so it asks the content for all names and never has them in its code.
/// </summary>
internal sealed partial class SmokeTest
{
    private const string Fire = "base:fire";
    private const string Life = "base:life";
    private const string Norse = "base:norse";

    private static string ElementNamed(string id) => GameSession.LoadContent().Elements[id].Name;

    private static string CultureNamed(string id) => GameSession.LoadContent().Cultures[id].Name;

    /// <summary>What the lists of a faction say for these people. Where a race stands in for another in their culture or under their faith, it is that one.</summary>
    /// <param name="races">Their three picks.</param>
    private static string[] EntriesFor(string element, string other, string culture, IReadOnlyList<string> races, Grip grip)
    {
        GameContent content = GameSession.LoadContent();
        FactionWish wish = new FactionWish(element, other, culture, races, grip).Fitted(content);
        return [ElementNamed(element), ElementNamed(other), .. wish.Races.Select(race => content.Races[race!].Name), CultureNamed(culture), KitText.NameOf(grip)];
    }

    /// <summary>The same for a ready-made faction.</summary>
    private static string[] EntriesFor(FactionDef faction)
    {
        IReadOnlyList<string> elements = GameSession.LoadContent().Faiths[faction.Faith].Elements;
        return EntriesFor(elements[0], elements[1], faction.Culture, faction.Races, faction.Grip);
    }

    /// <summary>Puts together a faction whose races may be there in no other culture. So the culture comes first.</summary>
    private void SetAll(int row, string[] entries)
    {
        Select(CulturesOf(row), entries[2 + FactionDef.RacePicks]);
        Set(row, entries);
    }

    private static FactionDef ReadyMade(string name) => GameSession.LoadContent().ReadyMadeFactions().Single(faction => faction.Name == name);

    /// <summary>
    /// Every letter of every name in the content is in both typefaces, and that of every line in the usual one. One that is not shows as an empty box, and nobody can read
    /// it. A pack can use letters that no name of the open set has.
    /// </summary>
    private static void ReadEveryName()
    {
        GameContent content = GameSession.LoadContent();
        (string Id, string Name)[] names =
        [
            .. ContentNames.Of(content),
            .. GameSession.LoadMaps(content).SelectMany(ContentNames.Of),
        ];
        foreach ((string typeface, Font font) in ((string, Font)[])[("usual", ThemeDB.FallbackFont), ("heading", Widgets.HeadingFont)])
        {
            foreach ((string id, string name) in names)
            {
                string missing = string.Concat(name.Where(letter => !font.HasChar(letter)).Distinct());
                Check(missing.Length == 0, $"the {typeface} typeface has every letter of '{name}', the name of {id}, and not all but '{missing}'");
            }
        }

        // No heading has a whole line.
        foreach ((string id, string line) in ContentNames.LinesOf(content))
        {
            string missing = string.Concat(line.Where(letter => !ThemeDB.FallbackFont.HasChar(letter)).Distinct());
            Check(missing.Length == 0, $"the usual typeface has every letter of '{line}' in {id}, and not all but '{missing}'");
        }
    }
}
