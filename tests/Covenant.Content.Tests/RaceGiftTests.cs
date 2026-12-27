using System.Collections.Frozen;
using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>
/// Races that carry the elements of their faith in them, and races that learn at their own pace. The rules are in
/// docs/design/factions.md. How much damage an element does in the end is in MagicTests, because it is the same as that of
/// enchanted weapons.
/// </summary>
public sealed class RaceGiftTests : IDisposable
{
    private const string Light = "base:light-infantry";
    private const string Heavy = "base:heavy-infantry";
    private const string Riders = "base:heavy-cavalry";
    private const string Captain = "base:captain";
    private const string Air = "base:air";
    private const string Earth = "base:earth";
    private const string Both = "base:air-earth";
    private const string Stilt = MarshPack.Stiltfolk;
    private const string Bell = MarshPack.Bellfolk;
    private const string Learning = "\"learning\": 8000";
    private const string Gift = "\"gift\": { \"attack\": 400, \"worth\": 300 }";

    private static readonly GameContent Base = ContentLoader.Load(Folders.BaseContent);
    private static readonly GridPoint Camp = new(8, 4);

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-tests-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>Each element of the faith once, and that of a pure faith twice. Every + of what is enchanted comes on top.</summary>
    [Theory]
    [InlineData(Both, 0, "base:air=400 base:earth=400")]
    [InlineData(Air, 0, "base:air=800")]
    [InlineData(Both, 3, "base:air=2200 base:earth=2200")]
    [InlineData(Air, 3, "base:air=4400")]
    [InlineData(Air, 1, "base:air=2000")]
    public void They_strike_with_the_elements_of_whom_they_fight_for(string faith, int steps, string expected)
    {
        GameContent content = Marsh();
        FactionDef people = Of(faith, Bell);
        Kit? kit = steps == 0 ? null : new Kit(0, Blessing: steps);
        Assert.Equal((600, 300, 300), (content.Rules.Equipment.Blessing!.Weapon!.Change.Blows, content.Rules.Equipment.Blessing.Bow!.Change.Shots, content.Rules.Equipment.Blessing.Arrows!.Change.Shots));
        Assert.All(Types.Select(type => content.Units[$"{Bell}-{Name(type)}"]), unit =>
        {
            Assert.Equal(expected, Told(content.MagicOf(people, unit, kit)));

            // What is in their body is in their shots as well, and so is what is in their bows.
            Assert.Equal(GameContent.Uses(unit, GearKind.Bow) ? expected : Told(content.MagicOf(people, unit, null)), Told(content.MagicOf(people, unit, kit)?.Shots));
        });

        // Better work is no magic, and whoever serves nobody has no faith, whatever they carry.
        UnitDef light = content.Units[$"{Bell}-light-infantry"];
        Assert.Equal(steps == 0, expected == Told(content.MagicOf(people, light, new Kit(3))));
        Assert.Null(content.MagicOf(null, light, kit));

        // It is in their body and not in the weapons, so nobody else has it who fights beside them. Those only have what they carry.
        Assert.All((string[])[Captain, "base:wolf"], unit => Assert.Null(content.MagicOf(people, content.Units[unit], kit)));
        Assert.Equal((600 * steps * 2, steps > 0), (content.MagicOf(people, content.Units[Light], kit)?.Blows.Values.Sum() ?? 0, content.MagicOf(people, content.Units[Light], kit) is not null));
    }

