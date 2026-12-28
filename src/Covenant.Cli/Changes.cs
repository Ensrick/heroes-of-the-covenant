using System.Collections.Frozen;
using System.Text.Json;
using System.Text.Json.Nodes;
using Covenant.Content;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Cli;

/// <summary>Numbers that differ in one row of a report, written like "patience=20,rivalOdds=8000".</summary>
internal static class Changes
{
    /// <param name="change">
    /// Numbers of <see cref="OpponentRules"/>, <see cref="PricingRules"/>, <see cref="SharingRules"/> or <see cref="GarrisonRules"/>, by the
    /// names that they have in rules.json. Numbers of <see cref="EquipmentRules"/> stand deeper, so they are written with all of their
    /// names, like "steps.weapon.change.blows=2000". And "slots", how many squads fight at once at every place. With 99 a computer decides
    /// as if everybody always did. And the id of a place, how many of the people who live there defend it at most, like "base:town=10".
    /// The price and the turns of a building stand behind its id, like "base:tavern.price=75" and "base:tavern.turns=4". With
    /// "base:mages-tower-2.stands=1" it stands from the beginning wherever others do, for games that are over before anybody could pay for it.
    /// With "base:warriors-and-mages=0" nobody has this district, with everything that stands there and all who join because of it.
    /// Numbers of <see cref="StudyRules"/> are written like "studies.first=150". The mana of a skill stands behind its id, like
    /// "base:concentration.mana=40", and with "base:concentration.schoolOnly=0" champions can choose it at a new level as well.
    /// The chances of <see cref="InjuryRules"/> are "championsFirst", "squadsMost" and so on, and "injuries=200" doubles all of them.
    /// </param>
    public static GameContent Apply(GameContent content, string change)
    {
        JsonObject opponent = ToJson(content.Rules.Opponent);
        JsonObject pricing = ToJson(content.Rules.Pricing);
        JsonObject sharing = ToJson(content.Rules.Sharing);
        JsonObject garrisons = ToJson(content.Rules.Garrisons);
        JsonObject equipment = ToJson(content.Rules.Equipment);
        InjuryRules usual = content.Rules.Injuries;
        JsonObject injuries = ToJson(new Injuries(usual.Champions.First, usual.Champions.PerLevel, usual.Champions.Most, usual.Squads.First, usual.Squads.PerLevel, usual.Squads.Most));
        JsonObject studies = new() { ["studies"] = ToJson(content.Rules.Studies) };
        JsonObject[] all = [opponent, pricing, sharing, garrisons, equipment, injuries, studies];
        foreach (string[] pair in change.Split(',').Select(part => part.Split('=')))
        {
            if (pair[0] == "slots")
            {
                int slots = int.Parse(pair[1]);
                content = content with { Places = content.Places.ToFrozenDictionary(place => place.Key, place => place.Value with { Slots = slots }) };
                continue;
            }

            if (pair[0] == "injuries")
            {
                foreach ((string name, JsonNode? chance) in injuries.ToArray())
                {
                    injuries[name] = Math.Min(FixedMath.Whole, chance!.GetValue<int>() * int.Parse(pair[1]) / 100);
                }

                continue;
            }

            if (content.Places.TryGetValue(pair[0], out PlaceDef? place))
            {
                PlaceDef other = place with { Home = [.. (place.Home ?? []).Take(int.Parse(pair[1]))] };
                content = content with { Places = content.Places.ToFrozenDictionary(entry => entry.Key, entry => entry.Key == place.Id ? other : entry.Value) };
                continue;
            }

            if (content.Districts.ContainsKey(pair[0]) && pair[1] == "0")
            {
                content = Without(content, pair[0]);
                continue;
            }

            string[] names = pair[0].Split('.');
            if (content.Skills.TryGetValue(names[0], out SkillDef? skill))
            {
                SkillDef other = names[^1] switch
                {
                    "mana" => skill with { Mana = int.Parse(pair[1]) },
                    "schoolOnly" => skill with { SchoolOnly = pair[1] != "0" },
                    _ => throw new ContentException([$"Of a skill only \"mana\" and \"schoolOnly\" can differ, and not \"{names[^1]}\"."]),
                };
                content = content with { Skills = content.Skills.ToFrozenDictionary(entry => entry.Key, entry => entry.Key == skill.Id ? other : entry.Value) };
                continue;
            }

            if (content.Buildings.TryGetValue(names[0], out BuildingDef? building))
            {
                int number = int.Parse(pair[1]);
                if (names[^1] == "stands")
                {
                    content = content with
                    {
                        Places = content.Places.ToFrozenDictionary(
                            entry => entry.Key, entry => entry.Value.Buildings is { Count: > 0 } already ? entry.Value with { Buildings = [.. already, building.Id] } : entry.Value),
                    };
                    continue;
                }

                BuildingDef changed = names[^1] switch
                {
                    "price" => building with { Price = number },
                    "turns" => building with { Turns = number },
                    _ => throw new ContentException([$"A building has a price and turns, and it stands or not, but it has no \"{names[^1]}\"."]),
                };
                content = content with { Buildings = content.Buildings.ToFrozenDictionary(entry => entry.Key, entry => entry.Key == building.Id ? changed : entry.Value) };
                continue;
            }

            JsonObject numbers = all.Select(numbers => Find(numbers, names)).FirstOrDefault(numbers => numbers is not null)
                ?? throw new ContentException([$"There is no number \"{pair[0]}\", only {string.Join(", ", all.SelectMany(numbers => NamesIn(numbers, string.Empty)))}."]);
            numbers[names[^1]] = int.Parse(pair[1]);
        }

        Injuries chances = injuries.Deserialize<Injuries>(JsonSerializerOptions.Web)!;
        return content with
        {
            Rules = content.Rules with
            {
                Opponent = opponent.Deserialize<OpponentRules>(JsonSerializerOptions.Web)!,
                Pricing = pricing.Deserialize<PricingRules>(JsonSerializerOptions.Web)!,
                Sharing = sharing.Deserialize<SharingRules>(JsonSerializerOptions.Web)!,
                Garrisons = garrisons.Deserialize<GarrisonRules>(JsonSerializerOptions.Web)!,
                Equipment = equipment.Deserialize<EquipmentRules>(JsonSerializerOptions.Web)!,
                Studies = studies["studies"].Deserialize<StudyRules>(JsonSerializerOptions.Web)!,
                Injuries = new InjuryRules
                {
                    Champions = new InjuryChance(chances.ChampionsFirst, chances.ChampionsPerLevel, chances.ChampionsMost),
                    Squads = new InjuryChance(chances.SquadsFirst, chances.SquadsPerLevel, chances.SquadsMost),
                },
            },
        };
    }

