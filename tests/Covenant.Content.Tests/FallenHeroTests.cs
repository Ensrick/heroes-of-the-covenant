using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>The game remembers the champions of a player who fall, so that healers can bring them back, see <see cref="HealerTests"/>. The rules are in docs/design/world.md.</summary>
public sealed class FallenHeroTests : IDisposable
{
    private const string Captain = "base:captain";
    private const string Warlord = "base:warlord";
    private const string Riders = "base:heavy-cavalry";

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-tests-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Whoever_falls_on_the_field_is_remembered_with_all_that_they_were()
    {
        Campaign campaign = AgainstOgres();
        Squad lord = campaign.State.Armies[0].Squads[0];
        (int level, string? own, string[] skills) = (lord.Level, lord.Specialization, [.. lord.Skills]);
        campaign.State.Turn = 7;
        LoseEverybody(campaign);

        // Somebody who is no champion is only another recruit away.
        FallenHero fallen = Assert.Single(campaign.State.Players[0].Fallen);
        Assert.Equal((7, lord.Id, Captain, level, own, 0), (fallen.Turn, fallen.Hero.Id, fallen.Hero.Unit, fallen.Hero.Level, fallen.Hero.Specialization, fallen.Hero.Movement));
        Assert.Equal(skills, fallen.Hero.Skills);
        Assert.Empty(fallen.Hero.FigureHealth);
        Assert.Empty(campaign.State.Players[1].Fallen);
    }

    /// <summary>They left the field alive, but an army that has already fled has nowhere to go.</summary>
    [Fact]
    public void Whoever_cannot_get_away_from_a_battle_is_remembered_once()
    {
        MapFile map = CampaignTests.Duel([.. Enumerable.Repeat(new SquadSpec("base:light-cavalry", 5), 6)], [new SquadSpec(Warlord), new SquadSpec("base:goblin")], distance: 4);
        Campaign campaign = CampaignTests.Start(map);
        LeaveSomebodyAtHome(campaign, 1);
        (Army hunter, Army hunted) = (campaign.State.Armies[0], campaign.State.Armies[1]);
        Squad lord = hunted.Squads[0];
        campaign.Execute(new MoveArmy(hunter.Id, hunted.Position));
        CampaignTests.FightWithRetreat(campaign, Battle.Defender);
        Assert.Empty(campaign.State.Players[1].Fallen);

        hunter.Squads.ForEach(squad => squad.Movement = Content.Units[squad.Unit].March);
        campaign.Execute(new MoveArmy(hunter.Id, hunted.Position));
        CampaignTests.FightWithRetreat(campaign, Battle.Defender);
        Assert.Null(campaign.State.Players[1].Lord);
        Assert.Equal(lord.Id, Assert.Single(campaign.State.Players[1].Fallen).Hero.Id);
        Assert.Empty(campaign.State.Players[0].Fallen);
    }

    [Fact]
    public void Nobody_remembers_the_heroes_of_a_player_who_is_out_of_the_game()
    {
        Campaign campaign = AgainstOgres(isLast: true);
        LoseEverybody(campaign);
        Assert.True(campaign.State.Players[0].IsDefeated);
        Assert.Empty(campaign.State.Players[0].Fallen);
    }

    [Fact]
    public void Others_do_not_learn_who_has_fallen()
    {
        Campaign campaign = AgainstOgres();
        LoseEverybody(campaign);
        Assert.Single(campaign.ViewOf(0).State.Players[0].Fallen);
        Assert.Empty(campaign.ViewOf(1).State.Players[0].Fallen);
    }

    [Fact]
    public void Saves_keep_them_and_those_from_before_have_none()
    {
        Campaign campaign = AgainstOgres();
        LoseEverybody(campaign);
        string file = SaveOf(campaign);
        Campaign loaded = SaveFile.Load(file, Content).Campaign;
        Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
        Assert.Equal(campaign.State.Players[0].Fallen[0].Hero.Id, Assert.Single(loaded.State.Players[0].Fallen).Hero.Id);
        campaign.State.Players[0].Fallen.Clear();
        Assert.NotEqual(campaign.State.Hash(), loaded.State.Hash());

        string old = string.Join('\n', File.ReadAllLines(SaveOf(campaign)).Where(line => !line.Contains("\"fallen\": []", StringComparison.Ordinal)));
        Assert.DoesNotContain("fallen", old, StringComparison.Ordinal);
        File.WriteAllText(file, old);
        Assert.All(SaveFile.Load(file, Content).Campaign.State.Players, player => Assert.Empty(player.Fallen));
    }

    [Fact]
    public void A_save_with_impossible_fallen_cannot_be_played()
    {
        foreach ((Action<Player> spoil, string problem) in ((Action<Player>, string)[])
        [
            (player => player.Fallen[0].Hero.FigureHealth.Add(1), "is remembered as a fallen champion, which it cannot be"),
            (player => player.Fallen[0].Hero.Level = Combat.MaximumLevel + 1, "is remembered as a fallen champion, which it cannot be"),
            (player => player.Fallen[0] = new FallenHero(1, Dead(Riders, id: 1)), "is remembered as a fallen champion, which it cannot be"),
            (player => player.Fallen[0] = new FallenHero(1, Dead("base:nobody", id: 1)), "no loaded pack provides the unit 'base:nobody'"),
            (player => player.Fallen[0] = new FallenHero(99, player.Fallen[0].Hero), "has fallen in a turn that has not come yet"),
            (player => player.Fallen.Add(player.Fallen[0]), "have the same id"),
        ])
        {
            Campaign campaign = AgainstOgres();
            LoseEverybody(campaign);
            spoil(campaign.State.Players[0]);
            string file = SaveOf(campaign);
            Assert.Contains(problem, Assert.Throws<ContentException>(() => SaveFile.Load(file, Content)).Message, StringComparison.Ordinal);
        }

        static Squad Dead(string unit, int id) => new() { Id = id, Unit = unit, FigureHealth = [] };
    }

    /// <summary>The first player attacks somebody whom they cannot beat.</summary>
    private static Campaign AgainstOgres(bool isLast = false)
    {
        Campaign campaign = CampaignTests.Start(CampaignTests.Duel([new SquadSpec(Captain, 3), new SquadSpec(Riders)], [.. Enumerable.Repeat(new SquadSpec("base:ogre", 5), 6)], distance: 6));
        if (!isLast)
        {
            LeaveSomebodyAtHome(campaign, 0);
        }

        return campaign;
    }

    /// <summary>Another army far away keeps the player in the game.</summary>
    private static void LeaveSomebodyAtHome(Campaign campaign, int player) => campaign.State.Armies.Add(new Army
    {
        Id = campaign.State.TakeId(),
        Owner = player,
        Position = new GridPoint(32, 32),
        Squads = [Squad.Fresh(Content, campaign.State.TakeId(), Riders, level: 1)],
    });

    private static void LoseEverybody(Campaign campaign)
    {
        Assert.True(campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, campaign.State.Armies[1].Position)).IsDone);
        CampaignTests.FightToTheEnd(campaign, Battle.Attacker);
    }

    private string SaveOf(Campaign campaign)
    {
        string file = Path.Combine(_folder, "fallen.save.json");
        SaveFile.Write(file, CampaignTests.Map(), campaign.State);
        return file;
    }
}
