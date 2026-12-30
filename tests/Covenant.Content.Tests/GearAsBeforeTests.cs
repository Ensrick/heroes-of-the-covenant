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
    [InlineData("base:light-infantry", 13656246695465816000UL)]
    [InlineData("base:skirmisher", 10806306704762651822UL)]
    [InlineData("base:heavy-infantry", 1948659411679658550UL)]
    [InlineData("base:light-cavalry", 17812878996546866694UL)]
    [InlineData("base:mounted-archer", 8019558236475421443UL)]
    [InlineData("base:heavy-cavalry", 2161864867642985590UL)]
    [InlineData("base:archer", 3283389257991176795UL)]
    [InlineData("base:armoured-archer", 9520082782106172552UL)]
    [InlineData("base:ranger", 8393726069347116123UL)]
    [InlineData("base:bandit", 3626750404794629173UL)]
    [InlineData("base:outlaw-archer", 15554837389104346508UL)]
    [InlineData("base:goblin", 11710275498458764664UL)]
    [InlineData("base:wolf-rider", 15857640152452903234UL)]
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
    /// casts, and every enemy resists something. The numbers were written down before the change. Every step gives three times as much
    /// since then, so this uses what it gave until December 2026.
    /// </summary>
    [Theory]
    [InlineData("base:light-infantry", 10819703410453930304UL)]
    [InlineData("base:skirmisher", 12097518779180303935UL)]
    [InlineData("base:heavy-infantry", 5972573822815949297UL)]
    [InlineData("base:light-cavalry", 15218836731639404653UL)]
    [InlineData("base:mounted-archer", 10524905978924708659UL)]
    [InlineData("base:heavy-cavalry", 9949802023683019896UL)]
    [InlineData("base:archer", 1664313043311862168UL)]
    [InlineData("base:armoured-archer", 11529070132775396655UL)]
    [InlineData("base:ranger", 4599204011010997815UL)]
    [InlineData("base:goblin", 8639402419245110461UL)]
    public void Everything_enchanted_together_fights_as_consecrated_things_did(string unit, ulong expected)
    {
        BlessingDef now = Content.Rules.Equipment.Blessing!;
        GameContent content = Content with
        {
            Rules = Content.Rules with
            {
                Equipment = Content.Rules.Equipment with
                {
                    Blessing = now with
                    {
                        Weapon = now.Weapon! with { Change = new MagicChange(Blows: 200) },
                        Armour = now.Armour! with { Change = new MagicChange(Resistance: 500) },
                        Bow = now.Bow! with { Change = new MagicChange(Shots: 100) },
                        Arrows = now.Arrows! with { Change = new MagicChange(Shots: 100) },
                    },
                },
            },
        };
        MapFile map = CampaignTests.Map(Home, Away);
        Campaign campaign = (map with
        {
            Starts =
            [
                map.Starts[0] with { Squads = [new SquadSpec("base:captain"), .. Enumerable.Repeat(new SquadSpec(unit), 4)] },
                map.Starts[1] with { Squads = [new SquadSpec("base:mage"), new SquadSpec("base:light-infantry"), new SquadSpec("base:archer"), new SquadSpec("base:heavy-cavalry"), new SquadSpec("base:heavy-infantry")] },
            ],
        }).StartCampaign(content, seed: 1, humanStart: 0);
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
    /// down, captains have lost their mana and armoured archers some of their health, there have been two more editions, and a save also
    /// says who has built a place, who is on watch, what is damaged, where magic has shown something, what squads have learned in
    /// libraries and at schools, of which people they are, and in the land of which castle a place lies. Without that it is the same to the last letter.
    /// </summary>
    [Fact]
    public void An_old_game_is_written_as_it_always_was()
    {
        const int ManaOfACaptain = 180;
        const int HealthOfAnArmouredArcher = 3000;
        (MapFile map, Campaign campaign) = SaveFile.Load(Path.Combine(Folders.OldSaves, "before-guildhalls.json"), Content);
        Squad[] captains = [.. campaign.State.Armies.SelectMany(army => army.Squads).Where(squad => Content.Units[squad.Unit].Role == UnitRole.Champion)];
        Assert.Equal([0, 0], captains.Select(captain => captain.Mana));
        Array.ForEach(captains, captain => captain.Mana = ManaOfACaptain);
        foreach (Squad archers in campaign.State.Sites.SelectMany(site => site.Home).Where(squad => squad.Unit == "base:armoured-archer"))
        {
            int figures = archers.FigureHealth.Count;
            archers.FigureHealth.Clear();
            archers.FigureHealth.AddRange(Enumerable.Repeat(HealthOfAnArmouredArcher, figures));
        }

        string file = Path.Combine(_folder, "again.json");
        SaveFile.Write(file, map, campaign.State);
        string written = SinceThen().Replace(File.ReadAllText(file), string.Empty).Replace("\"edition\": 4", "\"edition\": 2", StringComparison.Ordinal);
        string number = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(written)));
        Assert.StartsWith("EC288A103B490FA3692BD7DA046513048A8DBD9187B1C19E", number, StringComparison.Ordinal);
    }

    /// <summary>
    /// Whole lines of a save, each with its usual value: who is on watch, what is damaged, robbed or raided, where magic has shown something, that nobody
    /// has learned in a library or studied at a school, that everybody is of the people of their ruler, that nobody has cleared a lair for the lord of a
    /// castle, that no castle is close and nobody rides out of one, and who has built a place.
    /// </summary>
    [GeneratedRegex("""^ *"(?:(?:watchUntil|rests|ruins|booty)": 0|(?:isRobbed|isResting|isGoingHome)": false|vision": null|homeTown": null|(?:castle|ridersBack|takenFrom|takenOn|siege)": null|(?:cleared|debts|riders)": \[\]|culture": null|taught": \[\]|studied": \[\]|study": null|builtBy": \{[^}]*\}),\n""", RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex SinceThen();
}
