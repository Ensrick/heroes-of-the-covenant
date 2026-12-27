using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using Covenant.Core.Definitions;

namespace Covenant.Content;

/// <summary>
/// Reads the records of content files. One that says <c>"like": "base:boar"</c> is the same as that one except for what it
/// writes itself, so a pack only writes what is different, and the rest follows the open set when its numbers change. Whoever
/// is like nobody is read as it stands. The strict checks see the whole record in any case.
/// </summary>
internal sealed class Likeness
{
    private const string Like = "like";
    private const string Id = "id";
    private const string Sides = "sides";

    /// <summary>At the beginning of a list it stands for all entries of the model.</summary>
    private const string Rest = "...";

    /// <summary>All records so far as they are written, those that are like others with everything that they have kept.</summary>
    private readonly Dictionary<(Type Kind, string Id), JsonElement> _models = [];

    /// <summary>What each new record that is like another one has kept, a line for each.</summary>
    public List<string> Kept { get; } = [];

    /// <summary>The records of a file, as far as they can be read.</summary>
    public IReadOnlyList<T> Read<T>(string file, List<string> problems)
        where T : class
    {
        IReadOnlyList<JsonElement> entries = EntriesOf(file);
        if (!entries.Any(entry => Has(entry, Like) || HasSides<T>(entry)))
        {
            foreach (JsonElement entry in entries)
            {
                Remember<T>(entry);
            }

            return ContentLoader.Read<List<T>>(file, problems) ?? [];
        }

        List<T> records = [];
        foreach ((int number, JsonElement entry) in entries.Index())
        {
            string? id = TextOf(entry, Id);
            string name = $"{Path.GetFileName(file)}: {(id is null ? $"record {number + 1}" : $"'{id}'")}";
            if (entry.ValueKind != JsonValueKind.Object)
            {
                problems.Add($"{name} has to be in braces.");
                continue;
            }

            JsonElement whole = entry;
            if (Has(entry, Like))
            {
                string? like = TextOf(entry, Like);
                if (like is null || !_models.TryGetValue((typeof(T), like), out JsonElement model))
                {
                    problems.Add(like is null ? $"{name}: 'like' has to be the id of another record." : $"{name} is like '{like}', which nothing before it provides.");
                    continue;
                }

                (JsonObject from, JsonObject own) = ((JsonObject)NodeOf(model)!, (JsonObject)NodeOf(entry)!);
                whole = JsonSerializer.SerializeToElement(Apply<T>(from, own, isSame: id == like));
                if (id is not null && id != like)
                {
                    Kept.Add($"{name} is like '{like}' and keeps {Listed(KeptOf(whole, own))}.{LeftOutOf(from, whole)}");
                }
            }

            // Whoever is like a culture and changes it wants its sides to follow, so they are remembered as they are written.
            Remember<T>(whole);
            try
            {
                records.Add(ContentLoader.ParseText<T>((HasSides<T>(whole) ? WithWholeSides(whole) : whole).GetRawText(), version: null));
            }
            catch (JsonException error)
            {
                // Lines and columns are not those of the file, so they would only lead astray.
                problems.Add($"{name}: {error.Message.Split(" | LineNumber")[0]}");
            }
        }

        return records;
    }

    /// <summary>A model with everything that a record writes itself.</summary>
    /// <param name="isSame">Whether the record changes its model, and is not a new one.</param>
    public static JsonObject Apply<T>(JsonObject model, JsonObject record, bool isSame)
    {
        JsonObject kept = (JsonObject)model.DeepClone();
        kept.Remove(Id);
        foreach (string field in isSame ? [] : NeverKept(typeof(T)))
        {
            kept.Remove(field);
        }

        JsonObject whole = Merge(typeof(T), kept, record);
        whole.Remove(Like);
        return whole;
    }

    /// <summary>
    /// What a new record has to say itself, or it goes without: who can recruit a unit and what is told about it, and for whom a
    /// race stands in or which one it has joined. So nobody can recruit a copy by accident. In reports everybody needs a sign of their own.
    /// </summary>
    private static string[] NeverKept(Type kind) =>
        kind == typeof(UnitDef) ? ["glyph", "follows", "building", "district", "mercenary", "conventional", "replaces", "about", "forms"]
        : kind == typeof(RaceDef) ? ["branch", "kinds", "joined"]
        : [];