    /// <summary>Every version of every type, also one that does not know what sets it apart, and nobody else.</summary>
    [Fact]
    public void All_troops_of_the_race_have_it_and_the_open_set_has_none_of_it()
    {
        GameContent content = Marsh();
        Assert.All(content.Units.Values, unit => Assert.Equal(unit.Race == Bell ? new GiftDef(400, 300) : null, unit.Gift));
        Assert.All(content.Units.Values, unit => Assert.Equal(unit.Race == Stilt ? 8000 : FixedMath.Whole, unit.Learning));
        Assert.Equal(Types.Count(), content.Units.Values.Count(unit => unit.Race == Bell));
        Assert.Contains(content.Units.Values, unit => unit is { Race: Stilt, Form: "low" });
        RaceDef plain = content.Races[Bell] with { Traits = null };
        Assert.Equal(new GiftDef(400, 300), plain.VersionOf(content.Units[Light]).Gift);

        foreach (FactionDef people in Base.Factions.Values)
        {
            Assert.All(Base.Units.Values, unit => Assert.Null(Base.MagicOf(people, unit, null)));
            Assert.All(Base.Units.Values, unit => Assert.Equal(unit.Arms is null ? 0 : 2400, Base.MagicOf(people, unit, new Kit(1, Blessing: 2))?.Blows.Values.Sum() ?? 0));
        }

        Assert.All(Base.Races.Values, race => Assert.Equal((null, FixedMath.Whole), (race.Gift, race.Learning)));
    }

    /// <summary>
    /// On the way from the map into a battle nothing of it gets lost. A squad that joins somebody else strikes with the elements of
    /// that one, and guards of the same people whom nobody leads have none.
    /// </summary>
    [Fact]
    public void In_a_battle_everybody_has_the_faith_that_they_fight_for()
    {
        GameContent content = Marsh();
        MapFile map = CampaignTests.Map(new MapSite("lair", "base:cursed-keep", "Lair", 8, 4, 100, [new SquadSpec($"{Bell}-heavy-infantry"), new SquadSpec("base:wolf")]));
        Campaign campaign = (map with { Starts = [new MapStart(Of(Both, "base:human", "base:human", Bell), 4, 4, [new SquadSpec($"{Bell}-archer"), new SquadSpec(Light)]), map.Starts[1]] }).StartCampaign(content, 1, humanStart: 0);
        Army army = campaign.State.Armies[0];
        army.Squads[1].Kit = new Kit(0, Blessing: 1);
        Assert.Equal([800, 1200, 0, 0], AgainstAWolf());
        army.Squads[0].Kit = new Kit(0, Blessing: 3);
        Assert.Equal([4400, 1200, 0, 0], AgainstAWolf());

        // Air and Earth are opposites, so whoever has both in their faith resists neither. Enchanted armour spares a part of it.
        Battle battle = campaign.EncounterAt(Camp, army.Squads, army.Owner).Begin(seed: 1, number: 0);
        Assert.Equal(3740, battle.Squads[0].MagicAgainst(battle.Squads[1], shoots: false));

        int[] AgainstAWolf()
        {
            Battle fight = campaign.EncounterAt(Camp, army.Squads, army.Owner).Begin(seed: 1, number: 0);
            BattleSquad wolf = fight.Squads.Single(squad => squad.Unit.Id == "base:wolf");
            return [.. ((string[])[$"{Bell}-archer", Light, $"{Bell}-heavy-infantry", "base:wolf"]).Select(unit => fight.Squads.Single(squad => squad.Unit.Id == unit).MagicAgainst(wolf, shoots: false))];
        }
    }

    /// <summary>A town keeps its people when somebody else takes it, but whoever joins there fights for the new ruler.</summary>
    [Fact]
    public void Recruits_of_a_captured_town_strike_with_the_elements_of_their_new_ruler()
    {
        GameContent content = Marsh();
        MapFile map = CampaignTests.Map(new MapSite("town", "base:town", "Town", 28, 24, 0, []), new MapSite("home", "base:town", "Home", 4, 16, 0, []));
        Campaign campaign = (map with
        {
            Starts = [new MapStart(Of(Both, "base:human"), 4, 4, [new SquadSpec(Light)]), new MapStart(Of("base:earth-fire", Bell), 28, 28, [new SquadSpec("base:goblin")])],
        }).StartCampaign(content, seed: 1, humanStart: null);
        Site town = campaign.State.Sites[0];
        Assert.Equal(Bell, town.People!.Races[0]);
        town.Owner = 0;
        campaign.GiveGold(0, 10_000);
        Assert.True(campaign.Execute(new RecruitSquad(town.Id, $"{Bell}-light-infantry")).IsDone);
        Army joined = campaign.State.Armies.Single(army => army.Squads.Exists(squad => squad.Unit == $"{Bell}-light-infantry"));
        Assert.Equal((0, "base:earth-fire"), (joined.Owner, joined.Squads[0].Faith));
        Assert.Equal("base:air=400 base:earth=400", Told(campaign.EncounterAt(campaign.State.Armies.Single(army => army.Owner == 1).Position, joined.Squads, joined.Owner).Attackers[0].Magic));
    }

