using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Content.Tests;

/// <summary>
/// What the weapons and the armour of every squad are worth in battle and in gold. Like the numbers of <see cref="SameDiceTests"/>,
/// one of these changes whenever a rule or the content that it depends on does. Replace it then, after checking that you meant to.
/// </summary>
public sealed partial class GearAsBeforeTests : IDisposable
{
    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);
    private static readonly MapSite Home = new("home", "base:capital", "Home", 4, 4, 0, []);
    private static readonly MapSite Away = new("away", "base:capital", "Away", 28, 28, 0, []);

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-gear-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>All nine types of troops, and the outsiders who carry weapons.</summary>
    [Theory]
    [InlineData("base:light-infantry", 78992462542987784UL)]
    [InlineData("base:skirmisher", 10044983730604859750UL)]
    [InlineData("base:heavy-infantry", 8957129757683570164UL)]
    [InlineData("base:light-cavalry", 3595915484534927724UL)]
    [InlineData("base:mounted-archer", 9422459570444945167UL)]
    [InlineData("base:heavy-cavalry", 554665217823280491UL)]
    [InlineData("base:archer", 16172730944598857102UL)]
    [InlineData("base:armoured-archer", 6491624353675925833UL)]
    [InlineData("base:ranger", 15320561576947382469UL)]
    [InlineData("base:bandit", 16853933652995637895UL)]
    [InlineData("base:outlaw-archer", 1956596434743101217UL)]
    [InlineData("base:goblin", 18132852373206588162UL)]
    [InlineData("base:wolf-rider", 17673269574686474734UL)]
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

    /// <summary>
    /// A file that knows only one number for everything that a squad carries is read and written again. Since the number below was written
    /// down, captains have lost their mana, and a save also says who has built a place, who is on watch and what is damaged. Without that
    /// it is the same to the last letter.
    /// </summary>
    [Fact]
    public void An_old_game_is_written_as_it_always_was()
    {
        const int ManaOfACaptain = 180;
        (MapFile map, Campaign campaign) = SaveFile.Load(Path.Combine(Folders.OldSaves, "before-guildhalls.json"), Content);
        Squad[] captains = [.. campaign.State.Armies.SelectMany(army => army.Squads).Where(squad => Content.Units[squad.Unit].Role == UnitRole.Champion)];
        Assert.Equal([0, 0], captains.Select(captain => captain.Mana));
        Array.ForEach(captains, captain => captain.Mana = ManaOfACaptain);
        string file = Path.Combine(_folder, "again.json");
        SaveFile.Write(file, map, campaign.State);
        string written = SinceThen().Replace(File.ReadAllText(file), string.Empty);
        string number = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(written)));
        Assert.StartsWith("EC288A103B490FA3692BD7DA046513048A8DBD9187B1C19E", number, StringComparison.Ordinal);
    }

    /// <summary>Whole lines of a save, each with its usual value: who is on watch, what is damaged or robbed, and who has built a place.</summary>
    [GeneratedRegex("""^ *"(?:(?:watchUntil|rests)": 0|(?:isRobbed|isResting)": false|builtBy": \{[^}]*\}),\n""", RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex SinceThen();
}
