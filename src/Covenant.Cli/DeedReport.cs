using System.Collections.Frozen;
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Covenant.Content;
using Covenant.Core.Balance;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Cli;

/// <summary>
/// What champions steal and damage in whole games between two computer players, what that costs the others, and whether whoever does
/// it wins more often. Also what somebody gets who leads a champion by hand only to steal, and what it is worth that mages heal their
/// army with the mana that is left.
/// </summary>
internal sealed class DeedReport(GameContent content, int games)
{
    private const int LastTurn = 60;

    /// <summary>What a champion brings who is led by hand is told for so many turns each.</summary>
    private const int Stage = 10;

    /// <summary>What a realm suffers is told for so many turns.</summary>
    private const int Period = 20;

    private static readonly string[] Parts = ["count", "deeds", "led", "paths", "tending"];

    private static readonly ParallelOptions Threads = new() { MaxDegreeOfParallelism = 4 };

    /// <summary>Of a champion who is on a path from the start. They need a few levels before they can take one, see <see cref="PathRules.Level"/>.</summary>
    private const int LevelWithPath = 4;

    /// <summary>What happened to one player in one game.</summary>
    private sealed class Realm
    {
        /// <summary>Turns that it played.</summary>
        public int Turns { get; set; }

        /// <summary>For every turn, how many champions it had who can do something.</summary>
        public int Thieves { get; set; }

        public int Stolen { get; set; }
        public int FromLairs { get; set; }
        public int Damaged { get; set; }
        public int Caught { get; set; }

        /// <summary>Champions who were gone when its next turn began.</summary>
        public int Fallen { get; set; }

        /// <summary>What its champions brought home.</summary>
        public int Gold { get; set; }

        /// <summary>The turns in which somebody did something at its places.</summary>
        public List<int> Suffered { get; } = [];

        /// <summary>What was stolen from it, and how much of that it did not have.</summary>
        public int Lost { get; set; }
        public int Missing { get; set; }

        /// <summary>What its damaged places did not make, with goods at one gold each, and what all its places could have made.</summary>
        public int Unmade { get; set; }
        public int Made { get; set; }

        /// <summary>Turns that an army began with somebody who heals it by the usual rules, and how many of those with a tenth of its health missing.</summary>
        public int Healers { get; set; }
        public int Hurt { get; set; }

        /// <summary>Those who have done something since its last turn began.</summary>
        public List<int> Out { get; } = [];
    }

    /// <summary>What a champion did whom somebody led by hand only to steal.</summary>
    private sealed class Haul
    {
        /// <summary>The turns that they lived, and what they brought home in them, in stages of the game.</summary>
        public int[] Turns { get; } = new int[(LastTurn / Stage) + 1];
        public int[] Gold { get; } = new int[(LastTurn / Stage) + 1];

        /// <summary>What the places of their realm made in those turns.</summary>
        public int Made { get; set; }

        public int Deeds { get; set; }
        public int Caught { get; set; }
        public bool HasFallen { get; set; }
    }

    private sealed record Game(int? Winner, int End, Realm[] Realms, Haul Haul);

    /// <param name="options">
    /// "count", "deeds", "led", "paths" and "tending" for a part of the report. Everything else are numbers of the deeds that differ in a row of
    /// their own, like "watch=5,stolenTurns=3".
    /// </param>
    public void Print(IReadOnlyList<string> options)
    {
        Stopwatch watch = Stopwatch.StartNew();
        string[] parts = [.. options.Where(option => Parts.Contains(option))];
        Console.WriteLine($"{games} games in random worlds for every row, up to turn {LastTurn}, between two computer players. Who moves first changes with every game.");
        foreach (string change in options.Except(parts).DefaultIfEmpty(string.Empty))
        {
            GameContent rules = change.Length == 0 ? content : content with { Rules = content.Rules with { Deeds = Changed(content.Rules.Deeds!, change) } };
            Console.WriteLine();
            Console.WriteLine(change.Length == 0 ? "As the rules are" : change);
            if (IsWanted("count"))
            {
                PrintWhatHappens(Play(rules, null));
                PrintPace("nobody does deeds", Play(Without(rules), null));
            }

            if (IsWanted("deeds"))
            {
                PrintDuels("only one side does deeds", Play(rules, Without(rules)));
            }

            if (IsWanted("led"))
            {
                PrintHaul("both begin with one champion more, and one side only steals with theirs", Play(rules, null, level: 1));
            }

            if (IsWanted("paths"))
            {
                PrintHaul($"the same, and both champions are of level {LevelWithPath}", Play(rules, null, LevelWithPath));
                foreach (PathDef path in rules.Paths.Values.Where(path => path.Units.Contains(ThiefOf(rules)) && path.Steps.Any(step => step.Better > 0)).OrderBy(path => path.Id, StringComparer.Ordinal))
                {
                    PrintHaul($"the same, and theirs is on the path {path.Name}", Play(rules, null, LevelWithPath, path));
                }
            }

            if (IsWanted("tending"))
            {
                Game[] played = Play(rules, Untended(rules));
                PrintDuels("only one side is tended", played);
                Console.WriteLine($"  Of its armies with somebody who can heal, {PartHurt(played, side => side)} of 100 begin a turn with a tenth of their health missing, and {PartHurt(played, side => 1 - side)} of 100 on the other side.");
            }
        }

        Console.WriteLine($"Simulated in {watch.Elapsed.TotalSeconds:F0} s.");

        bool IsWanted(string part) => parts.Length == 0 || parts.Contains(part);
    }

