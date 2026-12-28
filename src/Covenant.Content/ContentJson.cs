using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Content;

/// <summary>
/// One strict JSON dialect for content, maps and saves. Unknown fields are errors, and so are missing ones, unless they have
/// a usual value.
/// </summary>
public static class ContentJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        AllowTrailingCommas = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        IgnoreReadOnlyProperties = true,
        IndentSize = 2,
        NewLine = "\n",
        NumberHandling = JsonNumberHandling.Strict,
        PropertyNameCaseInsensitive = false,
        ReadCommentHandling = JsonCommentHandling.Skip,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { LeaveOutUsualValues, ReadOldSaves, RefuseWhatOthersGive } },
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    public static readonly JsonDocumentOptions DocumentOptions = new()
    {
        AllowTrailingCommas = Options.AllowTrailingCommas,
        CommentHandling = Options.ReadCommentHandling,
    };

    /// <summary>Whatever can be missing in a file is not written when it has its usual value. That keeps maps easy to read.</summary>
    private static void LeaveOutUsualValues(JsonTypeInfo type)
    {
        foreach (JsonPropertyInfo property in type.Properties)
        {
            if (property.AssociatedParameter is { HasDefaultValue: true } parameter)
            {
                property.ShouldSerialize = (_, value) => !Equals(value, parameter.DefaultValue);
            }
        }
    }

    /// <summary>
    /// What a unit only has from its race or its culture, or what the loader counts, is no field of its own record, so whoever writes it
    /// there gets an error like for any other unknown field. Without this it would be skipped without a word, because nothing can set it.
    /// </summary>
    private static void RefuseWhatOthersGive(JsonTypeInfo type)
    {
        string[] given = type.Type == typeof(UnitDef)
            ? [
                nameof(UnitDef.NaturalArmour), nameof(UnitDef.Resistance), nameof(UnitDef.Gift), nameof(UnitDef.Learning), nameof(UnitDef.Race), nameof(UnitDef.People),
                nameof(UnitDef.Type), nameof(UnitDef.Form),
            ]
            : type.Type == typeof(LookDef) ? [nameof(LookDef.Dress), nameof(LookDef.Headgear), nameof(LookDef.LeavesMount)] : type.Type == typeof(SpriteSheet) ? [nameof(SpriteSheet.Rows)]
            : type.Type == typeof(AbilityDef) ? [nameof(AbilityDef.Better)] : [];
        given = [.. given.Select(JsonNamingPolicy.CamelCase.ConvertName)];
        foreach (JsonPropertyInfo property in type.Properties.Where(property => given.Contains(property.Name)).ToArray())
        {
            type.Properties.Remove(property);
        }
    }

    /// <summary>
    /// Until buildings took turns, every place could build once in each of them, and a save said whether it had. Nobody counts
    /// that any more, but whoever has such a save can go on with it: whatever stood there stands.
    /// </summary>
    private static void ReadOldSaves(JsonTypeInfo type)
    {
        if (type.Type == typeof(Site))
        {
            JsonPropertyInfo hasBuilt = type.CreateJsonPropertyInfo(typeof(bool), "hasBuilt");
            hasBuilt.Set = (_, _) => { };
            type.Properties.Add(hasBuilt);
        }
    }

    /// <summary>Writes beside the old file and swaps the new one in, so a crash can never leave half a file.</summary>
    /// <param name="waitsForDisk">Whether not even a computer that loses its power can leave half a file. It takes a little longer.</param>
    internal static void Write(string file, string json, bool waitsForDisk = false)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        string draft = file + ".new";
        try
        {
            using (FileStream stream = File.Create(draft))
            {
                stream.Write(Encoding.UTF8.GetBytes(json));
                stream.Flush(flushToDisk: waitsForDisk);
            }

            File.Move(draft, file, overwrite: true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // On a full disk half a draft only takes away more room. The old file is as it was.
            Discard(draft);
            throw;
        }
    }

    private static void Discard(string draft)
    {
        try
        {
            File.Delete(draft);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Whoever keeps us from deleting it is the reason why it could not be written, and that is told already.
        }
    }
}
