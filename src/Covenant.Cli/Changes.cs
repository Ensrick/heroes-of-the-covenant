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
    /// Numbers of <see cref="OpponentRules"/>, <see cref="PricingRules"/> or <see cref="SharingRules"/>, by the names that they have in
    /// rules.json. Numbers of <see cref="EquipmentRules"/> stand deeper, so they are written with all of their names, like
    /// "steps.weapon.change.blows=2000". And "slots", how many squads fight at once at every place. With 99 a computer decides as if
    /// everybody always did.
    /// </param>
    public static GameContent Apply(GameContent content, string change)
    {
        JsonObject opponent = ToJson(content.Rules.Opponent);
        JsonObject pricing = ToJson(content.Rules.Pricing);
        JsonObject sharing = ToJson(content.Rules.Sharing);
        JsonObject equipment = ToJson(content.Rules.Equipment);
        JsonObject[] all = [opponent, pricing, sharing, equipment];
        foreach (string[] pair in change.Split(',').Select(part => part.Split('=')))
        {
            if (pair[0] == "slots")
            {
                int slots = int.Parse(pair[1]);
                content = content with { Places = content.Places.ToFrozenDictionary(place => place.Key, place => place.Value with { Slots = slots }) };
                continue;
            }

            string[] names = pair[0].Split('.');
            JsonObject numbers = all.Select(numbers => Find(numbers, names)).FirstOrDefault(numbers => numbers is not null)
                ?? throw new ContentException([$"There is no number \"{pair[0]}\", only {string.Join(", ", all.SelectMany(numbers => NamesIn(numbers, string.Empty)))}."]);
            numbers[names[^1]] = int.Parse(pair[1]);
        }

        return content with
        {
            Rules = content.Rules with
            {
                Opponent = opponent.Deserialize<OpponentRules>(JsonSerializerOptions.Web)!,
                Pricing = pricing.Deserialize<PricingRules>(JsonSerializerOptions.Web)!,
                Sharing = sharing.Deserialize<SharingRules>(JsonSerializerOptions.Web)!,
                Equipment = equipment.Deserialize<EquipmentRules>(JsonSerializerOptions.Web)!,
            },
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

    private static JsonObject ToJson<T>(T rules) => JsonSerializer.SerializeToNode(rules, JsonSerializerOptions.Web)!.AsObject();
}