    private static string PartHurt(Game[] played, Func<int, int> side)
    {
        Realm[] realms = [.. played.Select((game, number) => game.Realms[side(WithIn(number))])];
        return $"{realms.Sum(realm => realm.Hurt) * 100d / Math.Max(1, realms.Sum(realm => realm.Healers)):F1}";
    }

    private static GameContent Without(GameContent rules) => rules with { Rules = rules.Rules with { Deeds = null } };

    private static GameContent Untended(GameContent rules) => rules with { Abilities = rules.Abilities.ToFrozenDictionary(ability => ability.Key, ability => ability.Value with { Tends = 0 }) };

    private static DeedRules Changed(DeedRules rules, string change)
    {
        JsonObject numbers = JsonSerializer.SerializeToNode(rules, JsonSerializerOptions.Web)!.AsObject();
        foreach (string[] pair in change.Split(',').Select(part => part.Split('=')))
        {
            numbers[pair[0]] = numbers[pair[0]] is JsonValue ? int.Parse(pair[1])
                : throw new ContentException([$"Deeds have no number \"{pair[0]}\", only {string.Join(", ", numbers.Where(number => number.Value is JsonValue).Select(number => number.Key))}."]);
        }

        return numbers.Deserialize<DeedRules>(JsonSerializerOptions.Web)!;
    }

    private static void PrintWhatHappens(Game[] played)
    {
        PrintPace("both do deeds", played);
        Realm[] realms = [.. played.SelectMany(game => game.Realms)];
        double turns = Math.Max(1, realms.Sum(realm => realm.Turns));
        double thieves = Math.Max(1, realms.Sum(realm => realm.Thieves));
        int done = realms.Sum(realm => realm.Stolen + realm.FromLairs + realm.Damaged + realm.Caught);
        int[] most = [.. realms.Select(realm => realm.Suffered.Select(first => realm.Suffered.Count(turn => turn >= first && turn < first + Period)).DefaultIfEmpty().Max()).Order()];
        Console.WriteLine($"  In {Period} turns, {PerPeriod(realm => realm.Stolen):F2} thefts from a rival and {PerPeriod(realm => realm.FromLairs):F2} from lairs for one realm, {PerPeriod(realm => realm.Damaged):F2} places damaged, "
            + $"{PerPeriod(realm => realm.Caught):F2} times caught. A realm has {thieves / turns:F2} champions who can do it, and {realms.Count(realm => realm.Thieves > 0) * 100 / realms.Length}% of all have one at some time.");
        Console.WriteLine($"  A realm suffers {PerPeriod(realm => realm.Suffered.Count):F2} of them in {Period} turns, and in its worst {Period} turns {most[most.Length / 2]} in the middle, {most[most.Length * 9 / 10]} in the worst tenth, {most[^1]} at most.");
        Console.WriteLine($"  A champion brings {realms.Sum(realm => realm.Gold) / thieves:F1} gold in every turn. Of {realms.Sum(realm => realm.Gold)} gold, {realms.Sum(realm => realm.Missing)} was not there. "
            + $"{realms.Sum(realm => realm.Fallen)} of {done} fell before their next turn.");
        double made = Math.Max(1, realms.Sum(realm => (long)realm.Made));
        Console.WriteLine($"  Realms lose {realms.Sum(realm => realm.Lost) * 100 / made:F2}% of what their places make to thieves, and {realms.Sum(realm => realm.Unmade) * 100 / made:F2}% because places are damaged.");

        double PerPeriod(Func<Realm, int> what) => realms.Sum(what) * Period / turns;
    }

