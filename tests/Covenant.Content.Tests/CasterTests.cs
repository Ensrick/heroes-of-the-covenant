using System.Collections.Frozen;
using Covenant.Core.Balance;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Content.Tests;

/// <summary>Who casts and who has abilities instead, and what that means for saved games, for artifacts and for computer players.</summary>
public sealed class CasterTests : IDisposable
{
    private const string Tower = "base:mages-tower";

    private static readonly GameContent Content = TestContent.WithoutSkills;

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-tests-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>Those who cast have enough to click on, and nobody has nothing at all.</summary>
    [Fact]
    public void Every_champion_either_casts_or_has_abilities_to_use()
    {
        UnitDef[] champions = [.. Content.Units.Values.Where(unit => unit.Role == UnitRole.Champion)];
        Assert.All(champions, champion => Assert.NotEqual(champion.Mana > 0, Content.AbilitiesOf(champion).Any(ability => ability.Kind == AbilityKind.Order)));
        Assert.All(champions, champion => Assert.Contains(Content.AbilitiesOf(champion), ability => ability.Worth > 0));
        Assert.Contains(champions, champion => champion.Mana > 0);
    }

    /// <summary>A lord may not fall in a moment to somebody whom nobody could see, so all blows out of hiding together are not enough for that.</summary>
    [Fact]
    public void Nobody_kills_a_champion_out_of_hiding_before_anybody_can_help()
    {
        GameRules rules = Content.Rules;
        foreach (AbilityDef ability in Content.Abilities.Values.Where(ability => ability.Hide is not null))
        {
            foreach (UnitDef rogue in ability.Units.Select(id => Content.Units[id]))
            {
                int blows = 1 + (Math.Max(0, ability.Hide!.StrikesHardMs - 1) / rogue.Melee.IntervalMs);
                foreach (int level in (int[])[1, 4, 8])
                {
                    int attack = Combat.AtLevel(rules, rogue, rogue.Melee.Attack, level);
                    Assert.All(Content.Units.Values.Where(unit => unit.Role == UnitRole.Champion), victim =>
                    {
                        int harm = blows * FixedMath.ApplyBasisPoints(Combat.ExpectedDamage(rules, attack, rogue.Melee.Offence, rogue, victim, victim.Armour), rules.CriticalDamage);
                        Assert.True(harm < Combat.AtLevel(rules, victim, victim.Health, level), $"{rogue.Id} does {harm} to {victim.Id} at level {level}");
                    });
                }
            }
        }
    }

    /// <summary>In a saved game from before, captains still have mana. It is gone, and the player hears why.</summary>
    [Fact]
    public void A_saved_game_from_when_everybody_cast_can_be_played()
    {
        Campaign campaign = Start([new SquadSpec("base:captain"), new SquadSpec("base:mage"), new SquadSpec("base:heavy-infantry")]);
        int full = campaign.State.Armies[0].Squads[1].Mana;
        Assert.Equal((0, 0), (campaign.State.Armies[0].Squads[0].Mana, campaign.State.Armies[1].Squads[0].Mana));
        Assert.Empty(Load(campaign).StoppedCasting);

        campaign.State.Armies.ForEach(army => army.Squads[0].Mana = 120);
        campaign.State.Players[0].Fallen.Add(new FallenHero(1, new Squad { Id = campaign.State.TakeId(), Unit = "base:rogue", Mana = 50, FigureHealth = [] }));
        Campaign loaded = Load(campaign);
        Assert.Equal([0, full, 0], loaded.State.Armies[0].Squads.Select(squad => squad.Mana));
        Assert.Equal(0, loaded.State.Armies[1].Squads[0].Mana);
        Assert.Equal(0, loaded.State.Players[0].Fallen.Single().Hero.Mana);

        // Only those of the player who plays, and in an order that does not depend on anything else.
        Assert.Equal(["base:captain", "base:rogue"], loaded.StoppedCasting.Select(unit => unit.Id));
        Assert.Empty(Load(loaded).StoppedCasting);
    }