    /// <summary>What rides somebody down is the weight of the horse. The blows after that have the elements in them.</summary>
    [Fact]
    public void A_charge_does_no_damage_of_an_element()
    {
        GameContent content = Marsh();
        UnitDef riders = content.Units[$"{Bell}-heavy-cavalry"];
        (int impact, int blow) = FirstHits(new Dictionary<string, int> { [Air] = 2000, [Earth] = 2000 });
        (int same, int less) = FirstHits(null);
        Assert.Equal(same, impact);
        Assert.InRange(blow, (less * 14 / 10) - 2, (less * 14 / 10) + 2);

        // Nobody has a different first blow because the charge went another way: until then both battles are the same.
        (int, int) FirstHits(IReadOnlyDictionary<string, int>? magic)
        {
            Battle battle = new(content.Rules, ArenaFactory.Create(new Rng(5), squads: 1), [Duels.Setups([riders])[0] with { Magic = magic is null ? null : new StrikingMagic(magic, magic) }], Duels.Setups([content.Units[Heavy] with { Health = 100_000 }]), new Rng(5));
            Assert.True(battle.Give(new BattleCommand(Battle.Attacker, 0, SquadOrder.AttackSquad(1))));
            int[] ours = [.. battle.Squads[0].Figures.Select(figure => figure.Id)];
            int? charged = null;
            while (!battle.IsOver)
            {
                foreach (FigureHit hit in battle.Step().OfType<FigureHit>().Where(hit => ours.Contains(hit.ByFigure)))
                {
                    if (hit.Kind == HitKind.Impact)
                    {
                        charged ??= hit.Damage;
                    }
                    else if (hit.Kind == HitKind.Blow && charged is { } first)
                    {
                        return (first, hit.Damage);
                    }
                }
            }

            throw new InvalidOperationException("Nobody was ridden down.");
        }
    }

    /// <summary>
    /// The number on the map tells who should win, and prices say nothing about the gift. Whoever has no faith gains nothing, so guards
    /// of nobody are as strong as they cost. Whoever plays a battle ahead sees it as well.
    /// </summary>
    [Fact]
    public void The_strength_on_the_map_and_the_forecast_know_it()
    {
        (int strength, int worth, int guards, int guardsWorth, int won, ulong hash) = OnTheMap(400);
        (int plain, _, int plainGuards, _, int less, ulong other) = OnTheMap(0);
        Assert.Equal((worth, guardsWorth, guardsWorth), (plain, guards, plainGuards));
        Assert.InRange(strength - worth - FixedMath.ApplyBasisPoints(worth, 300), -1, 1);
        Assert.NotEqual(other, hash);

        // As much of it as a race can have, so that nobody needs a thousand battles to see it.
        (_, _, _, _, int most, _) = OnTheMap(2000);
        Assert.True(most > less + 20, $"with as much of it as there can be they win {most} of 100 battles, and without it {less}");
        Assert.InRange(won, less, most);

        (int Strength, int Worth, int Guards, int GuardsWorth, int Won, ulong Hash) OnTheMap(int attack)
        {
            GameContent content = Marsh(MarshPack.Bellfounders.Replace(Gift, attack == 0 ? "\"learning\": 10000" : Gift.Replace("400", $"{attack}", StringComparison.Ordinal), StringComparison.Ordinal));
            MapFile map = CampaignTests.Map(new MapSite("lair", "base:cursed-keep", "Lair", 8, 4, 100, [new SquadSpec($"{Bell}-heavy-infantry"), new SquadSpec($"{Bell}-light-infantry")]));
            SquadSpec[] ours = [new SquadSpec($"{Bell}-heavy-infantry"), new SquadSpec($"{Bell}-light-infantry")];
            Campaign campaign = (map with { Starts = [new MapStart(Of(Both, Bell), 4, 4, ours), map.Starts[1]] }).StartCampaign(content, 1, humanStart: 0);
            Army army = campaign.State.Armies[0];
            Site lair = campaign.State.Sites[0];
            Encounter encounter = campaign.EncounterAt(Camp, army.Squads, army.Owner);

            // Nobody has a secret about it: the other player counts as much, and a band that serves nobody is like guards.
            Assert.Equal(campaign.StrengthOf(army.Squads), army.Squads.Sum(squad => campaign.StrengthOf([squad])));
            campaign.State.Armies.Add(new Army { Id = 900, Owner = Player.Nobody, Position = new GridPoint(20, 20), Squads = [Squad.Fresh(content, 901, $"{Bell}-heavy-infantry", level: 1)] });
            Assert.Equal(campaign.WorthLeftOf(campaign.State.Armies[^1].Squads), campaign.StrengthOf(campaign.State.Armies[^1].Squads));

            // So are people who defend their home while it belongs to nobody. Whoever rules there later gives them their faith.
            Site home = new() { Id = "home", Place = "base:town", Name = "Home", Position = new GridPoint(20, 4), Guards = [], Home = [Squad.Fresh(content, 902, $"{Bell}-light-infantry", level: 1)] };
            campaign.State.Sites.Add(home);
            Assert.Equal(campaign.WorthLeftOf(home.Home), campaign.StrengthOf(home.Home));
            home.Owner = 0;
            Assert.Equal(attack > 0, campaign.StrengthOf(home.Home) > campaign.WorthLeftOf(home.Home));
            return (campaign.StrengthOf(army.Squads), campaign.WorthLeftOf(army.Squads), campaign.StrengthOf(lair.Guards), campaign.WorthLeftOf(lair.Guards),
                encounter.Foresee(Battle.Attacker, lord: null, seed: 1, battles: 100).Won, encounter.Hash());
        }
    }

