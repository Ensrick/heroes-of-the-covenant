using System.Security.Cryptography;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Content.Tests;

/// <summary>
/// What the weapons and the armour of every squad are worth in battle and in gold. Like the numbers of <see cref="SameDiceTests"/>,
/// one of these changes whenever a rule or the content that it depends on does. Replace it then, after checking that you meant to.
/// </summary>
public sealed class GearAsBeforeTests : IDisposable
{
    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);
    private static readonly MapSite Home = new("home", "base:capital", "Home", 4, 4, 0, []);
    private static readonly MapSite Away = new("away", "base:capital", "Away", 28, 28, 0, []);

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-gear-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>All nine types of troops, and the outsiders who carry weapons.</summary>
    [Theory]
    [InlineData("base:light-infantry", 78992462542987784UL)]
    [InlineData("base:skirmisher", 10967942946439663725UL)]
    [InlineData("base:heavy-infantry", 8957129757683570164UL)]
    [InlineData("base:light-cavalry", 4908705787722422721UL)]
    [InlineData("base:mounted-archer", 10392574943908835937UL)]
    [InlineData("base:heavy-cavalry", 13767869817727950309UL)]
    [InlineData("base:archer", 1441165662603821537UL)]
    [InlineData("base:armoured-archer", 1983756532532678966UL)]
    [InlineData("base:ranger", 6040207774527094151UL)]
    [InlineData("base:bandit", 16853933652995637895UL)]
    [InlineData("base:outlaw-archer", 5929533591567677574UL)]
    [InlineData("base:goblin", 18132852373206588162UL)]
    [InlineData("base:wolf-rider", 781860166840940142UL)]
    public void Every_kit_is_worth_what_it_was(string unit, ulong expected)
    {
        MapFile map = CampaignTests.Map(Home, Away);
        Campaign campaign = (map with { Starts = [map.Starts[0] with { Squads = [new SquadSpec("base:captain"), new SquadSpec(unit)] }, map.Starts[1]] })
            .StartCampaign(Content, seed: 1, humanStart: 0);
        Squad squad = campaign.State.Armies[0].Squads[1];
        FactionDef owner = campaign.State.Players[0].Faction;
        List<string> parts = [];
        foreach ((int craft, int blessing, Grip? grip) in from craft in Enumerable.Range(0, 4)
                                                          from blessing in Enumerable.Range(0, 4)
                                                          from grip in (Grip?[])[null, Grip.Shield, Grip.BothHands]
                                                          select (craft, blessing, grip))
        {
            Kit? kit = (craft, blessing, grip) == (0, 0, null) ? null : new Kit(craft, Grip: grip, Blessing: blessing);
            IReadOnlyList<SquadChange> changes = Content.KitChangesOf(Content.Units[unit], owner, kit);
            SquadChange sum = SquadChange.Sum(changes);
            string part = $"+{craft} blessed {blessing} {grip}: {changes.Count} changes, attack {sum.Attack}, blows {sum.Blows}, armour {sum.Armour}, shots {sum.Shots}, aim {sum.Aim}, supply {sum.Supply}, others {sum.Speed} {sum.Interval} {sum.Range}";
            foreach (int level in (int[])[1, 5])
            {
                (squad.Kit, squad.Level) = (kit, level);
                squad.FigureHealth.Clear();
                squad.FigureHealth.AddRange(Squad.Fresh(Content, 0, unit, level).FigureHealth);
                int[] gains = [.. Enumerable.Range(1, 3).Select(steps => campaign.GainFrom(new Kit(steps, Blessing: steps - 1), squad))];
                part += $"; level {level}: strength {campaign.StrengthOf([squad])}, steps {string.Join(' ', Kit.Kinds.Select(kind => campaign.StepPriceOf(squad, kind)))}, blessing {campaign.BlessingPriceOf(squad)}, gains {string.Join(' ', gains)}";
            }

            parts.Add(part);
        }

        StateHash hash = new();
        parts.ForEach(hash.Add);
        Assert.True(expected == hash.Value, $"{unit}: {hash.Value}UL\n{string.Join('\n', parts)}");
    }

    /// <summary>A file that knows only one number for everything that a squad carries is read and written again.</summary>
    [Fact]
    public void An_old_game_is_written_as_it_always_was()
    {
        (MapFile map, Campaign campaign) = SaveFile.Load(Path.Combine(Folders.OldSaves, "before-guildhalls.json"), Content);
        string file = Path.Combine(_folder, "again.json");
        SaveFile.Write(file, map, campaign.State);
        string number = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)));
        Assert.StartsWith("09A8B7C0680C047F28856AD23451BB1024B68EF21DD98B2A", number, StringComparison.Ordinal);
    }
}
