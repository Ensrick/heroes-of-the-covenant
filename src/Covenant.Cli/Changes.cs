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
        JsonObject trials = ToJson(content.Rules.Trials);
        JsonObject[] all = [opponent, pricing, sharing, garrisons, equipment, injuries, trials];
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

            if (pair[0] == "creatures")
            {
                // Only a trial. Every culture has the creatures of this one.
                content = content with
                {
                    Units = content.Units.ToFrozenDictionary(unit => unit.Key, unit => unit.Value.Follows is not { } follows ? unit.Value : unit.Value with
                    {
                        Follows = [.. follows.Where(whom => whom.Culture is null || whom.Culture == pair[1]).Select(whom => whom with { Culture = null })],
                    }),
                };
                continue;
            }

            string[] names = pair[0].Split('.');
            if (content.Cultures.TryGetValue(names[0], out CultureDef? culture))
            {
                // Only a trial. With 0 it has no customs, with 1 they are for the same troops but change nothing, and with a culture it has those of that one.
                IReadOnlyList<CustomDef> customs = pair[1] switch
                {
                    "0" => [],
                    "1" => [.. (culture.Customs ?? []).Select(custom => custom with { Change = new SquadChange() })],
                    _ => content.Cultures[pair[1]].Customs ?? [],
                };
                CultureDef without = culture with { Customs = customs };
                content = content with { Cultures = content.Cultures.ToFrozenDictionary(entry => entry.Key, entry => entry.Key == culture.Id ? without : entry.Value) };
                continue;
            }

            if (content.Units.TryGetValue(names[0], out UnitDef? unit))
            {
                // Only a trial.
                int number = int.Parse(pair[1]);
                UnitDef changed = names[1] switch
                {
                    "price" => unit with { Price = number },
                    "figures" => unit with { Figures = number },
                    "health" => unit with { Health = number },
                    "attack" => unit with { Melee = unit.Melee with { Attack = number } },
                    "critical" => unit with { CriticalChance = number },
                    "follower" => unit with { TakesFollower = number > 0 },
                    "food" => unit with { Needs = unit.Needs with { Food = number } },
                    "drink" => unit with { Needs = unit.Needs with { Drink = number } },
                    "crystal" => unit with { Needs = unit.Needs with { Crystal = number } },
                    "armaments" => unit with { Needs = unit.Needs with { Armaments = number } },
                    "march" => unit with { March = number },
                    _ => throw new ContentException([$"Nothing about a unit is called {names[1]}."]),
                };
                content = content with { Units = content.Units.ToFrozenDictionary(entry => entry.Key, entry => entry.Key == unit.Id ? changed : entry.Value) };
                continue;
            }

            JsonObject numbers = all.Select(numbers => Find(numbers, names)).FirstOrDefault(numbers => numbers is not null)
                ?? throw new ContentException([$"There is no number \"{pair[0]}\", only {string.Join(", ", all.SelectMany(numbers => NamesIn(numbers, string.Empty)))}."]);
            numbers[names[^1]] = int.Parse(pair[1]);
        }

        Injuries chances = injuries.Deserialize<Injuries>(JsonSerializerOptions.Web)!;
        content = content with
        {
            Rules = content.Rules with
            {
                Opponent = opponent.Deserialize<OpponentRules>(JsonSerializerOptions.Web)!,
                Pricing = pricing.Deserialize<PricingRules>(JsonSerializerOptions.Web)!,
                Sharing = sharing.Deserialize<SharingRules>(JsonSerializerOptions.Web)!,
                Garrisons = garrisons.Deserialize<GarrisonRules>(JsonSerializerOptions.Web)!,
                Equipment = equipment.Deserialize<EquipmentRules>(JsonSerializerOptions.Web)!,
                Injuries = new InjuryRules
                {
                    Champions = new InjuryChance(chances.ChampionsFirst, chances.ChampionsPerLevel, chances.ChampionsMost),
                    Squads = new InjuryChance(chances.SquadsFirst, chances.SquadsPerLevel, chances.SquadsMost),
                },
                Trials = trials.Deserialize<TrialRules>(JsonSerializerOptions.Web)!,
            },
        };
        return content.WithTrials();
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
