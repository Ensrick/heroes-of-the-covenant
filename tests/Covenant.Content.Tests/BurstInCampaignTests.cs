using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>Those of tests/packs/marsh who throw at crowds in a whole game: workshops, saves, forecasts, and champions on both sides.</summary>
public sealed class BurstInCampaignTests : IDisposable
{
    private const string KettleOgre = "marsh:kettle-ogre";
    private const string PotThrower = "marsh:pot-thrower";
    private const string Skirmisher = "base:skirmisher";

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent, Folders.Throwers);

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-bursts-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>All that the captains of a town can do for them is better weapons and armour, and they only pay for those.</summary>
    [Fact]
    public void Workshops_make_nothing_for_shots_of_an_element()
    {
        Campaign campaign = InATown(PotThrower, Skirmisher, KettleOgre);
        Site home = campaign.State.Sites[0];
        (Squad pots, Squad javelins, Squad ogre) = (SquadOf(campaign, PotThrower), SquadOf(campaign, Skirmisher), SquadOf(campaign, KettleOgre));
        home.Buildings.AddRange(Workshops.Of(3, GearKinds.Bow | GearKinds.Arrows));
        Assert.Equal("refusal.not-for-them", campaign.SmithOfferFor(pots, home).Refusal);
        Assert.Null(campaign.SmithOfferFor(javelins, home).Refusal);

        home.Buildings.AddRange(Workshops.Of(3, GearKinds.Weapon | GearKinds.Armour));
        KitOffer offer = campaign.SmithOfferFor(pots, home);
        Assert.Equal((3 * Workshops.StepFor(Content, PotThrower, GearKinds.Weapon | GearKinds.Armour), null), (offer.Price, offer.Refusal));
        Assert.Equal("refusal.takes-no-gear", campaign.SmithOfferFor(ogre, home).Refusal);

        BattleSquad[] before = [Fighting(campaign, pots), Fighting(campaign, javelins)];
        Assert.True(campaign.Execute(new ForgeKit(home.Id, pots.Id)).IsDone);
        Assert.True(campaign.Execute(new ForgeKit(home.Id, javelins.Id)).IsDone);
        Assert.Equal([(GearKind.Weapon, 3), (GearKind.Armour, 3)], GameContent.NumbersOf(Content.Units[PotThrower], pots.Kit));
        BattleSquad[] after = [Fighting(campaign, pots), Fighting(campaign, javelins)];
        Assert.All(before.Zip(after), one => Assert.True(one.Second.MeleeAttack > one.First.MeleeAttack && one.Second.Armour > one.First.Armour));
        Assert.Equal(ShotsOf(before[0]), ShotsOf(after[0]));
        Assert.All(ShotsOf(before[1]).Zip(ShotsOf(after[1])), one => Assert.True(one.Second > one.First));

        static int[] ShotsOf(BattleSquad squad) => [squad.RangedAttack, squad.Range, squad.Accuracy, squad.Figures[0].ShotsLeft];
    }

    /// <summary>Everything that a pot does, who falls from it, and what the captains expect before.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void A_battle_that_waits_in_a_save_goes_as_it_would_have(int seed)
    {
        MapFile map = CampaignTests.Duel(
            [new("base:captain", 3), new("base:mage"), new(KettleOgre), new(PotThrower), new("base:light-infantry")],
            [new("base:warlord", 3), new("base:mage"), new("base:rogue"), new(PotThrower), new("base:goblin"), new("base:goblin")], distance: 2);
        Campaign campaign = map.StartCampaign(Content, (ulong)seed, humanStart: 0);
        (Army ours, Army theirs) = (campaign.State.Armies[0], campaign.State.Armies[1]);
        SquadOf(campaign, PotThrower).Kit = new Kit(1, Armour: 2);
        Assert.True(campaign.Execute(new MoveArmy(ours.Id, theirs.Position)).IsDone);
        Assert.NotNull(campaign.State.Pending);

        string file = Path.Combine(_folder, "waiting.save.json");
        SaveFile.Write(file, map, campaign.State);
        Campaign loaded = SaveFile.Load(file, Content).Campaign;
        Assert.Equal(Expected(campaign), Expected(loaded));

        List<BattleEvent> events = PlayOut(campaign);
        Assert.Equal(events, PlayOut(loaded));
        Assert.Contains(events, happened => happened is ShotBurst);
        Assert.Contains(events, happened => happened is FigureHit { Kind: HitKind.Burst });
        Assert.Contains(events, happened => happened is SquadFell);
        Assert.Contains(events, happened => happened is AbilityUsed);
        Assert.Equal(campaign.State.Hash(), loaded.State.Hash());

        static Forecast Expected(Campaign campaign)
        {
            PlayerView view = campaign.ViewOf(0);
            PendingBattle battle = view.State.Pending!;
            return view.EncounterAt(battle.Target, view.State.Armies.Single(army => army.Id == battle.AttackingArmy).Squads, 0).Foresee(Battle.Attacker, view.State.Players[0].Lord, view.State.Seed, 3);
        }

        static List<BattleEvent> PlayOut(Campaign campaign)
        {
            List<BattleEvent> events = [];
            Battle battle = campaign.CreatePendingBattle();
            BattleAi.PlayOut(battle, events.Add);
            campaign.FinishPendingBattle(battle);
            return events;
        }
    }

    /// <summary>The formula for prices counts whom a burst hits, and the strength of an army what a champion can do. Neither counts the other, so a champion who throws pots is not paid twice.</summary>
    [Fact]
    public void Bursts_and_abilities_count_once_each()
    {
        const string Captain = "base:captain";
        GameRules rules = Content.Rules;
        UnitDef hero = Content.Units[Captain] with { Ranged = Content.Units[KettleOgre].Ranged };
        GameRules noBursts = rules with { Pricing = rules.Pricing with { Burst = 0 } };
        GameRules noAbilities = rules with { Pricing = rules.Pricing with { Abilities = 0 } };
        Assert.True(PointValue.Of(rules, hero) > PointValue.Of(noBursts, hero));
        Assert.Equal(PointValue.Of(rules, hero), PointValue.Of(noAbilities, hero));
        Assert.True(StrengthWith(rules) > StrengthWith(noAbilities));
        Assert.Equal(StrengthWith(rules), StrengthWith(noBursts));

        static int StrengthWith(GameRules rules)
        {
            Campaign campaign = CampaignTests.Duel([new(Captain, 3), new(KettleOgre)], [new(Captain)], distance: 2).StartCampaign(Content with { Rules = rules }, seed: 1, humanStart: 0);
            return campaign.StrengthOf(campaign.State.Armies[0].Squads);
        }
    }

    /// <summary>The captains play a battle ahead with all that is in it. So they expect less of pots against somebody whom a mage wards.</summary>
    [Fact]
    public void Captains_expect_less_of_pots_where_a_mage_wards()
    {
        const int Battles = 30;
        AbilityDef ward = Content.Abilities.Values.Single(ability => ability.Spared > 0);
        (Forecast open, Forecast warded) = (Foresee(null), Foresee([ward]));
        Assert.True(warded.Won < open.Won / 2, $"{warded.Won} of {Battles} battles won against a ward, and {open.Won} without it");

        static Forecast Foresee(IReadOnlyList<AbilityDef>? abilities)
        {
            UnitDef pots = Content.Units[PotThrower];
            UnitDef light = Content.Units["base:light-infantry"];
            SquadSetup mage = Duels.Setups([Content.Units["base:mage"]])[0] with { Mana = 0, Spells = null, Abilities = abilities };
            return new Encounter(Content.Rules, Duels.Setups([pots, pots, pots, light]), [mage with { SquadId = 100 }, .. Duels.Setups([.. Enumerable.Repeat(light, 5)]).Select(squad => squad with { SquadId = squad.SquadId + 101 })])
                .Foresee(Battle.Attacker, lord: null, seed: 1, Battles);
        }
    }

    private static BattleSquad Fighting(Campaign campaign, Squad squad) =>
        campaign.EncounterAt(campaign.State.Armies[1].Position, [squad], 0).Begin(seed: 1, number: 0).Squads.Single(one => one.SquadId == squad.Id);

    private static Squad SquadOf(Campaign campaign, string unit) => campaign.State.Armies[0].Squads.First(squad => squad.Unit == unit);

    /// <summary>An army of these stands at its capital with gold for everything.</summary>
    private static Campaign InATown(params string[] units)
    {
        MapFile map = CampaignTests.Map(new MapSite("home", "base:capital", "Home", 4, 4, 0, []), new MapSite("away", "base:capital", "Away", 28, 28, 0, []));
        map = map with { Starts = [map.Starts[0] with { Squads = [.. units.Select(unit => new SquadSpec(unit))] }, map.Starts[1]] };
        Campaign campaign = map.StartCampaign(Content, seed: 1, humanStart: 0);
        campaign.State.Players[0].Gold = 10_000;
        return campaign;
    }
}