    /// <summary>
    /// Captains also mind enemies whom they saw this turn and no longer see. These are not in what the player knows about the map now,
    /// but a band that serves nobody has no faith there either.
    /// </summary>
    [Fact]
    public void Whoever_is_out_of_sight_is_as_strong_as_before()
    {
        GameContent content = Marsh();
        MapFile map = CampaignTests.Duel([new SquadSpec($"{Bell}-light-infantry")], [new SquadSpec("base:goblin")], distance: 4);
        Campaign campaign = (map with { Starts = [map.Starts[0] with { Faction = Of(Both, Bell) }, map.Starts[1]] }).StartCampaign(content, 1, humanStart: 0);
        List<Squad> squads = [Squad.Fresh(content, 901, $"{Bell}-heavy-infantry", level: 1), Squad.Fresh(content, 902, $"{Bell}-light-infantry", level: 3)];
        GridPoint away = new(20, 20);
        Army band = new() { Id = 900, Owner = Player.Nobody, Position = away, Squads = squads };
        Army army = new() { Id = 900, Owner = 0, Position = away, Squads = squads };
        int worth = campaign.WorthLeftOf(squads);
        Assert.Equal(worth, campaign.StrengthWhenRested(band));
        Assert.InRange(campaign.StrengthWhenRested(army) - worth - FixedMath.ApplyBasisPoints(worth, 300), -1, 1);

        // It is the same number as soon as they are seen again.
        campaign.State.Armies.Add(band);
        Assert.Equal((worth, worth), (campaign.StrengthWhenRested(band), campaign.StrengthOf(squads)));
    }

