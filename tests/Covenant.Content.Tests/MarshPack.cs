using Covenant.Core.Definitions;

namespace Covenant.Content.Tests;

/// <summary>
/// The small pack of docs/procedures/make-a-pack.md, whose Reedlings stand in for Elves under faiths with Water. A second race in it
/// does the same for Humans, for everything that takes two of them.
/// </summary>
internal static class MarshPack
{
    public const string Reedfolk = "marsh:reedfolk";
    public const string Mudfolk = "marsh:mudfolk";

    public const string Reedlings = """
        {
          "id": "marsh:reedfolk", "name": "Reedling",
          "branch": { "of": "base:elf", "elements": ["base:water"], "beside": ["base:life"] },
          "traits": {
            "adjective": "Reed", "health": 9000, "blow": 9500, "interval": 8500, "shot": 10000, "range": 10500, "accuracy": 10500,
            "speed": 10400, "size": 9400, "girth": 9000, "skin": "8aa37a"
          },
          "types": [
            {
              "type": "base:heavy-infantry", "people": "Great Reedling", "adjective": "Great Reed", "figures": 3,
              "health": 13000, "blow": 13500, "mass": 13000, "speed": 10500, "size": 11500
            }
          ],
          "kinds": [
            { "elements": ["base:water", "base:fire"], "word": "Steam", "text": "They live where the water boils.", "skin": "c9b08a", "hair": "3a5a3a" },
            { "elements": ["base:water", "base:water"], "text": "The oldest of them." }
          ],
          "weapons": { "blows": [["spear"], ["sword"]], "shot": "bow", "throw": "javelin" },
          "deeper": [{ "speed": 200, "range": 200 }, { "speed": 400, "range": 400 }]
        }
        """;

    /// <summary>Its light infantry comes in squads of two large figures, and its heavy infantry in squads of five small ones.</summary>
    public const string Mudlings = """
        {
          "id": "marsh:mudfolk", "name": "Mudling",
          "branch": { "of": "base:human", "elements": ["base:water"], "beside": ["base:life"] },
          "traits": { "adjective": "Mud", "health": 10000, "blow": 10000, "interval": 10000, "shot": 10000, "range": 10000, "accuracy": 10000 },
          "types": [
            { "type": "base:light-infantry", "figures": 2, "health": 27000, "blow": 28000, "mass": 30000, "radius": 14000, "reach": 12000 },
            { "type": "base:heavy-infantry", "figures": 5, "health": 8000, "blow": 8000, "mass": 7000, "radius": 9000 }
          ]
        }
        """;

    /// <summary>The open set together with a pack in a folder.</summary>
    /// <param name="races">What stands in its races.json, without the brackets of the list.</param>
    /// <param name="factions">The same for its factions.json.</param>
    public static GameContent Load(string folder, string races, string factions = "")
    {
        File.WriteAllText(Path.Combine(folder, "pack.json"), """{ "id": "marsh", "name": "Marsh", "version": "0.1.0" }""");
        File.WriteAllText(Path.Combine(folder, "races.json"), $"[{races}]");
        File.WriteAllText(Path.Combine(folder, "factions.json"), $"[{factions}]");
        return ContentLoader.Load(Folders.BaseContent, folder);
    }
}
