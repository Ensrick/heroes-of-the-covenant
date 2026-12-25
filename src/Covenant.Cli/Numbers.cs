using System.Text.Json;
using System.Text.Json.Nodes;

namespace Covenant.Cli;

/// <summary>Tries other numbers than those in the files of the content, to find out which ones something should have.</summary>
internal static class Numbers
{
    /// <param name="change">Like "durationMs=12000,sweep.share=8000", with the names from the files.</param>
    /// <returns>The same with these numbers.</returns>
    public static T With<T>(T original, string change)
    {
        JsonObject before = JsonSerializer.SerializeToNode(original, JsonSerializerOptions.Web)!.AsObject();
        JsonObject all = before.DeepClone().AsObject();
        foreach (string[] pair in change.Split(',').Select(part => part.Split('=')))
        {
            string[] path = pair[0].Split('.');
            JsonObject numbers = all;
            foreach (string part in path[..^1])
            {
                numbers = (numbers[part] ??= new JsonObject()).AsObject();
            }

            numbers[path[^1]] = int.Parse(pair[1]);
        }

        // Whatever nobody knows is lost on the way back.
        T other = all.Deserialize<T>(JsonSerializerOptions.Web)!;
        return JsonNode.DeepEquals(before, JsonSerializer.SerializeToNode(other, JsonSerializerOptions.Web)) ? throw new ArgumentException($"\"{change}\" changes nothing.") : other;
    }
}
