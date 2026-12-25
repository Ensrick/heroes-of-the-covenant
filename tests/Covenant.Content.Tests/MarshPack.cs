using Covenant.Core.Definitions;

namespace Covenant.Content.Tests;

/// <summary>
/// The small pack of docs/procedures/make-a-pack.md, whose Reedlings stand in for Elves under faiths with Water. A second race in it
/// does the same for Humans, for everything that takes two of them. Two cultures with a people of their own can join them.
/// </summary>
internal static class MarshPack
{
    public const string Reedfolk = "marsh:reedfolk";
    public const string Mudfolk = "marsh:mudfolk";
    public const string Stiltfolk = "marsh:stiltfolk";
    public const string Bellfolk = "marsh:bellfolk";
    public const string Shorefolk = "marsh:shorefolk";
    public const string Delta = "marsh:delta";
    public const string Belltowers = "marsh:belltowers";

    public const string Cultures = """
        { "id": "marsh:delta", "name": "Delta", "races": ["base:human", "base:elf", "base:dwarf"] },
        { "id": "marsh:belltowers", "name": "Belltowers", "races": ["base:human", "base:elf", "base:dwarf"] }
        """;

    /// <summary>
    /// In the Delta they stand in for Dwarves, but not with Fire. Some of their infantry and their archers are called Low Stilters there,
    /// and under Air two tall ones make a squad of heavy infantry. All of them learn more slowly than others.
    /// </summary>
    public const string Stilters = """
        {
          "id": "marsh:stiltfolk", "name": "Stilter",
          "branch": { "of": "base:dwarf", "cultures": ["marsh:delta"], "except": { "elements": ["base:fire"] } },
          "traits": { "adjective": "Stilter", "health": 10500, "blow": 10000, "interval": 10000, "shot": 10000, "range": 10000, "accuracy": 10000, "march": 12000 },
          "learning": 8000,
          "types": [
            { "type": "base:heavy-cavalry", "figures": 2, "health": 14500, "blow": 14500, "impact": 15000 },
            {
              "type": "base:heavy-infantry", "form": "tall", "follows": [{ "culture": "marsh:delta", "faith": "base:air" }],
              "people": "Tall Stilter", "adjective": "Tall Stilter", "figures": 2, "health": 19000, "blow": 19000, "mass": 15000
            },
            {
              "types": ["base:light-infantry", "base:heavy-infantry", "base:archer"], "form": "low", "follows": [{ "culture": "marsh:delta" }],
              "people": "Low Stilter", "adjective": "Low Stilter"
            }
          ]
        }
        """;

    /// <summary>
    /// In the Belltowers and in the north they stand in for Elves, but not with Water, where the Reedlings have that place. They carry
    /// the elements of their faith in them.
    /// </summary>
    public const string Bellfounders = """
        {
          "id": "marsh:bellfolk", "name": "Bellfounder",
          "branch": { "of": "base:elf", "cultures": ["marsh:belltowers", "base:norse"], "except": { "elements": ["base:water"] } },
          "traits": { "adjective": "Bellfounder", "health": 9500, "blow": 10000, "interval": 9500, "shot": 10000, "range": 10000, "accuracy": 10000, "armour": 12000 },
          "gift": { "attack": 400, "worth": 300 }
        }
        """;

    public const string Reedlings = """
        {
          "id": "marsh:reedfolk", "name": "Reedling",
          "branch": { "of": "base:elf", "elements": ["base:water"], "beside": ["base:life"] },
          "traits": {
            "adjective": "Reed", "health": 9000, "blow": 9500, "interval": 8500, "shot": 10000, "range": 10500, "accuracy": 10500,
            "speed": 10400, "size": 9400, "girth": 9000, "skin": "8aa37a"
          },
          "resistance": { "base:water": 1500 },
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
            { "type": "base:light-infantry", "figures": 2, "health": 27000, "blow": 28000, "mass": 30000, "radius": 14000, "reach": 12000, "naturalArmour": 12 },
            { "type": "base:heavy-infantry", "figures": 5, "health": 8000, "blow": 8000, "mass": 7000, "radius": 9000 }
          ]
        }
        """;

    /// <summary>
    /// Reedlings and Bellfounders in one race, for the same pack in a later version. In the Belltowers all of them are Bellfounders, who
    /// carry their faith in them and learn more slowly. In the Delta some of them are Reedlings, who resist Water. In the north they have
    /// no other name.
    /// </summary>
    public const string Shorelings = """
        {
          "id": "marsh:shorefolk", "name": "Shoreling",
          "branch": { "of": "base:elf", "cultures": ["marsh:delta", "marsh:belltowers", "base:norse"] },
          "traits": { "adjective": "Shore", "health": 9200, "blow": 9800, "interval": 9000, "shot": 10000, "range": 10300, "accuracy": 10300 },
          "types": [
            {
              "types": [
                "base:light-infantry", "base:skirmisher", "base:heavy-infantry", "base:light-cavalry", "base:mounted-archer", "base:heavy-cavalry",
                "base:archer", "base:armoured-archer", "base:ranger"
              ],
              "form": "bell", "follows": [{ "culture": "marsh:belltowers" }],
              "people": "Bellfounder, one of the Shorelings", "adjective": "Bellfounder",
              "gift": { "attack": 400, "worth": 300 }, "learning": 9000
            },
            {
              "types": ["base:light-infantry", "base:skirmisher", "base:archer", "base:ranger"], "form": "reed", "follows": [{ "culture": "marsh:delta" }],
              "people": "Reedling, one of the Shorelings", "adjective": "Reed", "resistance": { "base:water": 1500 }
            }
          ]
        }
        """;

    /// <summary>What is left of three races in that version. The Mudlings have joined the Stilters, whose squads are of other sizes.</summary>
    public const string Joined = """
        { "id": "marsh:reedfolk", "name": "Reedling", "joined": "marsh:shorefolk" },
        { "id": "marsh:bellfolk", "name": "Bellfounder", "joined": "marsh:shorefolk" },
        { "id": "marsh:mudfolk", "name": "Mudling", "joined": "marsh:stiltfolk" }
        """;

    /// <summary>The open set together with a pack in a folder.</summary>
    /// <param name="races">What stands in its races.json, without the brackets of the list.</param>
    /// <param name="factions">The same for its factions.json.</param>
    /// <param name="cultures">The same for its cultures.json, which is not touched if there are none.</param>
    public static GameContent Load(string folder, string races, string factions = "", string cultures = "")
    {
        File.WriteAllText(Path.Combine(folder, "pack.json"), """{ "id": "marsh", "name": "Marsh", "version": "0.1.0" }""");
        File.WriteAllText(Path.Combine(folder, "races.json"), $"[{races}]");
        File.WriteAllText(Path.Combine(folder, "factions.json"), $"[{factions}]");
        if (cultures.Length > 0)
        {
            File.WriteAllText(Path.Combine(folder, "cultures.json"), $"[{cultures}]");
        }

        return ContentLoader.Load(Folders.BaseContent, folder);
    }
}
