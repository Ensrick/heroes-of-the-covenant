#pragma warning disable
using System.Collections.Concurrent;
using System.Collections.Frozen;
using Covenant.Content;
using Covenant.Core.Balance;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Cli;

/// <summary>Only for a measurement: whole games with and without 'most' in the example lair of docs/procedures/make-a-pack.md.</summary>
internal static class RoomProbe
{
    public static void Run(GameContent one, int games, int from)
    {
        const int Last = 40;
        const string Wallow = "marsh:wallow";
        GameContent usual = one with { Places = one.Places.Values.Select(place => place.Id == Wallow ? place with { Most = null } : place).ToFrozenDictionary(place => place.Id) };
        string packs = Path.GetTempPath();

// How strong a lair gets when nobody comes, in percent of the first army, with the usual room and with room for as many as begin there.
int first = LairChecks.WorthOf(one, one.Rules.StartingArmy);
Console.WriteLine($"first army {first}");
foreach (PlaceDef place in one.Places.Values.Where(place => place.Kind == PlaceKind.Lair && place.Tier > 1).OrderBy(place => place.Tier).ThenBy(place => place.Id))
{
    IReadOnlyList<SquadSpec> group = place.Guards;
    double mean = LairChecks.GroupsOf(place).SelectMany(g => g).Average(s => LairChecks.WorthOf(one, [s with { Level = 1 }]));
    string Row(int room) => string.Join(" ", new[] { 0, 6, 12, 18, 24, 30, 36, 42, 60 }.Select(turn =>
    {
        int k = turn / 6;
        int joined = Math.Max(0, Math.Min(k, room - group.Count));
        IEnumerable<SquadSpec> all = group.Concat(Enumerable.Range(0, joined).Select(i => group[i % group.Count] with { Level = group.Min(s => s.Level) }));
        return $"{LairChecks.WorthOf(one, all, k) * 100 / first,4}%";
    }));
    int full = one.Rules.Wild.SquadsPerTier * (place.Tier - 1);
    Console.WriteLine($"{place.Id,-24} tier {place.Tier} begins {group.Count}, usual room {full,2}: {Row(full)}   | no more room: {Row(group.Count)}");
}

// Whole games of computer players in the same worlds, with and without 'most'.
foreach ((string name, GameContent content) in games <= 40 ? [] : new[] { ("room for one", one), ("usual room", usual) })
{
    ConcurrentBag<(int Seen, int Beaten, int FirstTurn, int Squads, int Share, int Bands, int Turns, int Lost, int MostEver, bool Won)> all = [];
    ConcurrentBag<string> odd = [];
    Parallel.For(from, from + games, new ParallelOptions { MaxDegreeOfParallelism = 4 }, seed =>
    {
        MapFile map = MapGenerator.Generate(content, new MapSettings(MapSettings.SizeFor(2), Factions.ForGame(content, 2, (ulong)seed)), (ulong)seed);
        if (!map.Sites.Any(site => site.Place == Wallow)) { return; }
        Campaign campaign = map.StartCampaign(content, (ulong)seed, null);
        CampaignState state = campaign.State;
        Dictionary<string, (int Turn, int Squads, int Share)> beaten = [];
        Dictionary<string, int> ever = state.Sites.Where(s => s.Place == Wallow).ToDictionary(s => s.Id, s => 0);
        int bands = 0, lost = 0, mostEver = 0;
        while (state.Winner is null && state.Turn <= Last)
        {
            var before = state.Sites.Where(s => s.Place == Wallow).ToDictionary(s => s.Position, s => (s.Id, s.Owner, Count: s.Guards.Count, Strength: campaign.StrengthOf(s.Guards)));
            foreach (var pair in before.Values) { mostEver = Math.Max(mostEver, pair.Count); if (pair.Count > 0) { ever[pair.Id] = 1; } }
            int turn = state.Turn;
            foreach (CampaignEvent news in CampaignAi.Step(campaign))
            {
                if (news is BandSetOut) { bands++; }
                if (news is BattleResolved { Attacker: >= 0, Defender: Player.Nobody } battle && before.TryGetValue(battle.Target, out var there) && there.Count > 0)
                {
                    if (battle.Outcome == Covenant.Core.Battles.BattleOutcome.AttackerWins) { beaten.TryAdd(there.Id, (turn, there.Count, there.Strength * 100 / first)); }
                    else { lost++; }
                }
            }
        }
        if (content == one && mostEver > 1) { odd.Add($"seed {seed}: {mostEver} squads"); }
        all.Add((ever.Values.Sum(), beaten.Count, beaten.Count == 0 ? 0 : beaten.Values.Min(b => b.Turn), beaten.Count == 0 ? 0 : beaten.Values.Max(b => b.Squads), beaten.Count == 0 ? 0 : (int)beaten.Values.Average(b => b.Share), bands, state.Turn, lost, mostEver, state.Winner is not null));
    });
    var turns = all.Where(a => a.Beaten > 0).Select(a => a.FirstTurn).Order().ToArray();
    Console.WriteLine($"{name}: {all.Count} of {games} worlds have a wallow; {all.Sum(a => a.Seen)} wallows with creatures, {all.Sum(a => a.Beaten)} beaten by players until turn {Last}, attacks that failed {all.Sum(a => a.Lost)}; first time on turn {(turns.Length == 0 ? "-" : $"{turns[0]}/{turns[turns.Length / 2]}/{turns[^1]}")}; "
        + $"most squads ever {all.Max(a => a.MostEver)}; bands of all lairs per world {all.Average(a => a.Bands):F2}; games over {all.Count(a => a.Won)}; average turn at the end {all.Average(a => a.Turns):F1}; strength when beaten {(turns.Length == 0 ? 0 : all.Where(a => a.Beaten > 0).Average(a => a.Share)):F0}% of the first army");
    foreach (string line in odd.Order()) { Console.WriteLine("  ODD " + line); }
}

// An old game with the pack from before, opened with the new one.
string file = Path.Combine(packs, $"old-{from}.save");
int opened = 0, crowded = 0;
for (int seed = from; seed < from + games && opened < 12; seed++)
{
    MapFile map = MapGenerator.Generate(usual, new MapSettings(MapSettings.SizeFor(2), Factions.ForGame(usual, 2, (ulong)seed)), (ulong)seed);
    if (!map.Sites.Any(site => site.Place == Wallow && site.Guards.Count > 0)) { continue; }
    Campaign campaign = map.StartCampaign(usual, (ulong)seed, 0);
    while (campaign.State.Winner is null && (campaign.State.Turn <= 20 || campaign.State.ActivePlayer != 0)) { Go(campaign); }
    if (campaign.State.Winner is not null) { continue; }
    SaveFile.Write(file, map, campaign.State);
    Campaign loaded = SaveFile.Load(file, one).Campaign;
    bool same = loaded.State.Hash() == campaign.State.Hash();
    Site[] wallows = [.. loaded.State.Sites.Where(s => s.Place == Wallow)];
    Dictionary<string, int> before = wallows.ToDictionary(s => s.Id, s => s.Guards.Count);
    string joined = string.Empty;
    while (loaded.State.Winner is null && loaded.State.Turn <= 41)
    {
        Go(loaded);
        foreach (Site s in wallows) { if (s.Owner == Player.Nobody && s.Guards.Count > Math.Max(1, before[s.Id])) { joined += $" {s.Id} has {s.Guards.Count} on turn {loaded.State.Turn}"; } if (s.Guards.Count < before[s.Id]) { before[s.Id] = Math.Max(1, s.Guards.Count); } }
    }
    opened++; crowded += before.Values.Any(c => c > 1) ? 1 : 0;
    Console.WriteLine($"old save of seed {seed}, turn 21 -> {loaded.State.Turn}: same state {same}; joined after that:{(joined.Length == 0 ? " nobody" : joined)}; squads now {string.Join(",", wallows.Select(s => s.Guards.Count))}");
}
Console.WriteLine($"{opened} old saves, {crowded} of them still with more than one squad in a wallow at the end");
    }

    /// <summary>One command, whoever has to give it, and battles by themselves.</summary>
    private static void Go(Campaign campaign)
    {
        if (campaign.State.Pending is not null) { campaign.Execute(new FightAutomatically()); }
        else { CampaignAi.Step(campaign); }
    }
}
