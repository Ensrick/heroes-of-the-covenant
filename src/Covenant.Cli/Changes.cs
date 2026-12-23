using System.Collections.Frozen;
using System.Text.Json;
using System.Text.Json.Nodes;
using Covenant.Content;
using Covenant.Core.Definitions;

namespace Covenant.Cli;

/// <summary>Numbers that differ in one row of a report, written like "patience=20,rivalOdds=8000".</summary>
internal static class Changes
{
    /// <param name="change">
    /// Numbers of <see cref="OpponentRules"/> or <see cref="PricingRules"/>, by the names that they have in rules.json. And "slots", how
    /// many squads fight at once at every place. With 99 a computer decides as if everybody always did.
    /// </param>
    public static GameContent Apply(GameContent content, string change)
    {
        JsonObject opponent = ToJson(content.Rules.Opponent);
        JsonObject pricing = ToJson(content.Rules.Pricing);
        foreach (string[] pair in change.Split(',').Select(part => part.Split('=')))
        {
            if (pair[0] == "slots")
            {
                int slots = int.Parse(pair[1]);
                content = content with { Places = content.Places.ToFrozenDictionary(place => place.Key, place => place.Value with { Slots = slots }) };
                continue;
            }

            JsonObject numbers = opponent.ContainsKey(pair[0]) ? opponent : pricing.ContainsKey(pair[0]) ? pricing
                : throw new ContentException([$"The computer has no number \"{pair[0]}\", only {string.Join(", ", opponent.Concat(pricing).Select(number => number.Key))}."]);
            numbers[pair[0]] = int.Parse(pair[1]);
        }

        return content with
        {
            Rules = content.Rules with
            {
                Opponent = opponent.Deserialize<OpponentRules>(JsonSerializerOptions.Web)!,
                Pricing = pricing.Deserialize<PricingRules>(JsonSerializerOptions.Web)!,
            },
        };
    }

    private static JsonObject ToJson<T>(T rules) => JsonSerializer.SerializeToNode(rules, JsonSerializerOptions.Web)!.AsObject();
}