    /// <summary>
    /// Objects come together field by field, and a list takes the place of the other one, unless it begins with "...". Null takes a
    /// field away, so that it is as usual, and an entry out of braces whose names are free. What has no usual value, like the shots of
    /// somebody who never shoots, stays null, and so does what is no field or entry at all, for the strict checks to find.
    /// </summary>
    private static JsonObject Merge(Type type, JsonObject model, JsonObject record)
    {
        JsonTypeInfo info = ContentJson.Options.GetTypeInfo(Nullable.GetUnderlyingType(type) ?? type);
        IList<JsonPropertyInfo> fields = info.Properties;
        JsonObject whole = (JsonObject)model.DeepClone();
        foreach ((string name, JsonNode? value) in record)
        {
            JsonPropertyInfo? field = fields.FirstOrDefault(field => field.Name == name);
            bool isEntry = info.Kind == JsonTypeInfoKind.Dictionary && whole.ContainsKey(name);
            if (value is null && (isEntry || field is { AssociatedParameter.HasDefaultValue: true } or { AssociatedParameter: null, Set: not null, IsRequired: false }))
            {
                whole.Remove(name);
                continue;
            }

            whole[name] = value switch
            {
                JsonObject part => Merge(field?.PropertyType ?? typeof(object), whole[name] as JsonObject ?? [], part),
                JsonArray list when IsMore(list) => new JsonArray([.. (whole[name] as JsonArray ?? []).Concat(list.Skip(1)).Select(entry => entry?.DeepClone())]),
                _ => value?.DeepClone(),
            };
        }

        return whole;
    }

    private static bool HasSides<T>(JsonElement record) => typeof(T) == typeof(CultureDef) && Has(record, Sides) && record.GetProperty(Sides).ValueKind == JsonValueKind.Array;

    /// <summary>
    /// The same culture, in which every side has all that it does not write itself from the culture. It is what <c>like</c> does with
    /// records, and in the same way: braces field by field, a list in place of the other one, and null for the usual.
    /// </summary>
    private static JsonElement WithWholeSides(JsonElement culture)
    {
        JsonObject whole = (JsonObject)NodeOf(culture)!;
        JsonObject model = [];
        foreach (JsonPropertyInfo field in ContentJson.Options.GetTypeInfo(typeof(SideDef)).Properties)
        {
            if (whole[field.Name] is { } value)
            {
                model[field.Name] = value.DeepClone();
            }
        }

        whole[Sides] = new JsonArray([.. ((JsonArray)whole[Sides]!).Select(side => side is JsonObject own ? Merge(typeof(SideDef), model, own) : side?.DeepClone())]);
        return JsonSerializer.SerializeToElement(whole);
    }

    private static bool IsMore(JsonArray list) => list.Count > 0 && list[0] is JsonValue first && first.GetValueKind() == JsonValueKind.String && first.GetValue<string>() == Rest;

    /// <summary>The names of all fields that a record has without writing them, with a dot before those of a part.</summary>
    private static IEnumerable<string> KeptOf(JsonElement whole, JsonObject own) => whole.EnumerateObject().SelectMany(field =>
        !own.TryGetPropertyValue(field.Name, out JsonNode? written) ? [field.Name]
        : field.Value.ValueKind == JsonValueKind.Object && written is JsonObject part ? KeptOf(field.Value, part).Select(name => $"{field.Name}.{name}")
        : written is JsonArray list && IsMore(list) && field.Value.GetArrayLength() >= list.Count ? [$"the entries of {field.Name}"]
        : Enumerable.Empty<string>());

    private static string LeftOutOf(JsonObject model, JsonElement whole)
    {
        string[] without = [.. model.Select(field => field.Key).Where(name => !whole.TryGetProperty(name, out _))];
        return without.Length == 0 ? string.Empty : $" It goes without {Listed(without)}.";
    }

    private static string Listed(IEnumerable<string> names) => string.Join(", ", names.DefaultIfEmpty("nothing"));

    private void Remember<T>(JsonElement record)
    {
        if (TextOf(record, Id) is { } id)
        {
            _models[(typeof(T), id)] = record;
        }
    }

    /// <summary>The entries of a list in a file. None if it is broken, and then whoever reads it says why.</summary>
    private static IReadOnlyList<JsonElement> EntriesOf(string file)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(File.ReadAllText(file), ContentJson.DocumentOptions);
            return document.RootElement.ValueKind == JsonValueKind.Array ? [.. document.RootElement.Clone().EnumerateArray()] : [];
        }
        catch (Exception error) when (error is JsonException or IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private static bool Has(JsonElement record, string field) => record.ValueKind == JsonValueKind.Object && record.TryGetProperty(field, out _);

    /// <summary>The text of a field. Null if there is none, or something else than a text.</summary>
    private static string? TextOf(JsonElement record, string field) =>
        Has(record, field) && record.GetProperty(field) is { ValueKind: JsonValueKind.String } value ? value.GetString() : null;

    /// <summary>A copy that can be changed. If a field is written twice, the last one counts, as for whoever reads a file without this.</summary>
    private static JsonNode? NodeOf(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                JsonObject record = [];
                foreach (JsonProperty field in element.EnumerateObject())
                {
                    record[field.Name] = NodeOf(field.Value);
                }

                return record;

            case JsonValueKind.Array:
                return new JsonArray([.. element.EnumerateArray().Select(NodeOf)]);

            default:
                return JsonValue.Create(element);
        }
    }
}