    private static void PrintHaul(string name, Game[] played)
    {
        PrintDuels(name, played);
        Haul[] hauls = [.. played.Select(game => game.Haul)];
        double turns = Math.Max(1, hauls.Sum(haul => haul.Turns.Sum()));
        IEnumerable<string> stages = Enumerable.Range(0, LastTurn / Stage).Select(stage => (First: (stage * Stage) + 1, Turns: hauls.Sum(haul => haul.Turns[stage]), Gold: hauls.Sum(haul => haul.Gold[stage])))
            .Where(stage => stage.Turns >= played.Length).Select(stage => $"{stage.Gold / (double)stage.Turns:F0} from turn {stage.First} on");
        Console.WriteLine($"  That champion brings {hauls.Sum(haul => haul.Gold.Sum()) / turns:F1} gold in every turn, {string.Join(", ", stages)}, while the places of the realm make {hauls.Sum(haul => (long)haul.Made) / turns:F0}.");
        Console.WriteLine($"  In a game that is {hauls.Average(haul => haul.Gold.Sum()):F0} gold in {turns / played.Length:F1} turns, with {hauls.Average(haul => haul.Deeds):F1} tries, of which {hauls.Average(haul => haul.Caught):F1} fail. They fall in {hauls.Count(haul => haul.HasFallen) * 100 / played.Length} of 100 games.");
    }

    private static void PrintPace(string name, Game[] played)
    {
        int[] ends = [.. played.Select(game => game.End).Order()];
        Console.WriteLine($"{name}: games end on turn {ends[ends.Length / 10]}, {ends[ends.Length / 2]}, {ends[ends.Length * 9 / 10]}, {played.Count(game => game.Winner is null)} are open.");
    }

    /// <summary>The side with it is the first in two games, then the second in two.</summary>
    private static void PrintDuels(string name, Game[] played)
    {
        int open = played.Count(game => game.Winner is null);
        int won = played.Index().Count(game => game.Item.Winner == WithIn(game.Index));
        Console.WriteLine($"{name}: they won {won}, lost {played.Length - open - won}, {open} open, {won * 100d / Math.Max(1, played.Length - open):F1}% of the decided games.");
    }

    private static int WithIn(int game) => game / 2 % 2;

    /// <param name="other">The rules by which one side of each game thinks and heals, or null for the same on both sides.</param>
    /// <param name="level">Both sides begin with one champion more of this level who can steal, and one side leads theirs by hand to do only that. 0 for nobody.</param>
    /// <param name="path">What the champion is on who is led by hand, with all of its steps.</param>
    private Game[] Play(GameContent rules, GameContent? other, int level = 0, PathDef? path = null)
    {
        Game[] played = new Game[games];
        Parallel.For(0, games, Threads, game => played[game] = Play(rules, other, level, path, game));
        return played;
    }

    private static Game Play(GameContent rules, GameContent? other, int level, PathDef? path, int game)
    {
        IReadOnlyList<FactionDef> factions = rules.ReadyMadeFactions();
        MapFile map = MapGenerator.Generate(rules, new MapSettings(MapSettings.SizeFor(players: 2), game % 2 == 0 ? factions : [.. factions.Reverse()]), (ulong)game);
        Campaign campaign = map.StartCampaign(rules, (ulong)game, humanStart: null);
        CampaignState state = campaign.State;

        // Both see to the same state. A turn begins with healing by the rules of whoever ends the one before it, so for that both are asked.
        Campaign without = other is null ? campaign : new Campaign(other, campaign.Map, state);
        Realm[] realms = [.. state.Players.Select(_ => new Realm())];
        Haul haul = new();
        ThiefByHand? thief = level > 0 ? Welcome(campaign, WithIn(game), level, path) : null;
        (int Turn, int Player) seen = default;
        while (state.Winner is null && state.Turn <= LastTurn)
        {
            int mover = state.ActivePlayer;
            if (mover != Player.Nobody && (state.Turn, mover) != seen)
            {
                seen = (state.Turn, mover);
                LookAtTheBooks(campaign, mover, realms[mover]);
                if (thief is not null && mover == WithIn(game) && !haul.HasFallen)
                {
                    LeadByHand(thief);
                }
            }

            bool isWithout = other is not null && mover == 1 - WithIn(game);
            CampaignCommand order = CampaignAi.Decide(mover == Player.Nobody ? campaign : (isWithout ? without : campaign).ViewOf(mover));
            Campaign actor = order is EndTurn ? NextIsWithout(mover) ? without : campaign : isWithout ? without : campaign;
            CommandResult result = actor.Execute(order);
            Watch(result.IsDone ? result.Events : actor.Execute(new EndTurn()).Events);
        }

        return new Game(state.Winner, state.Turn, realms, haul);

        void LeadByHand(ThiefByHand led)
        {
            (bool isAlive, IReadOnlyList<CampaignEvent> events) = led.PlayTurn();
            Watch(events);
            if (!isAlive)
            {
                haul.HasFallen = true;
                return;
            }

            int stage = (state.Turn - 1) / Stage;
            haul.Turns[stage]++;
            haul.Made += state.Sites.Where(site => site.Owner == WithIn(game)).Sum(site => ValueOf(campaign, site));
            foreach (DeedDone done in events.OfType<DeedDone>())
            {
                haul.Gold[stage] += done.Gold;
                haul.Deeds++;
                haul.Caught += done.IsCaught ? 1 : 0;
            }
        }

        // The creatures move between two turns.
        bool NextIsWithout(int mover) => other is not null && (mover == Player.Nobody ? 0 : mover + 1) == 1 - WithIn(game);

        void Watch(IReadOnlyList<CampaignEvent> events)
        {
            foreach (DeedDone done in events.OfType<DeedDone>())
            {
                Realm thief = realms[done.Player];
                thief.Out.Add(done.Squad);
                thief.Gold += done.Gold;
                if (done.IsCaught)
                {
                    thief.Caught++;
                }
                else if (rules.Abilities[done.Ability].Deed == DeedKind.Sabotage)
                {
                    thief.Damaged++;
                }
                else if (done.Victim == Player.Nobody)
                {
                    thief.FromLairs++;
                }
                else
                {
                    thief.Stolen++;
                }

                if (done.Victim != Player.Nobody)
                {
                    Realm victim = realms[done.Victim];
                    victim.Suffered.Add(state.Turn);
                    victim.Lost += done.Lost;
                    victim.Missing += done.Gold - done.Lost;
                }
            }
        }
    }

