using Covenant.Content;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Cli;

/// <content>What it is worth that a library only teaches those who come from its town.</content>
internal sealed partial class CampaignReport
{
    /// <summary>
    /// Two who are equal but for the libraries and towers of one of them: they are there for everybody of theirs who casts, wherever those come from,
    /// and only as long as they hold their towns. That was the rule for everybody once. Both decide in the same way, by the rule of today.
    /// </summary>
    private void PrintLibraries()
    {
        Handicap forTheRealm = new(SharesLibraries: true);
        foreach (MapFile map in MapFile.LoadAll(_content, packs))
        {
            PrintDuels($"libraries for the realm, {map.Name}", Mirrored(map), forTheRealm);
        }

        PrintDuels("libraries for the realm, random", RandomWorld, forTheRealm);
    }

    /// <summary>All who cast know what stands in any town of their side now, and nothing else.</summary>
    private void ShareLibraries(CampaignState state, int player)
    {
        string[]? taught = null;
        foreach (Squad squad in state.Armies.Where(army => army.Owner == player).SelectMany(army => army.Squads).Where(squad => _content.Units[squad.Unit].Mana > 0))
        {
            taught ??= [.. state.Sites.Where(site => site.Owner == player).SelectMany(site => site.Buildings).Distinct().Where(building => _content.Teaches(_content.Buildings[building]))];
            squad.Taught.Clear();
            squad.Taught.AddRange(taught);
        }
    }
}