    /// <summary>
    /// A people of three races, of whom one learns more slowly: 64, 80, 100 and 125 of 100. What the slow ones miss goes to nobody, so
    /// everybody else gets to the letter what they get beside people who learn as usual. The battle is the same one.
    /// </summary>
    [Fact]
    public void Each_race_learns_at_its_own_pace_and_nobody_gets_what_it_misses()
    {
        (int each, Dictionary<string, int> learned) = Fight(Learning);
        (int same, Dictionary<string, int> usual) = Fight("\"learning\": 10000");
        Assert.Equal(each, same);
        Assert.True(each >= 100, $"with {each} experience each nobody sees a difference");
        Assert.Equal(
            [
                (Captain, Share(12500)), ("base:mage", Share(10000)), (Light, Share(8000)), ("base:ogre", Share(8000)),
                ($"{Stilt}-archer", Share(6400)), ($"{Stilt}-light-infantry-low", Share(6400)),
            ],
            learned.OrderByDescending(squad => squad.Value).ThenBy(squad => squad.Key, StringComparer.Ordinal).Select(squad => (squad.Key, squad.Value)));
        Assert.All(learned, squad => Assert.Equal(squad.Key.StartsWith(Stilt, StringComparison.Ordinal) ? Share(8000) : squad.Value, usual[squad.Key]));

        int Share(int share) => FixedMath.ApplyBasisPoints(each, share);

        (int Each, Dictionary<string, int> Learned) Fight(string learning)
        {
            GameContent content = Marsh(MarshPack.Stilters.Replace(Learning, learning, StringComparison.Ordinal));
            FactionDef people = Of(Earth, "base:human", "base:elf", Stilt);
            string[] units = [Captain, "base:mage", Light, "base:ogre", $"{Stilt}-archer", $"{Stilt}-light-infantry-low"];
            MapFile map = CampaignTests.Duel([.. units.Select(unit => new SquadSpec(unit, Level: 10))], [.. Enumerable.Repeat(new SquadSpec("base:ogre"), 3)], distance: 6);
            Campaign campaign = (map with { Starts = [map.Starts[0] with { Faction = people }, map.Starts[1]] }).StartCampaign(content, 1, humanStart: 0);
            campaign.State.Armies[1].HasFled = true;
            Army army = campaign.State.Armies[0];
            Dictionary<int, string> all = army.Squads.ToDictionary(squad => squad.Id, squad => squad.Unit);
            Assert.Equal(units[0], all[campaign.State.Players[0].Lord!.Value]);
            Assert.True(campaign.Execute(new MoveArmy(army.Id, campaign.State.Armies[1].Position)).IsDone);
            BattleResolved resolved = campaign.Execute(new FightAutomatically()).Events.OfType<BattleResolved>().Single();
            Assert.Equal((BattleOutcome.AttackerWins, all.Count), (resolved.Outcome, army.Squads.Count));
            Assert.All(army.Squads, squad => Assert.Equal(resolved.Learned[squad.Id], squad.Experience - Combat.ExperienceFor(content.Rules, 10)));
            return (resolved.AttackerExperience, resolved.Learned.Where(squad => all.ContainsKey(squad.Key)).ToDictionary(squad => all[squad.Key], squad => squad.Value));
        }
    }

    /// <summary>A pack can get these numbers or lose them while somebody plays. The save opens, and from then on everybody has the new ones.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_running_game_goes_on_with_other_numbers(bool isNew)
    {
        GameContent with = Marsh();
        GameContent without = Marsh(MarshPack.Bellfounders.Replace(Gift, "\"learning\": 5000", StringComparison.Ordinal));
        (GameContent before, GameContent after) = isNew ? (without, with) : (with, without);
        MapFile map = CampaignTests.Duel([new SquadSpec($"{Bell}-light-infantry")], [new SquadSpec("base:goblin")], distance: 4);
        map = map with { Starts = [map.Starts[0] with { Faction = Of(Air, Bell) }, map.Starts[1]] };
        string file = Path.Combine(_folder, "bells.save.json");
        Campaign begun = map.StartCampaign(before, 1, humanStart: 0);
        SaveFile.Write(file, map, begun.State);
        Assert.DoesNotContain("gift", File.ReadAllText(file), StringComparison.OrdinalIgnoreCase);
        Campaign loaded = SaveFile.Load(file, after).Campaign;
        Assert.Equal((isNew ? string.Empty : "base:air=800", isNew ? "base:air=800" : string.Empty), (MagicIn(begun), MagicIn(loaded)));
        Assert.Equal((isNew ? 5000 : 10000, isNew ? 10000 : 5000), (ShareIn(begun), ShareIn(loaded)));

        static string MagicIn(Campaign campaign) => Told(campaign.EncounterAt(Camp, campaign.State.Armies[0].Squads, 0).Attackers[0].Magic);

        static int ShareIn(Campaign campaign) => campaign.ExperienceShareOf(0, campaign.State.Armies[0].Squads[0]);
    }