    private static GameContent Without(GameContent content, string district)
    {
        HashSet<string> gone = [.. content.Buildings.Values.Where(building => building.District == district).Select(building => building.Id)];
        return content with
        {
            Districts = content.Districts.Where(entry => entry.Key != district).ToFrozenDictionary(),
            Buildings = content.Buildings.Where(entry => !gone.Contains(entry.Key)).ToFrozenDictionary(),
            Units = content.Units.Where(entry => entry.Value.Building is not { } building || !gone.Contains(building)).ToFrozenDictionary(),
        };
    }

    /// <summary>The record that holds a number, or null if there is none with these names.</summary>
    private static JsonObject? Find(JsonObject record, ReadOnlySpan<string> names) =>
        names is [string last] ? (record.ContainsKey(last) && record[last] is not (JsonObject or JsonArray) ? record : null)
            : record[names[0]] is JsonObject deeper ? Find(deeper, names[1..]) : null;

    /// <summary>What all numbers of a record are called, with those of the records inside of it.</summary>
    private static IEnumerable<string> NamesIn(JsonObject record, string before) => record.SelectMany(entry => entry.Value switch
    {
        JsonObject deeper => NamesIn(deeper, $"{before}{entry.Key}."),
        JsonValue => [before + entry.Key],
        _ => Enumerable.Empty<string>(),
    });

    /// <summary>The numbers of <see cref="InjuryRules"/>, with a name for each of them.</summary>
    private sealed record Injuries(int ChampionsFirst, int ChampionsPerLevel, int ChampionsMost, int SquadsFirst, int SquadsPerLevel, int SquadsMost);

    private static JsonObject ToJson<T>(T rules) => JsonSerializer.SerializeToNode(rules, JsonSerializerOptions.Web)!.AsObject();
}
