using System.Collections.Frozen;
using System.Text.Json.Nodes;
using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>
/// Creatures take no better things, but a pack can give "arms" to one of them. Then everything treats it like all others who take
/// them, and it stays the creature that it is.
/// </summary>
public sealed class CreatureGearTests : IDisposable
{
    private const string Captain = "base:captain";
    private const string Light = "base:light-infantry";

    /// <summary>They are all the giant of the open set. This one has no arms, like that one.</summary>
    private const string Bare = "test:bare-giant";

    /// <summary>It keeps what it has in its hands, and takes better things.</summary>
    private const string Armed = "test:armed-giant";

    /// <summary>Its faction decides between a shield and both hands.</summary>
    private const string Shielded = "test:shielded-giant";

    /// <summary>A squad of several.</summary>
    private const string Wolves = "test:armed-wolf";

    private static readonly MapSite Home = new("home", "base:capital", "Home", 4, 4, 0, []);
    private static readonly MapSite Away = new("away", "base:capital", "Away", 28, 28, 0, []);
    private static readonly GridPoint Lair = new(8, 4);
    private static readonly Kit Axes = new(2, WeaponShape.Axe, Grip.BothHands);
    private static readonly GameContent Content = Load();

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-creatures-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData(Armed)]
    [InlineData(Shielded)]
    [InlineData(Wolves)]
    public void Workshops_equip_it_like_everybody_else(string unit)
    {
        Campaign campaign = Start([Captain, unit, Bare]);
        Site home = campaign.State.Sites[0];
        home.Buildings.AddRange(Workshops.Of(3));
        (Squad squad, Squad bare) = (campaign.State.Armies[0].Squads[1], campaign.State.Armies[0].Squads[2]);
        KitOffer offer = campaign.SmithOfferFor(squad, home);
        Assert.Equal((3 * Workshops.StepFor(Content, unit), null), (offer.Price, offer.Refusal));
        Assert.True(campaign.Execute(new ForgeKit("home", squad.Id)).IsDone);
        Assert.Equal(offer.Then, squad.Kit);
        Assert.Equal([(GearKind.Weapon, 3), (GearKind.Armour, 3)], GameContent.NumbersOf(Content.Units[unit], squad.Kit));
        Assert.Equal("refusal.takes-no-gear", campaign.Execute(new ForgeKit("home", bare.Id)).Refusal);

        // Only somebody with the choice can ask for the other way to fight, and keeps their kind of weapon.
        CampaignTests.PlayRound(campaign);
        (squad.Kit, campaign.State.Players[0].Gold) = (null, 10_000);
        Assert.True(campaign.Execute(new ForgeKit("home", squad.Id, Grip.BothHands)).IsDone);
        Assert.Equal((unit == Shielded ? Grip.BothHands : null, null), (squad.Kit!.Grip, squad.Kit.Weapon));
    }

    [Theory]
    [InlineData(Armed)]
    [InlineData(Shielded)]
    [InlineData(Wolves)]
    public void It_puts_on_what_lies_in_a_lair_and_what_a_merchant_sells(string unit)
    {
        Campaign campaign = Start([Captain, Bare, unit]);
        Army army = campaign.State.Armies[0];
        Squad squad = army.Squads[2];
        Assert.True(campaign.Execute(new MoveArmy(army.Id, Lair)).IsDone);
        SetFound found = Assert.Single(campaign.Execute(new FightAutomatically()).Events.OfType<SetFound>());
        Assert.Equal(squad.Id, found.Squad);
        Assert.Equal([squad], campaign.TakersOf(0, Assert.Single(campaign.ViewOf(0).NewSetsOf(0))));
        campaign.Execute(new EndTurn());
        CheckThatItWears(found.Set);

        campaign = Start([Captain, Bare, unit]);
        squad = campaign.State.Armies[0].Squads[2];
        Traveller merchant = campaign.State.Travellers.First(traveller => traveller.Kind == TravellerKind.Merchant && traveller.Host == 0);
        Site home = campaign.State.Sites[0];
        (merchant.Site, merchant.Goal, merchant.Position, merchant.Until) = (home.Id, null, home.Position, 100);
        merchant.Sets.Clear();
        merchant.Sets.Add(Axes);
        SetOffer offer = Assert.Single(campaign.SetOffersAt(home));
        Assert.Equal((squad, null), (offer.Taker, offer.Refusal));
        Assert.True(campaign.Execute(new BuySet("home", 0)).IsDone);
        campaign.Execute(new EndTurn());
        CheckThatItWears(Axes);

        void CheckThatItWears(Kit set)
        {
            Assert.Equal(set with { Weapon = null, Grip = unit == Shielded ? set.Grip : null }, squad.Kit);
            Assert.Equal(set.Craft, Content.LookOf(Content.Units[unit], campaign.State.Players[0].Faction, squad.Kit).Craft);
        }
    }

    /// <summary>The computer thinks of it when it orders at its workshops and when it buys from merchants.</summary>
    [Theory]
    [InlineData(Armed)]
    [InlineData(Shielded)]
    public void The_computer_equips_it(string unit)
    {
        Campaign campaign = Start([Captain], [Captain, .. Enumerable.Repeat(unit, 8)]);
        Site away = campaign.State.Sites[1];
        away.Buildings.AddRange(Workshops.Of(1));
        campaign.State.Travellers.Clear();
        campaign.Execute(new EndTurn());
        campaign.State.Players[1].Gold = 5000;
        Army army = campaign.State.Armies[1];
        ForgeKit order = Assert.IsType<ForgeKit>(KitLots.Choose(campaign, 1, army));
        Assert.Equal(GearKinds.Weapon | GearKinds.Armour, order.Kinds & (GearKinds.Weapon | GearKinds.Armour));
        Assert.True(campaign.Execute(order).IsDone);
        Assert.Contains(army.Squads, squad => squad.Unit == unit && squad.Kit is { Craft: 1 });

        // For as many without arms it orders nothing.
        army.Squads.RemoveAll(squad => squad.Unit == unit);
        army.Squads.AddRange(Enumerable.Range(0, 8).Select(_ => Squad.Fresh(Content, campaign.State.TakeId(), Bare, level: 1)));
        Assert.Null(KitLots.Choose(campaign, 1, army));
    }

    /// <summary>Better things make it stronger by the same estimate as for everybody. What it costs does not depend on what it can take.</summary>
    [Fact]
    public void Its_strength_counts_what_it_wears_and_its_price_does_not()
    {
        SquadChange step = SquadChange.Sum([Content.Rules.Equipment.Steps!.Weapon!.Change, Content.Rules.Equipment.Steps.Armour!.Change]);
        Campaign campaign = Start([Captain, Bare, Armed, Shielded, Wolves, Light]);
        Squad[] squads = [.. campaign.State.Armies[0].Squads.Skip(1)];
        Assert.Equal((campaign.WorthOf(squads[0]), PointValue.Of(Content.Rules, Content.Units[Bare])), (campaign.WorthOf(squads[1]), PointValue.Of(Content.Rules, Content.Units[Armed])));
        Assert.Equal(campaign.WorthOf(squads[0]), campaign.WorthOf(squads[2]));
        Assert.Equal(campaign.StrengthOf([squads[0]]), campaign.StrengthOf([squads[1]]));
        foreach (Squad squad in squads.Skip(1))
        {
            (int strength, int worth, int price) = (campaign.StrengthOf([squad]), campaign.WorthOf(squad), campaign.PriceOf(0, squad));
            squad.Kit = new Kit(2);
            int gain = GearWorth.GainFrom(Content.Rules, Content.Units[squad.Unit], SquadChange.Sum([step, step]));
            Assert.InRange(campaign.StrengthOf([squad]) - strength, (strength * gain / FixedMath.Whole) - 2, (strength * gain / FixedMath.Whole) + 2);
            Assert.Equal((worth, price), (campaign.WorthOf(squad), campaign.PriceOf(0, squad)));
        }
    }

    [Fact]
    public void A_save_keeps_what_it_wears_and_lets_no_other_creature_wear_anything()
    {
        Campaign campaign = Start([Captain, Bare, Armed, Shielded]);
        List<Squad> squads = campaign.State.Armies[0].Squads;
        (squads[2].Kit, squads[3].Kit) = (new Kit(1, Armour: 3), new Kit(2, Grip: Grip.BothHands, Blessing: 1));
        Campaign loaded = SaveFile.Load(Save(campaign), Content).Campaign;
        Assert.Equal(campaign.State.Hash(), loaded.State.Hash());
        Assert.Equal(squads.Select(squad => squad.Kit), loaded.State.Armies[0].Squads.Select(squad => squad.Kit));

        squads[2].Kit = new Kit(1, Grip: Grip.Shield);
        Assert.Contains("carries weapons and armour that it cannot have", Assert.Throws<ContentException>(() => SaveFile.Load(Save(campaign), Content)).Message, StringComparison.Ordinal);
        (squads[1].Kit, squads[2].Kit) = (new Kit(1), null);
        Assert.Contains("carries weapons and armour that it cannot have", Assert.Throws<ContentException>(() => SaveFile.Load(Save(campaign), Content)).Message, StringComparison.Ordinal);
    }

    /// <summary>Creatures of a lair belong to nobody, and whoever has the choice and belongs to nobody stands behind a shield. One sees it, and it helps.</summary>
    [Fact]
    public void A_guard_whom_nobody_owns_has_a_shield_if_it_has_the_choice()
    {
        Campaign campaign = Start([Captain], guards: [Bare, Armed, Shielded]);
        Encounter encounter = campaign.EncounterAt(Lair, campaign.State.Armies[0].Squads, 0);
        BattleSquad[] guards = [.. ((string[])[Bare, Armed, Shielded]).Select(unit => encounter.Begin(seed: 1, number: 0).Squads.Single(squad => squad.Unit.Id == unit))];
        SquadChange shield = Content.Rules.Equipment.Shield!;
        Assert.Equal((guards[0].Armour, guards[0].MeleeAttack, guards[0].Impact), (guards[1].Armour, guards[1].MeleeAttack, guards[1].Impact));
        Assert.Equal((guards[0].Armour + shield.Armour, guards[0].Impact), (guards[2].Armour, guards[2].Impact));
        Assert.True(guards[2].MeleeAttack < guards[0].MeleeAttack);

        LookDef usual = Content.LookOf(Content.Units[Bare], owner: null);
        Assert.Equal(usual, Content.LookOf(Content.Units[Armed], owner: null));
        Assert.Equal(usual with { Shield = ShieldShape.Round }, Content.LookOf(Content.Units[Shielded], owner: null));
        Assert.Equal(ShieldShape.None, Content.LookOf(Content.Units[Shielded], campaign.State.Players[0].Faction with { Grip = Grip.BothHands }).Shield);
    }

    /// <summary>Whether it could take anything makes no difference in battle, down to the last die.</summary>
    [Fact]
    public void Without_better_things_it_fights_as_before()
    {
        List<(int Tick, BattleEvent Event)> before = PlayOut(Fight(Content.Units[Bare]));
        Assert.Equal(before, PlayOut(Fight(Content.Units[Armed])));
        Assert.True(before.Count > 50, $"Only {before.Count} things happened.");

        // Somebody with better things does not fight like that.
        Assert.NotEqual(before, PlayOut(Fight(Content.Units[Armed], Content.KitChangesOf(Content.Units[Armed], owner: null, new Kit(1)))));
    }

    /// <summary>With a shield and the best things it is still as heavy, swings at several at once and runs down whoever hems it in.</summary>
    [Theory]
    [InlineData(Armed)]
    [InlineData(Shielded)]
    public void Its_swing_and_its_crash_stay_with_whatever_it_carries(string id)
    {
        UnitDef unit = Content.Units[id];
        UnitDef giant = Content.Units[Bare];
        Assert.Equal((giant.Melee, giant.Crash, giant.Mass, giant.Radius), (unit.Melee, unit.Crash, unit.Mass, unit.Radius));
        Battle battle = Fight(unit, Content.KitChangesOf(unit, owner: null, new Kit(3)));
        Assert.Equal((giant.Armour + 30 + (id == Shielded ? 20 : 0), Fight(giant).Squads[0].Impact), (battle.Squads[0].Armour, battle.Squads[0].Impact));
        List<(int Tick, BattleEvent Event)> happened = PlayOut(battle);
        int crashes = happened.Count(one => one.Event is CrashBegun { Figure: 0 });
        int most = happened.Where(one => one.Event is FigureHit { ByFigure: 0, Kind: HitKind.Blow }).GroupBy(one => one.Tick).Select(swing => swing.DistinctBy(one => ((FigureHit)one.Event).Figure).Count()).DefaultIfEmpty().Max();
        Assert.True(crashes > 0 && most > 1, $"{crashes} times it has run somebody down, and its best swing has hit {most}.");
    }

    [Fact]
    public void Pictures_can_be_for_its_better_armour()
    {
        SpriteKey[] keys = [new(Shielded), new(Shielded, Armour: 2), new(Shielded, Grip: Grip.BothHands), new(Armed), new(Armed, Armour: 1)];
        GameContent content = Content with
        {
            Sprites = keys.ToFrozenDictionary(key => key, key => new SpriteDef(key.Unit, FramesPerSecond: 10, Scale: 1, [], Grip: key.Grip, Armour: key.Armour)),
        };
        FactionDef shields = content.Factions["base:order"] with { Grip = Grip.Shield };
        Assert.Equal(keys[0], Shown(Shielded, null, null));
        Assert.Equal(keys[1], Shown(Shielded, shields, new Kit(2)));
        Assert.Equal(keys[2], Shown(Shielded, shields with { Grip = Grip.BothHands }, new Kit(2)));
        Assert.Equal((keys[3], keys[4]), (Shown(Armed, shields, null), Shown(Armed, shields, new Kit(0, Armour: 3))));

        SpriteKey? Shown(string unit, FactionDef? owner, Kit? kit) => content.PicturesOf(content.Units[unit], owner, kit) is { } shown ? SpriteKey.Of(shown.Sprites) : null;
    }

    private static Battle Fight(UnitDef unit, IReadOnlyList<SquadChange>? changes = null)
    {
        UnitDef light = Content.Units[Light];
        return new Battle(Content.Rules, new Arena(40, 26), Duels.Setups([unit], changesOf: _ => changes ?? []), Duels.Setups([light, light, light]), new Rng(1));
    }

    /// <summary>Captains lead both sides. Everything that happens, and when.</summary>
    private static List<(int Tick, BattleEvent Event)> PlayOut(Battle battle)
    {
        List<(int Tick, BattleEvent Event)> happened = [];
        BattleAi.PlayOut(battle, one => happened.Add((battle.Tick, one)));
        return happened;
    }

    /// <summary>The army of the player stands at its capital with 10,000 gold, and beside it is a lair with a set of weapons and armour.</summary>
    private static Campaign Start(string[] squads, string[]? rivals = null, string[]? guards = null)
    {
        Campaign campaign = MapWith(squads, rivals, guards).StartCampaign(Content, seed: 1, humanStart: 0);
        campaign.State.Players[0].Gold = 10_000;
        campaign.State.Artifacts.Clear();
        return campaign;
    }

    private static MapFile MapWith(string[] squads, string[]? rivals = null, string[]? guards = null)
    {
        MapFile map = CampaignTests.Map(Home, Away, new MapSite("lair", "base:wolf-den", "Lair", Lair.X, Lair.Y, 100, [.. (guards ?? ["base:wolf"]).Select(unit => new SquadSpec(unit))]));
        return map with { Starts = [map.Starts[0] with { Squads = Army(squads) }, map.Starts[1] with { Squads = Army(rivals ?? [Captain]) }] };

        static SquadSpec[] Army(string[] units) => [.. units.Select(unit => new SquadSpec(unit))];
    }

    private string Save(Campaign campaign)
    {
        string file = Path.Combine(_folder, "creatures.save.json");
        SaveFile.Write(file, MapWith([Captain]), campaign.State);
        return file;
    }

    /// <summary>The open set with a pack that has these creatures, as somebody would write it. Every lair has a set, and nobody is held captive.</summary>
    private static GameContent Load()
    {
        string folder = Directory.CreateTempSubdirectory("covenant-creatures-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(folder, "pack.json"), """{ "id": "test", "name": "Test", "version": "1.0.0" }""");
            Directory.CreateDirectory(Path.Combine(folder, "units"));
            JsonNode[] creatures = [.. JsonNode.Parse(File.ReadAllText(Path.Combine(Folders.BaseContent, "units", "creatures.json")))!.AsArray().OfType<JsonNode>()];
            File.WriteAllText(Path.Combine(folder, "units", "creatures.json"), new JsonArray(
                Copy("base:giant", Bare, arms: null), Copy("base:giant", Armed, "{}"), Copy("base:giant", Shielded, """{ "hands": true }"""), Copy("base:wolf", Wolves, "{}")).ToJsonString());
            GameContent content = ContentLoader.Load(Folders.BaseContent, folder);
            EquipmentRules equipment = content.Rules.Equipment;
            return content with { Rules = content.Rules with { Captives = [], Equipment = equipment with { Sets = [.. equipment.Sets!.Select(sets => sets with { Odds = FixedMath.Whole })] } } };

            JsonNode Copy(string from, string id, string? arms)
            {
                JsonNode copy = creatures.Single(unit => (string?)unit["id"] == from).DeepClone();
                copy["id"] = id;
                if (arms is not null)
                {
                    copy["arms"] = JsonNode.Parse(arms);
                }

                return copy;
            }
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
