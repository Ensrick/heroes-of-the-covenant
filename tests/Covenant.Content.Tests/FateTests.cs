using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>
/// What becomes of everybody who went down in a battle, in battles and games of every kind that nobody has picked by hand. The rules
/// are in docs/design/battles.md, "The fallen", and in docs/design/settlements.md, "Temples bring back the dead".
/// </summary>
public sealed class FateTests : IDisposable
{
    private const int Battles = 160;
    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);
    private static readonly string[] Champions = [.. Content.Units.Values.Where(unit => unit.Role == UnitRole.Champion).Select(unit => unit.Id).Order(StringComparer.Ordinal)];
    private static readonly string[] Troops = ["base:light-infantry", "base:ogre", "base:archer", "base:heavy-cavalry", "base:goblin"];

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-fates-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>
    /// In the open, at a village, at a lair and at the capital of the other player, with a lord, with other champions or with none, led by
    /// captains or by players who send their people in and call them back. Whoever went down only lives if they were injured and their side has
    /// won. Every other champion is remembered, once.
    /// </summary>
    [Fact]
    public void Whoever_went_down_is_dead_or_was_injured_and_has_won()
    {
        Dictionary<string, int> seen = [];
        for (int number = 0; number < Battles; number++)
        {
            Campaign campaign = Meeting(number, out GridPoint target);
            CampaignState state = campaign.State;
            int other = campaign.OwnerAt(target);
            (Squad Squad, int Side, int Owner)[] fighters =
                [.. state.Armies[0].Squads.Select(squad => (squad, Battle.Attacker, 0)), .. campaign.DefendersAt(target).Select(squad => (squad, Battle.Defender, other))];

            // Whoever loads the game and tries it again some other way has thrown the same dice for everybody.
            string file = Path.Combine(_folder, "before.save.json");
            SaveFile.Write(file, Field(), state);
            Battle again = SaveFile.Load(file, Content).Campaign.CreatePendingBattle();
            BattleAi.PlayOut(again);
            Battle battle = campaign.CreatePendingBattle();
            Lead(battle, Rng.ForPurpose(5, "ways", number));
            Assert.All(battle.Squads.Where(squad => squad.IsDown), squad => Assert.True(again.Squads.Single(same => same.SquadId == squad.SquadId) is not { IsDown: true } same || same.IsInjured == squad.IsInjured));

            IReadOnlyList<CampaignEvent> events = campaign.FinishPendingBattle(battle).Events;
            Dictionary<int, SquadLeft> left = events.OfType<BattleResolved>().Single().Left.ToDictionary(squad => squad.Squad);
            HashSet<int> alive = [.. state.Armies.SelectMany(army => army.Squads).Concat(state.Sites.SelectMany(site => site.Defenders())).Select(squad => squad.Id)];
            foreach ((Squad squad, int side, int owner) in fighters)
            {
                BattleSquad? fought = battle.Squads.SingleOrDefault(one => one.SquadId == squad.Id);
                bool lives = alive.Contains(squad.Id);
                if (fought is { IsDown: true })
                {
                    Assert.Equal(fought.IsInjured && battle.HasLost(1 - side), lives);
                    Assert.Equal(lives, left[squad.Id].IsInjured);
                    Assert.True(!lives || squad.FigureHealth is [1]);
                    Count($"{(fought.IsInjured ? "injured" : "dead")}, {(battle.HasLost(1 - side) ? "won" : battle.HasLost(side) ? "lost" : "drew")}");
                }

                if (owner != Player.Nobody && Content.Units[squad.Unit].Role == UnitRole.Champion && !state.Players[owner].IsDefeated)
                {
                    int remembered = state.Players[owner].Fallen.Count(fallen => fallen.Hero.Id == squad.Id);
                    Assert.Equal(lives ? 0 : 1, remembered);
                    Assert.Equal(remembered, events.OfType<HeroFell>().Count(fell => fell.Player == owner && fell.Squad == squad.Id));
                }
            }

            // Nobody is led by somebody who is dead, and what the dead carried is with them, or with whoever has beaten them.
            Assert.All(state.Players.Index().Where(player => player.Item.Lord is not null), player => Assert.NotNull(campaign.ArmyOfLord(player.Index)));
            if (state.Artifacts.SingleOrDefault()?.Bearer is { } bearer && !alive.Contains(bearer))
            {
                Assert.Contains(state.Players[0].Fallen, fallen => fallen.Hero.Id == bearer);
                Assert.True(battle.HasLost(Battle.Defender));
                Count("an artifact waits with the dead");
            }

            SaveFile.Write(file, Field(), state);
            Assert.Equal(state.Hash(), SaveFile.Load(file, Content).Campaign.State.Hash());
        }

        string[] kinds = ["dead, won", "dead, lost", "dead, drew", "injured, won", "injured, lost", "injured, drew", "an artifact waits with the dead"];
        Assert.All(kinds, kind => Assert.True(seen.GetValueOrDefault(kind) > 0, $"no battle has shown this: {kind}. There was {string.Join("; ", seen.Select(entry => $"{entry.Key}: {entry.Value}"))}"));

        void Count(string kind) => seen[kind] = seen.GetValueOrDefault(kind) + 1;
    }

    /// <summary>In a whole game between mixed peoples, with captured towns and champions who were hired or freed, nobody is ever lost for good.</summary>
    [Fact]
    public void There_is_a_way_back_for_everybody_who_is_dead()
    {
        const int Turns = 30;
        const int Latest = 60;
        const int Players = 3;
        const ulong Seed = 12;
        IReadOnlyList<FactionDef> factions = Factions.ForGame(Content, [.. Enumerable.Repeat(FactionWish.Any, Players)], [], Seed);
        MapFile map = MapGenerator.Generate(Content, new MapSettings(MapSettings.SizeFor(Players), factions), Seed);
        Campaign campaign = map.StartCampaign(Content, Seed, humanStart: null);
        int asked = 0;
        int turn = 0;
        while (campaign.State.Turn <= (asked == 0 ? Latest : Turns) && campaign.State.Winner is null)
        {
            CampaignAi.Step(campaign);
            if (campaign.State.Turn == turn)
            {
                continue;
            }

            turn = campaign.State.Turn;
            foreach ((int number, Player player) in campaign.State.Players.Index().Where(player => campaign.State.Sites.Exists(site => site.Owner == player.Index && campaign.PlaceOf(site).HasGuilds)))
            {
                foreach (Squad hero in player.Fallen.Select(fallen => fallen.Hero))
                {
                    asked++;
                    Assert.True(campaign.TemplesFor(number, hero, default).Count + campaign.TemplesToBuild(number, hero).Count > 0, $"turn {turn}: player {number} has a town and no way to bring back squad {hero.Id}");
                }
            }
        }

        Assert.True(asked > 0, "somebody has fallen");
    }

    /// <summary>The first player attacks whoever is at the target. Who fights and how hurt they are differs from number to number.</summary>
    private static Campaign Meeting(int number, out GridPoint target)
    {
        Rng dice = Rng.ForPurpose(5, "meetings", number);
        Campaign campaign = Field().StartCampaign(Content, (ulong)number, humanStart: 0);
        CampaignState state = campaign.State;
        (Army ours, Army theirs) = (state.Armies[0], state.Armies[1]);
        foreach (Army army in state.Armies.Take(2))
        {
            army.Squads.Clear();
            int champions = dice.Next(4);
            int others = dice.Next(9) + (champions == 0 ? 1 : 0);
            army.Squads.AddRange(Enumerable.Range(0, champions + others).Select(place =>
                Squad.Fresh(Content, state.TakeId(), place < champions ? Champions[dice.Next(Champions.Length)] : Troops[dice.Next(Troops.Length)], 1 + dice.Next(6))));
            foreach (Squad squad in army.Squads)
            {
                int share = 1 + dice.Next(10);
                squad.FigureHealth.Clear();
                squad.FigureHealth.AddRange(Squad.Fresh(Content, squad.Id, squad.Unit, squad.Level).FigureHealth.Select(health => Math.Max(1, health * share / 10)));
            }

            state.Players[army.Owner].Lord = champions > 0 ? army.Squads[0].Id : null;
        }

        state.Artifacts.Clear();
        if (state.Players[0].Lord is { } lord)
        {
            // A merchant can have one with them already.
            string[] sold = [.. state.Travellers.Select(traveller => traveller.Artifact).OfType<string>()];
            state.Artifacts.Add(new Artifact { Id = Content.Artifacts.Keys.Except(sold).Order(StringComparer.Ordinal).First(), Bearer = lord });
        }

        Site[] places = [.. state.Sites];
        Site? place = dice.Next(places.Length + 1) is var drawn && drawn > 0 ? places[drawn - 1] : null;
        place = place?.Owner == 0 ? null : place;
        target = place?.Position ?? new GridPoint(20, 20);
        theirs.Position = place is null || place.Owner == 1 ? target : new GridPoint(40, 40);
        ours.Position = new GridPoint(target.X - 1, target.Y - 1);
        ours.Squads.ForEach(squad => squad.Movement = Content.Units[squad.Unit].March);
        Assert.True(campaign.Execute(new MoveArmy(ours.Id, target)).IsDone);
        Assert.NotNull(state.Pending);
        return campaign;
    }

    private static MapFile Field() => CampaignTests.Map(
        new MapSite("home", "base:capital", "Home", 4, 4, 0, []),
        new MapSite("away", "base:capital", "Away", 28, 28, 0, []),
        new MapSite("village", "base:village", "Village", 12, 4, 0, [new SquadSpec("base:light-infantry")]),
        new MapSite("camp", "base:bandit-camp", "Camp", 4, 20, 0, [new SquadSpec("base:goblin", 3), new SquadSpec("base:ogre", 2)]));

    /// <summary>Captains lead both sides, or people who send everybody in, call some of them back, or stop after a while.</summary>
    private static void Lead(Battle battle, Rng dice)
    {
        const int Every = 20;
        int way = dice.Next(3);
        int patience = 100 + dice.Next(900);
        BattleAi[] captains = [new BattleAi(Battle.Attacker), new BattleAi(Battle.Defender)];
        while (!battle.IsOver)
        {
            if (way == 0)
            {
                Array.ForEach(captains, captain => captain.Act(battle));
            }
            else if (battle.Tick % Every == 0)
            {
                foreach (BattleSquad squad in battle.Squads.Where(squad => squad.IsActive).ToArray())
                {
                    BattleSquad? enemy = battle.Squads.FirstOrDefault(other => other.Side != squad.Side && other.IsActive);
                    battle.Give(new BattleCommand(squad.Side, squad.Index,
                        enemy is null || (way == 2 && battle.Tick > patience) ? SquadOrder.Hold
                        : way == 1 && dice.Chance(300) ? SquadOrder.Retreat
                        : SquadOrder.AttackSquad(enemy.Index)));
                }
            }

            battle.Step();
        }
    }
}