    /// <summary>Everything else goes to the first champion, and this would be of no use to them.</summary>
    [Fact]
    public void What_only_gives_mana_goes_to_somebody_who_casts()
    {
        ArtifactDef[] ofMana = [.. Content.Artifacts.Values.Where(artifact => artifact is { Mana: > 0, Army: null, Bearer: null, March: 0, Sight: 0, Healing: 0, Loot: 0 })];
        ArtifactDef other = Content.Artifacts.Values.First(artifact => artifact.Mana == 0);
        Assert.NotEmpty(ofMana);
        foreach (string[] army in (string[][])[["base:captain", "base:mage"], ["base:captain", "base:rogue"]])
        {
            Campaign campaign = Start([.. army.Select(unit => new SquadSpec(unit))]);
            campaign.State.Artifacts.Clear();
            campaign.State.Artifacts.AddRange(ofMana.Append(other).Select(artifact => new Artifact { Id = artifact.Id, Site = "village" }));
            Army ours = campaign.State.Armies[0];
            Assert.True(campaign.Execute(new MoveArmy(ours.Id, campaign.State.Sites[2].Position)).IsDone);
            Squad expected = Content.Units[army[1]].Mana > 0 ? ours.Squads[1] : ours.Squads[0];
            Assert.All(campaign.State.Artifacts, artifact => Assert.Equal(artifact.Id == other.Id ? ours.Squads[0].Id : expected.Id, artifact.Bearer));
        }
    }

    /// <summary>The tower brings the first one, so that comes before anybody casts. Whoever has it and nobody who casts calls somebody at once.</summary>
    [Fact]
    public void The_computer_calls_somebody_who_casts_once_a_building_lends_mana()
    {
        foreach (bool hasTower in (bool[])[true, false])
        {
            Campaign campaign = Start([new SquadSpec("base:captain"), new SquadSpec("base:heavy-infantry")]);
            campaign.State.Players[0].Gold = 5000;
            if (hasTower)
            {
                campaign.State.Sites[0].Buildings.Add(Tower);
            }

            SquadRecruited[] recruited = [.. CampaignAi.PlayTurn(campaign).OfType<SquadRecruited>()];
            Assert.NotEmpty(recruited);
            Assert.Equal(hasTower, Content.Units[recruited[0].Unit].Mana > 0);
            Assert.InRange(recruited.Count(squad => Content.Units[squad.Unit].Mana > 0), hasTower ? 1 : 0, recruited.Length);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_computer_builds_libraries_only_for_somebody_who_casts(bool hasCaster)
    {
        // Without mages in the world nobody could come and cast after all.
        OpponentRules opponent = Content.Rules.Opponent with { BuildingOdds = FixedMath.Whole };
        FrozenDictionary<string, UnitDef> units = Content.Units.Where(unit => hasCaster || unit.Value.Mana == 0).ToFrozenDictionary();
        SquadSpec[] squads = [new SquadSpec("base:captain"), .. hasCaster ? [new SquadSpec("base:mage")] : Array.Empty<SquadSpec>(), .. Enumerable.Repeat(new SquadSpec("base:heavy-infantry"), 9)];
        Campaign campaign = Start(squads, Content with { Units = units, Rules = Content.Rules with { Opponent = opponent } });
        campaign.State.Armies.Where(army => army.Owner == 1).SelectMany(army => army.Squads).ToList().ForEach(squad => squad.Level = 60);
        List<string> built = [];
        for (int step = 0; step < 100 && campaign.State.Turn <= 30 && campaign.State.Winner is null; step++)
        {
            if (campaign.State.ActivePlayer == 1)
            {
                campaign.Execute(new EndTurn());
                continue;
            }

            campaign.State.Players[0].Gold = 10_000;
            built.AddRange(CampaignAi.PlayTurn(campaign).OfType<BuildingBegan>().Select(began => began.Building).OfType<string>());
        }

        Assert.NotEmpty(built);
        Assert.Equal(hasCaster, built.Exists(building => Content.Spells.Values.Any(spell => spell.Building == building)));
    }

    private Campaign Load(Campaign campaign)
    {
        string file = Path.Combine(_folder, "game.save.json");
        SaveFile.Write(file, CampaignTests.Map(), campaign.State);
        return SaveFile.Load(file, Content).Campaign;
    }

    /// <summary>The first player owns two towns and a village, and the second one is far away.</summary>
    private static Campaign Start(SquadSpec[] squads, GameContent? content = null)
    {
        MapFile map = CampaignTests.Duel(squads, [new SquadSpec("base:warlord")], distance: 24) with
        {
            Sites =
            [
                new MapSite("first", "base:capital", "First town", 4, 12, 0, []),
                new MapSite("second", "base:capital", "Second town", 16, 12, 0, []),
                new MapSite("village", "base:village", "Village", 6, 4, 0, []),
            ],
        };
        Campaign campaign = map.StartCampaign(content ?? Content, seed: 1, humanStart: 0);
        campaign.State.Sites.ForEach(site => site.Owner = 0);
        return campaign;
    }
}
