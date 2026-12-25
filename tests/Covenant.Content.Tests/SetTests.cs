using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>Better weapons and armour for whole squads: where they lie, who takes them, and what they are good for.</summary>
public sealed class SetTests : IDisposable
{
    private const string Captain = "base:captain";
    private const string Light = "base:light-infantry";
    private const string Heavy = "base:heavy-infantry";
    private const string Riders = "base:heavy-cavalry";
    private const string Archers = "base:archer";
    private const string Wolves = "base:wolf";
    private const string Woods = "base:wolf-den";
    private const string Cave = "base:troll-cave";
    private const string Keep = "base:cursed-keep";

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);

    /// <summary>Nobody is held captive, and every lair has a set. None is consecrated, see <see cref="ConsecrationTests"/> for those.</summary>
    private static readonly GameContent Always = With([.. Content.Rules.Equipment.Sets!.Select(sets => sets with { Odds = FixedMath.Whole })]);

    private static readonly GridPoint Lair = new(8, 4);
    private static readonly Kit Axes = new(1, WeaponShape.Axe, Grip.Shield);

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-tests-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>The more dangerous a lair is, the better is what lies there. There is none where somebody is held captive.</summary>
    [Fact]
    public void A_lair_has_a_set_as_often_and_as_good_as_the_rules_say()
    {
        const int games = 600;
        foreach (PlaceDef place in Content.Places.Values.Where(place => place.Kind == PlaceKind.Lair).GroupBy(place => place.Tier).Select(tier => tier.MinBy(place => place.Id, StringComparer.Ordinal)!))
        {
            SetDef rules = Content.Rules.Equipment.Sets!.Single(sets => sets.Tier == place.Tier);
            int captives = Content.Rules.Captives.SingleOrDefault(captives => captives.Tier == place.Tier)?.Odds ?? 0;
            int expected = (int)(games * (long)rules.Odds * (FixedMath.Whole - captives) / FixedMath.Whole / FixedMath.Whole);
            Kit[] found = [.. Enumerable.Range(1, games).Select(seed => Start(place.Id, Content, seed: (ulong)seed)).Select(campaign => campaign.SetOf(campaign.State.Sites[0])).OfType<Kit>()];
            Assert.InRange(found.Length, expected * 4 / 5, expected * 6 / 5);
            Assert.Equal(Enumerable.Range(rules.Least, rules.Most - rules.Least + 1), found.Select(set => set.Craft).Distinct().Order());
            Assert.Equal(Enum.GetValues<Grip>(), found.Select(set => set.Grip!.Value).Distinct().Order());
            Assert.Equal(5, found.Select(set => set.Weapon).Distinct().Count());
        }
    }

    /// <summary>A lair becomes more dangerous with time, and more creatures join, but what they guard stays the same. A save does not name it.</summary>
    [Fact]
    public void Neither_waiting_nor_loading_changes_what_lies_there()
    {
        Campaign campaign = Start(Cave, Always);

        // Nobody shall starve who has no town.
        campaign.State.Players[0].Gold = 10_000;
        Site lair = campaign.State.Sites[0];
        Kit set = campaign.SetOf(lair)!;
        int squads = lair.Guards.Count;
        while (campaign.State.Turn <= Content.Rules.Wild.TurnsPerLevel)
        {
            CampaignTests.PlayRound(campaign);
        }

        Assert.True(lair.Guards.Count > squads, "Nobody has joined the creatures.");
        Assert.Equal(set, campaign.SetOf(lair));
        Campaign loaded = Reload(campaign, Always);
        Assert.Equal(set, loaded.SetOf(loaded.State.Sites[0]));
        Assert.Equal(set, Assert.Single(FoundIn(Attack(loaded))).Set);
    }

    [Fact]
    public void Nothing_tells_that_there_is_a_set()
    {
        (Campaign with, Campaign without) = (Start(Keep, Always), Start(Keep, With([])));
        Assert.Equal(without.State.Hash(), with.State.Hash());
        Assert.NotEqual(with.SetOf(with.State.Sites[0]), with.ViewOf(0).State is { } known ? new Campaign(Always, with.Map, known).SetOf(known.Sites[0]) : null);
        Assert.Single(FoundIn(Attack(with)));
        Assert.Empty(FoundIn(Attack(without)));
    }

    [Fact]
    public void Nothing_lies_beside_an_artifact_or_a_captive_or_where_no_creatures_are()
    {
        Campaign campaign = Start(Keep, Always);
        Site lair = campaign.State.Sites[0];
        campaign.State.Artifacts.Add(new Artifact { Id = "base:war-banner", Site = "lair" });
        Assert.Null(campaign.SetOf(lair));

        campaign = Start(Keep, Always with { Rules = Always.Rules with { Captives = [.. Content.Rules.Captives.Select(captives => captives with { Odds = FixedMath.Whole })] } });
        Assert.NotNull(campaign.CaptiveOf(campaign.State.Sites[0]));
        Assert.Null(campaign.SetOf(campaign.State.Sites[0]));

        campaign = Start(Keep, Always);
        campaign.State.Sites[0].Guards.Clear();
        CommandResult result = campaign.Execute(new MoveArmy(campaign.State.Armies[0].Id, Lair));
        Assert.Contains(result.Events, happened => happened is SiteTaken);
        Assert.Empty(FoundIn(result));
    }

    /// <summary>Every step gives as much, for blows, shots and armour, whoever wears it.</summary>
    [Fact]
    public void They_wear_it_when_the_turn_ends_and_are_better_in_every_battle_from_then_on()
    {
        Campaign campaign = Start(Keep, Always, squads: [Captain, Riders]);
        Army army = campaign.State.Armies[0];
        SetFound found = Assert.Single(FoundIn(Attack(campaign)));
        Assert.Equal((0, "lair", army.Squads[1].Id, 3), (found.Player, found.Site, found.Squad, found.Set.Craft));
        Assert.Equal(new NewSet(found.Squad, found.Set), Assert.Single(campaign.State.Players[0].NewSets));
        Assert.All(army.Squads, squad => Assert.Null(squad.Kit));
        (BattleSquad before, int strength, int worth) = (InBattle(campaign, army, squad: 1), campaign.StrengthOf(army.Squads), campaign.WorthLeftOf(army.Squads));

        campaign.Execute(new EndTurn());
        Assert.Empty(campaign.State.Players[0].NewSets);
        Assert.Equal(new Kit(3), army.Squads[1].Kit);
        Assert.Null(army.Squads[0].Kit);
        BattleSquad after = InBattle(campaign, army, squad: 1);
        SquadChange step = Content.Rules.Equipment.EveryStep!;
        Assert.Equal(before.Armour + (3 * step.Armour), after.Armour);
        Assert.True(after.MeleeAttack > before.MeleeAttack);

        // It is a share of what they are without any changes, like everything else that lasts.
        int better = before.MeleeAttack * (FixedMath.Whole + before.EffectOf(new SquadChange(Blows: 3 * step.Blows)).Blows) / FixedMath.Whole;
        Assert.InRange(after.MeleeAttack, better - 1, better + 1);
        Assert.InRange(after.MeleeAttack - before.MeleeAttack, 3 * step.Blows * Content.Units[Riders].Melee.Attack / FixedMath.Whole, 3 * step.Blows * before.MeleeAttack / FixedMath.Whole);

        // Whoever beats them learns no more than before, because experience comes from what somebody is, not from what they carry.
        Assert.True(campaign.StrengthOf(army.Squads) > strength, "Better weapons should make an army stronger.");
        Assert.Equal(worth, campaign.WorthLeftOf(army.Squads));
    }

    [Fact]
    public void Whoever_gains_the_most_takes_it_unless_the_player_gives_it_to_somebody_else()
    {
        Campaign campaign = Start(Woods, Always, squads: [Captain, Archers, Riders, Light, Wolves]);
        Army army = campaign.State.Armies[0];
        SetFound found = Assert.Single(FoundIn(Attack(campaign)));
        (Squad captain, Squad archers, Squad riders, Squad light, Squad wolves) = (army.Squads[0], army.Squads[1], army.Squads[2], army.Squads[3], army.Squads[4]);
        Assert.Equal(riders.Id, found.Squad);
        NewSet set = Assert.Single(campaign.ViewOf(0).NewSetsOf(0));
        Assert.Equal([archers, riders, light], campaign.TakersOf(0, set));

        ulong before = campaign.State.Hash();
        Assert.Equal("refusal.cannot-use-set", campaign.Execute(new GiveSet(riders.Id, captain.Id)).Refusal);
        Assert.Equal("refusal.cannot-use-set", campaign.Execute(new GiveSet(riders.Id, wolves.Id)).Refusal);
        Assert.Equal("refusal.set-is-gone", campaign.Execute(new GiveSet(archers.Id, light.Id)).Refusal);
        Assert.Equal(before, campaign.State.Hash());

        Assert.True(campaign.Execute(new GiveSet(riders.Id, archers.Id)).IsDone);
        Assert.NotEqual(before, campaign.State.Hash());
        campaign.Execute(new EndTurn());
        Assert.Equal(new Kit(1), archers.Kit);
        Assert.All((Squad[])[captain, riders, light, wolves], squad => Assert.Null(squad.Kit));
        Assert.Equal("refusal.set-is-gone", campaign.Execute(new GiveSet(archers.Id, light.Id)).Refusal);
    }

    /// <summary>Whoever has chosen shields does not want to find them gone, so somebody without that choice comes first.</summary>
    [Fact]
    public void Nobody_changes_how_they_fight_while_others_can_take_it()
    {
        foreach (ulong seed in Enumerable.Range(1, 12).Select(number => (ulong)number))
        {
            Campaign campaign = Start(Woods, Always, squads: [Captain, Archers, Heavy], seed);
            Army army = campaign.State.Armies[0];
            Assert.Equal(Grip.Shield, campaign.State.Players[0].Faction.Grip);
            SetFound found = Assert.Single(FoundIn(Attack(campaign)));
            Assert.Equal(found.Set.Grip == Grip.Shield ? Heavy : Archers, army.Squads.Single(squad => squad.Id == found.Squad).Unit);
        }
    }

    [Fact]
    public void Nobody_hears_of_a_set_that_would_make_nobody_better()
    {
        Campaign campaign = Start(Woods, Always, squads: [Captain, Wolves, Light]);
        Army army = campaign.State.Armies[0];
        army.Squads[2].Kit = Axes;
        ulong before = campaign.State.Hash();
        Assert.Empty(FoundIn(Attack(campaign)));
        Assert.Empty(campaign.State.Players[0].NewSets);
        campaign.Execute(new EndTurn());
        Assert.Equal(Axes, army.Squads[2].Kit);
        army.Squads[2].Kit = Axes with { Craft = 2 };
        Assert.NotEqual(before, campaign.State.Hash());
    }

    /// <summary>One army clears two lairs in one turn. Everybody gets one of them, and they can swap.</summary>
    [Fact]
    public void Two_sets_go_to_two_squads()
    {
        Campaign campaign = Start(Woods, Always, squads: [Captain, Archers, Riders], another: new MapSite("keep", Keep, "Keep", Lair.X + 1, Lair.Y, 100, [new SquadSpec(Wolves)]));
        Army army = campaign.State.Armies[0];
        Attack(campaign);
        army.Squads.ForEach(squad => squad.Movement = 1000);
        SetFound second = Assert.Single(FoundIn(Attack(campaign, at: new GridPoint(Lair.X + 1, Lair.Y))));
        Assert.Equal(3, second.Set.Craft);
        (Squad archers, Squad riders) = (army.Squads[1], army.Squads[2]);
        Assert.Equal([(riders.Id, 1), (archers.Id, 3)], campaign.State.Players[0].NewSets.Select(set => (set.Squad, set.Set.Craft)));

        Assert.True(campaign.Execute(new GiveSet(archers.Id, riders.Id)).IsDone);
        campaign.Execute(new EndTurn());
        Assert.Equal((new Kit(1), new Kit(3)), (archers.Kit, riders.Kit));
    }

    /// <summary>The best of three sets goes to whoever gains the most, and what they were going to wear to the other one, who only had the least of them.</summary>
    [Fact]
    public void Of_three_sets_two_squads_keep_the_better_ones()
    {
        Campaign campaign = Start(Keep, Always, squads: [Captain, Archers, Riders]);
        (Squad archers, Squad riders) = (campaign.State.Armies[0].Squads[1], campaign.State.Armies[0].Squads[2]);
        campaign.State.Players[0].NewSets.AddRange([new NewSet(archers.Id, new Kit(1)), new NewSet(riders.Id, new Kit(2))]);
        Assert.Equal(riders.Id, Assert.Single(FoundIn(Attack(campaign))).Squad);
        campaign.Execute(new EndTurn());
        Assert.Equal((new Kit(2), new Kit(3)), (archers.Kit, riders.Kit));
    }

    /// <summary>A set goes where its squad goes. Those who stay behind cannot reach it any more, not even after a game was loaded.</summary>
    [Fact]
    public void Whoever_marches_off_takes_a_new_set_along()
    {
        Campaign campaign = Start(Woods, Always, squads: [Captain, Archers, Riders]);
        Assert.Single(FoundIn(Attack(campaign)));
        campaign.State.Armies[0].Squads.ForEach(squad => squad.Movement = 1000);
        campaign = Reload(campaign, Always);
        Army army = campaign.State.Armies[0];
        (Squad archers, Squad riders) = (army.Squads[1], army.Squads[2]);
        Assert.True(campaign.Execute(new MoveArmy(army.Id, new GridPoint(Lair.X, Lair.Y + 2), [riders.Id])).IsDone);
        Assert.DoesNotContain(riders, army.Squads);
        NewSet set = Assert.Single(campaign.ViewOf(0).NewSetsOf(0));
        Assert.Equal([riders], campaign.TakersOf(0, set));
        Assert.Equal("refusal.cannot-use-set", campaign.Execute(new GiveSet(riders.Id, archers.Id)).Refusal);

        campaign = Reload(campaign, Always);
        campaign.Execute(new EndTurn());
        Assert.Equal(new Kit(1), campaign.FindSquad(riders.Id)!.Kit);
        Assert.Null(campaign.FindSquad(archers.Id)!.Kit);
    }

    [Fact]
    public void If_the_one_who_was_to_wear_it_falls_in_the_same_turn_somebody_else_takes_it()
    {
        Campaign campaign = Start(Woods, Always, squads: [Captain, Archers, Riders], another: new MapSite("camp", "base:bandit-camp", "Camp", Lair.X + 1, Lair.Y, 100, [new SquadSpec(Wolves)]));
        Army army = campaign.State.Armies[0];
        Squad riders = army.Squads[2];
        Assert.Equal(riders.Id, Assert.Single(FoundIn(Attack(campaign))).Squad);
        campaign.State.Artifacts.Add(new Artifact { Id = "base:war-banner", Site = "camp" });
        army.Squads.ForEach(squad => squad.Movement = 1000);
        riders.FigureHealth.Clear();
        Attack(campaign, at: new GridPoint(Lair.X + 1, Lair.Y));
        Assert.DoesNotContain(riders, army.Squads);
        Assert.Equal(army.Squads.Single(squad => squad.Unit == Archers).Id, Assert.Single(campaign.State.Players[0].NewSets).Squad);
    }

    /// <summary>A set of swords and shields becomes one of axes and shields for a race without swords, equally well made.</summary>
    [Fact]
    public void A_set_becomes_what_its_squad_can_use()
    {
        foreach (UnitDef unit in Content.Units.Values)
        {
            foreach (WeaponShape weapon in Enum.GetValues<WeaponShape>().Where(weapon => weapon.HasFamily()))
            {
                Kit set = new(2, weapon, Grip.BothHands);
                Kit? worn = Content.Fit(set, unit);
                if (unit.Arms is not { } arms)
                {
                    Assert.True(worn is null && unit.Role is UnitRole.Champion or UnitRole.Creature or UnitRole.Infantry, $"{unit.Id} takes better weapons.");
                    continue;
                }

                Assert.Equal(2, worn!.Craft);
                Assert.Equal(arms.Hands ? (WeaponShape?)worn.Weapon : null, worn.Weapon);
                Assert.Equal(arms.Hands ? Grip.BothHands : null, worn.Grip);
                if (arms.Hands)
                {
                    WeaponShape[] own = [.. Content.Races[unit.Race!].Weapons!.Blows.SelectMany(family => family).Where(other => arms.Never?.Contains(other) != true)];
                    Assert.Contains(worn.Weapon!.Value, own);
                    Assert.True(worn.Weapon == weapon || !own.Contains(weapon), $"{unit.Id} leaves {weapon} aside for {worn.Weapon}.");
                }
            }
        }

        Assert.Equal(new Kit(1, WeaponShape.Axe, Grip.Shield), Content.Fit(new Kit(1, WeaponShape.Sword, Grip.Shield), Content.Units["base:dwarf-light-infantry"]));
        Assert.Null(Content.Fit(Axes, Content.Units[Captain]));
        Assert.Null(Content.Fit(Axes, Content.Units[Wolves]));
        Assert.Null(Content.Fit(Axes, Content.Units["base:restless-dead"]));
        Assert.All((string[])["base:goblin", "base:bandit", "base:outlaw-archer", "base:wolf-rider"], unit => Assert.Equal(new Kit(1), Content.Fit(Axes, Content.Units[unit])));
    }

    [Fact]
    public void One_sees_what_a_squad_wears()
    {
        FactionDef order = Content.Factions["base:order"];
        UnitDef heavy = Content.Units[Heavy];
        LookDef usual = Content.LookOf(heavy, order);
        LookDef axes = Content.LookOf(heavy, order, Axes);
        LookDef great = Content.LookOf(heavy, order, new Kit(3, WeaponShape.Hammer, Grip.BothHands));
        Assert.Equal(usual with { Weapon = WeaponShape.Axe, Craft = 1 }, axes);
        Assert.Equal((WeaponShape.Hammer, ShieldShape.None, true, 3), (great.Weapon, great.Shield, great.Great, great.Craft));
        Assert.Equal((0, 20, 3 * Content.Rules.Equipment.EveryStep!.Armour), (SquadChange.Sum(Content.KitChangesOf(heavy, order with { Grip = Grip.BothHands })).Armour, Content.KitChangesOf(heavy, order)[0].Armour,
            SquadChange.Sum(Content.KitChangesOf(heavy, order, new Kit(3, WeaponShape.Hammer, Grip.BothHands))).Armour));
    }

    /// <summary>It is seen like the level. But what somebody has just found, and not put on yet, is nobody else's business.</summary>
    [Fact]
    public void Others_see_what_a_squad_wears_and_not_what_a_player_has_found()
    {
        Campaign campaign = Start(Woods, Always, squads: [Captain, Riders]);
        (Army ours, Army theirs) = (campaign.State.Armies[0], campaign.State.Armies[1]);
        Attack(campaign);
        theirs.Position = new GridPoint(Lair.X + 2, Lair.Y);
        Assert.Single(campaign.ViewOf(0).State.Players[0].NewSets);
        PlayerView rival = campaign.ViewOf(1);
        Assert.Empty(rival.State.Players[0].NewSets);
        Assert.Empty(rival.NewSetsOf(0));
        Assert.Null(rival.FindArmy(ours.Id)!.Squads[1].Kit);

        campaign.Execute(new EndTurn());
        Assert.Equal(1, campaign.ViewOf(1).FindArmy(ours.Id)!.Squads[1].Kit!.Craft);

        // They remember it, too, when the army has gone.
        ours.Position = new GridPoint(40, 40);
        Assert.Equal(1, Assert.Single(campaign.ViewOf(1).OutOfSight).Squads[1].Kit!.Craft);
    }

    [Fact]
    public void A_computer_finds_sets_and_wears_them()
    {
        Campaign campaign = Start(Woods, Always);
        Army army = campaign.State.Armies[1];
        army.Position = new GridPoint(Lair.X, Lair.Y + 3);
        army.Squads.AddRange(((string[])[Riders, Light]).Select(unit => Squad.Fresh(Content, campaign.State.TakeId(), unit, level: 5)));
        campaign.Execute(new EndTurn());
        SetFound found = Assert.Single(FoundIn(Attack(campaign, army)));
        Assert.Equal(1, found.Player);
        campaign.Execute(new EndTurn());
        Assert.Equal(1, army.Squads.Single(squad => squad.Id == found.Squad).Kit!.Craft);
    }

    [Fact]
    public void A_chronicle_tells_of_it()
    {
        Campaign campaign = Start(Keep, Always);
        Attack(campaign);
        ChronicleEntry told = Assert.Single(campaign.State.Players[0].Chronicle.Entries, entry => entry.Kind != ChronicleKind.Battle);
        Assert.Equal((ChronicleKind.SetFound, Lair, 3), (told.Kind, Assert.Single(told.Places!).Position, told.Craft));
        Assert.True(told.IsWhole);
    }

    [Fact]
    public void Saves_keep_what_squads_wear_and_what_is_still_new()
    {
        Campaign campaign = Start(Woods, Always, squads: [Captain, Heavy, Riders]);
        campaign.State.Armies[0].Squads[1].Kit = new Kit(2, WeaponShape.Mace, Grip.BothHands);
        Attack(campaign);
        Campaign loaded = Reload(campaign, Always);
        Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
        Assert.Equal(new Kit(2, WeaponShape.Mace, Grip.BothHands), loaded.State.Armies[0].Squads[1].Kit);
        Assert.Equal(campaign.State.Players[0].NewSets, loaded.State.Players[0].NewSets);

        // The same words do for a save that is older than all of this: it says nothing about kits.
        string old = string.Join('\n', File.ReadAllLines(SaveOf(Start(Woods))).Where(line => !line.Contains("\"kit\": null", StringComparison.Ordinal) && !line.Contains("\"newSets\": []", StringComparison.Ordinal)));
        Assert.DoesNotContain("kit", old, StringComparison.Ordinal);
        string file = Path.Combine(_folder, "old.save.json");
        File.WriteAllText(file, old);
        Assert.All(SaveFile.Load(file, Content).Campaign.State.Armies.SelectMany(army => army.Squads), squad => Assert.Null(squad.Kit));
    }

    [Fact]
    public void A_save_with_impossible_kits_cannot_be_played()
    {
        foreach ((Action<Campaign> spoil, string problem) in ((Action<Campaign>, string)[])
        [
            (campaign => campaign.State.Armies[0].Squads[0].Kit = new Kit(1), "carries weapons and armour that it cannot have"),
            (campaign => campaign.State.Armies[0].Squads[1].Kit = new Kit(4), "carries weapons and armour that it cannot have"),
            (campaign => campaign.State.Armies[0].Squads[1].Kit = new Kit(0), "carries weapons and armour that it cannot have"),
            (campaign => campaign.State.Armies[0].Squads[1].Kit = new Kit(1, WeaponShape.Bow), "carries weapons and armour that it cannot have"),
            (campaign => campaign.State.Armies[0].Squads[1].Kit = new Kit(1, WeaponShape.Axe), "carries weapons and armour that it cannot have"),
            (campaign => campaign.State.Players[0].NewSets.Add(new NewSet(999, Axes)), "found weapons and armour that cannot exist"),
            (campaign => campaign.State.Players[1].NewSets.Add(new NewSet(campaign.State.Armies[0].Squads[1].Id, Axes)), "found weapons and armour that cannot exist"),
            (campaign => campaign.State.Players[0].NewSets.Add(new NewSet(campaign.State.Armies[0].Squads[1].Id, Axes with { Craft = 9 })), "found weapons and armour that cannot exist"),
        ])
        {
            Campaign campaign = Start(Woods, squads: [Captain, Riders]);
            spoil(campaign);
            string file = SaveOf(campaign);
            Assert.Contains(problem, Assert.Throws<ContentException>(() => SaveFile.Load(file, Content)).Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Rules_for_sets_that_make_no_sense_say_what_is_wrong()
    {
        string rules = File.ReadAllText(Path.Combine(Folders.BaseContent, "rules.json"));
        File.WriteAllText(Path.Combine(_folder, "pack.json"), """{ "id": "mod", "name": "Mod", "version": "1.0.0" }""");
        foreach ((string before, string after, string problem) in ((string, string, string)[])
        [
            ("\"best\": 3", "\"best\": 2", "rules: equipment.sets.most is 3, outside 3 to 2"),
            ("{ \"tier\": 1, \"odds\": 3333, \"least\": 1", "{ \"tier\": 1, \"odds\": 3333, \"least\": 0", "rules: equipment.sets.least is 0, outside 1 to 1"),
            ("{ \"tier\": 1, \"odds\": 3333, \"least\"", "{ \"tier\": 2, \"odds\": 3333, \"least\"", "rules: the sets of tier 2 are listed twice."),
            (rules[rules.IndexOf("\"steps\": {", StringComparison.Ordinal)..rules.IndexOf("\"best\": 3", StringComparison.Ordinal)], "", "rules: equipment.best needs 'steps' that say what is better."),
            ("\"weapon\": { \"change\": { \"blows\": 1500", "\"weapon\": { \"change\": { \"blows\": 50000", "rules: equipment.steps.weapon.change.blows is 50000, outside"),

            // As it was written before there were kinds of things. Whoever still does it must hear of it, or their weapons would be no better.
            ("\"best\": 3", "\"best\": 3, \"step\": { \"attack\": 500, \"armour\": 5 }", "The JSON property 'step' could not be mapped"),
        ])
        {
            Assert.Contains(before, rules, StringComparison.Ordinal);
            File.WriteAllText(Path.Combine(_folder, "rules.json"), rules.Replace(before, after, StringComparison.Ordinal));
            Assert.Contains(problem, Assert.Throws<ContentException>(() => ContentLoader.Load(Folders.BaseContent, _folder)).Message, StringComparison.Ordinal);
        }
    }

    private static GameContent With(IReadOnlyList<SetDef> sets) =>
        Content with { Rules = Content.Rules with { Captives = [], Equipment = Content.Rules.Equipment with { Sets = sets, Blessing = Content.Rules.Equipment.Blessing! with { Odds = 0 } } } };

    /// <summary>A strong army stands a few steps away from a lair with two wolves in it, who guard no artifact.</summary>
    private static Campaign Start(string lair, GameContent? content = null, IReadOnlyList<string>? squads = null, ulong seed = 1, MapSite? another = null)
    {
        MapFile map = CampaignTests.Map(
            [new MapSite("lair", lair, "Lair", Lair.X, Lair.Y, 100, [new SquadSpec(Wolves, 1), new SquadSpec(Wolves, 1)]), .. another is null ? (MapSite[])[] : [another]]);
        SquadSpec[] army = [.. (squads ?? [Captain, Riders, Riders, Heavy]).Select(unit => new SquadSpec(unit, 8))];
        Campaign campaign = (map with { Starts = [map.Starts[0] with { Squads = army }, map.Starts[1]] }).StartCampaign(content ?? Content, seed, humanStart: 0);
        campaign.State.Artifacts.Clear();
        return campaign;
    }

    private static CommandResult Attack(Campaign campaign, Army? army = null, GridPoint? at = null)
    {
        army ??= campaign.State.Armies[0];
        GridPoint target = at ?? Lair;
        Assert.True(campaign.Execute(new MoveArmy(army.Id, target)).IsDone);
        Assert.NotNull(campaign.State.Pending);
        CommandResult result = campaign.Execute(new FightAutomatically());
        Assert.Equal(army.Owner, campaign.SiteAt(target)!.Owner);
        return result;
    }

    private static BattleSquad InBattle(Campaign campaign, Army army, int squad)
    {
        Encounter encounter = campaign.EncounterAt(campaign.State.Armies[1].Position, army.Squads, army.Owner);
        return encounter.Begin(seed: 1, number: 0).Squads.Single(other => other.SquadId == army.Squads[squad].Id);
    }

    private static IEnumerable<SetFound> FoundIn(CommandResult result) => result.Events.OfType<SetFound>();

    private string SaveOf(Campaign campaign)
    {
        string file = Path.Combine(_folder, "sets.save.json");
        SaveFile.Write(file, CampaignTests.Map(), campaign.State);
        return file;
    }

    private Campaign Reload(Campaign campaign, GameContent content) => SaveFile.Load(SaveOf(campaign), content).Campaign;
}
