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
    /// names that they have in rules.json. And "slots", how many squads fight at once at every place. With 99 a computer decides as if
    /// everybody always did. And the id of a place, how many of the people who live there defend it at most, like "base:town=10". The
    /// chances of <see cref="InjuryRules"/> are "championsFirst", "squadsMost" and so on, and "injuries=200" doubles all of them.
    /// </param>
    public static GameContent Apply(GameContent content, string change)
    {
        JsonObject opponent = ToJson(content.Rules.Opponent);
        JsonObject pricing = ToJson(content.Rules.Pricing);
        JsonObject sharing = ToJson(content.Rules.Sharing);
        JsonObject garrisons = ToJson(content.Rules.Garrisons);
        InjuryRules usual = content.Rules.Injuries;
        JsonObject injuries = ToJson(new Injuries(usual.Champions.First, usual.Champions.PerLevel, usual.Champions.Most, usual.Squads.First, usual.Squads.PerLevel, usual.Squads.Most));
        JsonObject[] all = [opponent, pricing, sharing, garrisons, injuries];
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

            JsonObject numbers = Array.Find(all, numbers => numbers.ContainsKey(pair[0]))
                ?? throw new ContentException([$"There is no number \"{pair[0]}\", only {string.Join(", ", all.SelectMany(numbers => numbers).Select(number => number.Key))}."]);
            numbers[pair[0]] = int.Parse(pair[1]);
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
                Injuries = new InjuryRules
                {
                    Champions = new InjuryChance(chances.ChampionsFirst, chances.ChampionsPerLevel, chances.ChampionsMost),
                    Squads = new InjuryChance(chances.SquadsFirst, chances.SquadsPerLevel, chances.SquadsMost),
                },
            },
        };
    }

    /// <summary>The numbers of <see cref="InjuryRules"/>, with a name for each of them.</summary>
    private sealed record Injuries(int ChampionsFirst, int ChampionsPerLevel, int ChampionsMost, int SquadsFirst, int SquadsPerLevel, int SquadsMost);

    private static JsonObject ToJson<T>(T rules) => JsonSerializer.SerializeToNode(rules, JsonSerializerOptions.Web)!.AsObject();
}
