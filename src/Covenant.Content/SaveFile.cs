using System.Text.Json;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Content;

/// <summary>
/// A saved game. It holds the whole map and state, so it does not depend on the map file still being
/// there, and it never replays commands, so a rule change cannot alter what already happened.
/// </summary>
public sealed record SaveFile(int FormatVersion, MapFile Map, CampaignState State)
{
    public const int CurrentVersion = 1;

    public static void Write(string file, MapFile map, CampaignState state)
    {
        string json = JsonSerializer.Serialize(new SaveFile(CurrentVersion, map, state), ContentJson.Options);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);

        // Written beside the old save and swapped in, so a crash can never leave half a file.
        string draft = file + ".new";
        File.WriteAllText(draft, json);
        File.Move(draft, file, overwrite: true);
    }

    public static (MapFile Map, Campaign Campaign) Load(string file, GameContent content)
    {
        List<string> problems = [];
        SaveFile? save = ContentLoader.Read<SaveFile>(file, problems);
        if (save is { FormatVersion: not CurrentVersion })
        {
            problems.Add($"This save has format {save.FormatVersion}, this game reads {CurrentVersion}.");
        }

        if (save is null || problems.Count > 0)
        {
            throw new ContentException(problems);
        }

        problems.AddRange(save.Map.Check(content));
        IEnumerable<Squad> squads = save.State.Armies.SelectMany(army => army.Squads)
            .Concat(save.State.Sites.SelectMany(site => site.Guards));
        problems.AddRange(squads.Where(squad => !content.Units.ContainsKey(squad.Unit))
            .Select(squad => $"The save needs unit '{squad.Unit}', which no loaded pack provides."));
        return problems.Count == 0
            ? (save.Map, new Campaign(content, save.Map.BuildWorld(content), save.State))
            : throw new ContentException(problems);
    }
}
