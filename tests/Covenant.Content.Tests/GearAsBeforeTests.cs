using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Covenant.Core.Battles;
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
    [InlineData("base:light-infantry", 1861321524448040803UL)]
    [InlineData("base:skirmisher", 7294639605712855205UL)]
    [InlineData("base:heavy-infantry", 106439291008622470UL)]
    [InlineData("base:light-cavalry", 7721306466786772654UL)]
    [InlineData("base:mounted-archer", 10550249783426785984UL)]
    [InlineData("base:heavy-cavalry", 13912172295303340765UL)]
    [InlineData("base:archer", 4748177849647260450UL)]
    [InlineData("base:armoured-archer", 6321938304565371308UL)]
    [InlineData("base:ranger", 12389393418505976296UL)]
    [InlineData("base:bandit", 11684719899088328391UL)]
    [InlineData("base:outlaw-archer", 9501120450982939567UL)]
    [InlineData("base:goblin", 10662267579256247945UL)]
    [InlineData("base:wolf-rider", 2590523530562005769UL)]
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
                part += $"; level {level}: strength {campaign.StrengthOf([squad])}, steps {string.Join(' ', Kit.Kinds.Select(kind => campaign.StepPriceOf(squad, kind)))}, gains {string.Join(' ', gains)}";
            }

            parts.Add(part);
        }

        StateHash hash = new();
        parts.ForEach(hash.Add);
        Assert.True(expected == hash.Value, $"{unit}: {hash.Value}UL\n{string.Join('\n', parts)}");
    }

    /// <summary>
    /// Until every kind of things could be enchanted on its own, a temple consecrated all that a squad carries at once. Whoever has as
    /// many steps of everything fights to the last blow as they did then, in battles where blows and shots are exchanged, somebody
    /// casts, and every enemy resists something. The numbers were written down before the change.
    /// </summary>
    [Theory]
    [InlineData("base:light-infantry", 10699656615105733236UL)]
    [InlineData("base:skirmisher", 10703569020155624564UL)]
    [InlineData("base:heavy-infantry", 14697689944430484908UL)]
    [InlineData("base:light-cavalry", 10864610110878635292UL)]
    [InlineData("base:mounted-archer", 10959768273021899367UL)]
    [InlineData("base:heavy-cavalry", 10153681455129703693UL)]
    [InlineData("base:archer", 733156062417554857UL)]
    [InlineData("base:armoured-archer", 11640027185259901848UL)]
    [InlineData("base:ranger", 2419489598582006037UL)]
    [InlineData("base:goblin", 15215588915558867826UL)]
    public void Everything_enchanted_together_fights_as_consecrated_things_did(string unit, ulong expected)
    {
        MapFile map = CampaignTests.Map(Home, Away);
        Campaign campaign = (map with
        {
            Starts =
            [
                map.Starts[0] with { Squads = [new SquadSpec("base:captain"), .. Enumerable.Repeat(new SquadSpec(unit), 4)] },
                map.Starts[1] with { Squads = [new SquadSpec("base:mage"), new SquadSpec("base:light-infantry"), new SquadSpec("base:archer"), new SquadSpec("base:heavy-cavalry"), new SquadSpec("base:heavy-infantry")] },
            ],
        }).StartCampaign(Content, seed: 1, humanStart: 0);
        (Army army, Army rival) = (campaign.State.Armies[0], campaign.State.Armies[1]);
        StateHash hash = new();
        List<ulong> endings = [];
        foreach (int steps in (int[])[0, 1, 2, 3])
        {
            army.Squads.Skip(1).ToList().ForEach(squad => squad.Kit = steps == 0 ? null : new Kit(0, Blessing: steps));
            Battle battle = campaign.EncounterAt(rival.Position, army.Squads, army.Owner).Begin(seed: 5, number: 0);
            BattleAi.PlayOut(battle);
            endings.Add(battle.Hash());
            hash.Add(unchecked((long)battle.Hash()));
        }

        Assert.Equal(4, endings.Distinct().Count());
        Assert.True(expected == hash.Value, $"{unit}: {hash.Value}UL");
    }

    /// <summary>
    /// A file that knows only one number for everything that a squad carries is read and written again. Since the number below was written
    /// down, captains have lost their mana, there has been another edition, and a save also says who has built a place, who is on watch and
    /// what is damaged. Without that it is the same to the last letter.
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
        string written = SinceThen().Replace(File.ReadAllText(file), string.Empty).Replace("\"edition\": 3", "\"edition\": 2", StringComparison.Ordinal);
        string number = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(written)));
        Assert.StartsWith("EC288A103B490FA3692BD7DA046513048A8DBD9187B1C19E", number, StringComparison.Ordinal);
    }

    /// <summary>Whole lines of a save, each with its usual value: who is on watch, what is damaged or robbed, and who has built a place.</summary>
    [GeneratedRegex("""^ *"(?:(?:watchUntil|rests)": 0|(?:isRobbed|isResting)": false|builtBy": \{[^}]*\}),\n""", RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex SinceThen();
}