    /// <summary>
    /// Reports let squads fight who serve nobody. They strike with an element that nobody there resists, once for each of the two that
    /// a faith has, or a race would seem weaker than it is. Whoever measures a whole people has their faith.
    /// </summary>
    [Fact]
    public void Reports_see_it()
    {
        GameContent content = Marsh();
        UnitDef bell = content.Units[$"{Bell}-light-infantry"];
        RaceDef without = content.Races[Bell] with { Gift = null };
        UnitDef plain = without.VersionOf(content.Units[Light]);
        SquadSetup setup = Assert.Single(Duels.Setups([bell]));
        Assert.Equal((800, 800), (setup.Magic!.Blows.Single().Value, setup.Magic.Shots.Single().Value));
        Assert.DoesNotContain(setup.Magic.Blows.Keys.Single(), content.Elements.Keys);
        Assert.Null(Duels.Setups([plain])[0].Magic);

        // The estimate grows like the root of the damage, as far as whole numbers go: 8% more damage are 4%. Somebody who charges
        // gains less, because the charge has nothing of it.
        Assert.InRange(PointValue.Of(content.Rules, bell) * 10_000L / PointValue.Of(content.Rules, plain), 10_300, 10_500);
        UnitDef rider = content.Units[$"{Bell}-heavy-cavalry"];
        Assert.InRange(PointValue.Of(content.Rules, rider) * 10_000L / PointValue.Of(content.Rules, without.VersionOf(content.Units[Riders])), 10_050, 10_380);

        UnitDef[] troops = [.. Types];
        int edge = Appraiser.EdgeOfTenPercent(content.Rules, troops, 40, seed: 1);
        Assert.InRange(LeadOf(new GiftDef(2000, 0)) - LeadOf(null), 700, 3500);

        int LeadOf(GiftDef? gift)
        {
            RaceDef changed = without with { Gift = gift };
            GameContent other = content with
            {
                Races = content.Races.Values.ToFrozenDictionary(race => race.Id, race => race.Id == Bell ? changed : race, StringComparer.Ordinal),
                Units = content.Units.Values.ToFrozenDictionary(unit => unit.Id, unit => unit.Race == Bell ? changed.VersionOf(content.Units[unit.Type!]) : unit, StringComparer.Ordinal),
            };
            return Appraiser.LeadOf(other, Of(Both, Bell), troops, 40, edge, seed: 1);
        }
    }

    [Theory]
    [InlineData("\"gift\": { \"attack\": 2001, \"worth\": 300 }", "marsh:bellfolk: gift.attack is 2001, outside 0 to 2000.")]
    [InlineData("\"gift\": { \"attack\": -1, \"worth\": 300 }", "marsh:bellfolk: gift.attack is -1, outside 0 to 2000.")]
    [InlineData("\"gift\": { \"attack\": 400, \"worth\": 5001 }", "marsh:bellfolk: gift.worth is 5001, outside 0 to 5000.")]
    [InlineData("\"gift\": { \"attack\": 400, \"worth\": -1 }", "marsh:bellfolk: gift.worth is -1, outside 0 to 5000.")]
    [InlineData("\"learning\": 4999", "marsh:bellfolk: learning is 4999, outside 5000 to 10000.")]
    [InlineData("\"learning\": 10001", "marsh:bellfolk: learning is 10001, outside 5000 to 10000.")]
    [InlineData("\"gift\": { \"attack\": 400 }", "worth")]
    [InlineData("\"gift\": { \"attack\": 400, \"worth\": 300, \"element\": \"base:fire\" }", "element")]
    [InlineData("\"gift\": 400", "gift")]
    [InlineData("\"learning\": \"slow\"", "learning")]
    [InlineData("\"gift\": { \"attack\": 2000, \"worth\": 5000 }, \"learning\": 5000", null)]
    [InlineData("\"gift\": { \"attack\": 0, \"worth\": 0 }, \"learning\": 10000", null)]
    [InlineData("\"gift\": null", null)]
    public void Mistakes_are_named(string own, string? expected)
    {
        Assert.Contains(Gift, MarshPack.Bellfounders, StringComparison.Ordinal);
        string bellfounders = MarshPack.Bellfounders.Replace(Gift, own, StringComparison.Ordinal);
        if (expected is null)
        {
            Assert.NotNull(Marsh(bellfounders));
            return;
        }

        Assert.Contains(expected, Assert.Throws<ContentException>(() => Marsh(bellfounders)).Message, StringComparison.Ordinal);
    }