    private static string ThiefOf(GameContent rules) => rules.Abilities.Values.First(ability => ability.Deed == DeedKind.Steal).Units[0];

    /// <summary>One champion more who can steal for both sides: beside the town for whoever is led by hand, and with the lord for the other side.</summary>
    private static ThiefByHand Welcome(Campaign campaign, int led, int level, PathDef? path)
    {
        CampaignState state = campaign.State;
        Squad[] champions = [.. state.Players.Select(_ => Squad.Fresh(campaign.Content, state.TakeId(), ThiefOf(campaign.Content), level))];
        (champions[led].Path, champions[led].PathStep) = (path?.Id, path?.Steps.Count ?? 0);
        state.Armies.Find(army => army.Owner == 1 - led)!.Squads.Add(champions[1 - led]);
        GridPoint home = state.Armies.Find(army => army.Owner == led)!.Position;
        TravelField ways = new(campaign.Map, home, limit: campaign.FullMovement([champions[led]]));
        GridPoint free = campaign.Map.Grid.TilesWithin(home, 10 * Torus.StraightStep).First(tile => campaign.SiteAt(tile) is null && campaign.ArmyAt(tile) is null && ways.CostOf(tile) < Pathfinder.Unreachable);
        state.Armies.Add(new Army { Id = state.TakeId(), Owner = led, Position = free, Squads = [champions[led]] });
        return new ThiefByHand(campaign, champions[led]);
    }

    /// <summary>What a player has at the beginning of a turn, right after what its places made has been counted.</summary>
    private static void LookAtTheBooks(Campaign campaign, int player, Realm realm)
    {
        IReadOnlyList<Squad> champions = campaign.ChampionsOf(player);
        realm.Turns++;
        realm.Thieves += champions.Count(champion => campaign.AbilitiesOf(champion).Any(ability => ability.Deed is not null));
        realm.Fallen += realm.Out.Count(squad => !champions.Any(champion => champion.Id == squad));
        realm.Out.Clear();
        foreach (Army army in campaign.State.Armies.Where(army => army.Owner == player && army.Squads.Exists(squad => campaign.AbilitiesOf(squad).Any(ability => ability.Tends > 0))))
        {
            long full = army.Squads.Sum(squad => (long)squad.FigureHealth.Count * Combat.AtLevel(campaign.Content.Rules, campaign.Content.Units[squad.Unit], campaign.Content.Units[squad.Unit].Health, squad.Level));
            realm.Healers++;
            realm.Hurt += army.Squads.Sum(squad => squad.FigureHealth.Sum(health => (long)health)) * 10 <= full * 9 ? 1 : 0;
        }

        foreach (Site site in campaign.State.Sites.Where(site => site.Owner == player))
        {
            // As if it had not been damaged, and then as if it still were.
            int rests = site.Rests;
            site.Rests = 0;
            int whole = ValueOf(campaign, site);
            site.Rests = 1;
            realm.Made += whole;
            realm.Unmade += site.IsResting ? whole - ValueOf(campaign, site) : 0;
            site.Rests = rests;
        }
    }

    /// <summary>What a place makes in a turn, with goods at one gold each.</summary>
    private static int ValueOf(Campaign campaign, Site site)
    {
        Goods yields = campaign.YieldsOf(site);
        return campaign.IncomeOf(site) + yields.Drink + yields.Armaments + yields.Crystal + yields.Food;
    }
}