    /// <summary>A race that is like another one keeps both, changes a part of them or does without.</summary>
    [Theory]
    [InlineData("", 400, 300, 7000)]
    [InlineData(""", "gift": { "attack": 200 }, "learning": 9000""", 200, 300, 9000)]
    [InlineData(""", "gift": null, "learning": null""", 0, 0, 10000)]
    public void A_race_like_another_one_has_both_too(string own, int attack, int worth, int learning)
    {
        string model = MarshPack.Bellfounders.Replace(Gift, $"{Gift}, \"learning\": 7000", StringComparison.Ordinal);
        GameContent content = MarshPack.Load(_folder, $$"""{{model}}, { "id": "marsh:lampfolk", "like": "marsh:bellfolk", "name": "Lamplighter"{{own}} }""", cultures: MarshPack.Cultures);
        UnitDef light = content.Units["marsh:lampfolk-light-infantry"];
        Assert.Equal((attack, worth, learning), (light.Gift?.Attack ?? 0, light.Gift?.Worth ?? 0, light.Learning));
        Assert.Equal((new GiftDef(400, 300), 7000), (content.Units[$"{Bell}-light-infantry"].Gift, content.Races[Bell].Learning));
    }

    /// <summary>Both belong to races. Whoever writes one in the record of a unit reads that it is no field there.</summary>
    [Theory]
    [InlineData("\"gift\": { \"attack\": 400, \"worth\": 300 }", "'gift'")]
    [InlineData("\"learning\": 8000", "'learning'")]
    public void No_unit_has_it_in_its_own_record(string field, string named)
    {
        Directory.CreateDirectory(Path.Combine(_folder, "units"));
        File.WriteAllText(Path.Combine(_folder, "units", "marsh.json"), $$"""[{ "id": "marsh:heron", "like": "base:wolf", {{field}} }]""");
        Assert.Contains(named, Assert.Throws<ContentException>(() => Marsh()).Message, StringComparison.Ordinal);
    }

    private static string Told(StrikingMagic? magic) => Told(magic?.Blows);

    private static string Told(IReadOnlyDictionary<string, int>? magic) =>
        string.Join(' ', (magic ?? new Dictionary<string, int>()).OrderBy(entry => entry.Key, StringComparer.Ordinal).Select(entry => $"{entry.Key}={entry.Value}"));

    /// <summary>A people of one race, or of three picks, in a culture that has them.</summary>
    private static FactionDef Of(string faith, params string[] races) => Base.Factions["base:order"] with
    {
        Id = "test:people",
        Faith = faith,
        Culture = races.Contains(Stilt) ? MarshPack.Delta : MarshPack.Belltowers,
        Races = races.Length == 3 ? races : [races[0], races[0], races[0]],
    };

    private static string Name(UnitDef type) => type.Id[(type.Id.IndexOf(':', StringComparison.Ordinal) + 1)..];

    private static IEnumerable<UnitDef> Types => Base.Units.Values.Where(unit => unit is { Conventional: true, Race: "base:human" });

    /// <summary>The pack with all four peoples, or with another version of one of them.</summary>
    private GameContent Marsh(string? changed = null)
    {
        string[] races = [MarshPack.Reedlings, MarshPack.Mudlings, MarshPack.Stilters, MarshPack.Bellfounders];
        return MarshPack.Load(_folder, string.Join(", ", races.Select(race => changed is not null && Id(race) == Id(changed) ? changed : race)), cultures: MarshPack.Cultures);

        static string Id(string race) => race.Split('"')[3];
    }
}
