using System.Collections.Frozen;
using System.Diagnostics;
using Covenant.Content;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Cli;

/// <summary>
/// Finds out how many players the game can bear, in worlds that grow with their number. Everything runs on a single thread,
/// as it does in the game.
/// </summary>
internal sealed class ScaleReport(GameContent content, int turns)
{
    public void Print(IReadOnlyList<int> sizes)
    {
        Console.WriteLine($"Random worlds for more and more players, played by the computer up to turn {turns}. A turn is that of one player, and a round those of everyone.");
        Console.WriteLine("Between two steps, like a march or a battle, the game can draw a picture. So the longest step says how long it stands still at worst.");
        Console.WriteLine("The save is as it looks in the end, and the memory is what the running game takes then, with the world and what everyone knows of it.");
        Console.WriteLine($"{"players",7}{"tiles",7}{"new world",12}{"a turn",10}{"longest",10}{"a step",10}{"a round",10}{"save",10}{"to save",10}{"to load",10}{"memory",10}");

        // The first game also pays for the start of the program.
        Play(2, seed: 0);
        foreach (int players in sizes)
        {
            GameContent before = content with
            {
                Rules = content.Rules with
                {
                    Trade = content.Rules.Trade with { RawPrice = 0 },
                    Travellers = content.Rules.Travellers with { Trade = content.Rules.Travellers.Trade with { RawPrice = 0 } },
                },
                Places = content.Places.ToFrozenDictionary(place => place.Key, place => place.Value.Kind != PlaceKind.Hamlet ? place.Value : place.Value with
                {
                    Yields = place.Value.Yields.Each(amount => amount / 2),
                    Raw = place.Value.Raw is { } raw ? raw with { Income = raw.Income / 2, Yields = raw.Yields.Each(amount => amount / 2) } : null,
                }),
            };
            ScaleReport old = new(before, turns);
            for (ulong seed = 1; seed <= 12; seed++)
            {
                Console.WriteLine($"world {seed} before {(seed % 2 == 0 ? old.Play(players, seed) : "")}");
                Console.WriteLine($"world {seed} after  {Play(players, seed)}");
                Console.WriteLine($"world {seed} before {(seed % 2 == 1 ? old.Play(players, seed) : "")}");
            }
        }
    }

    private string Play(int players, ulong seed)
    {
        long before = GC.GetTotalMemory(forceFullCollection: true);
        int size = MapSettings.SizeFor(players);
        Stopwatch watch = Stopwatch.StartNew();
        MapFile map;
        try
        {
            map = MapGenerator.Generate(content, new MapSettings(size, Factions.ForGame(content, players, seed)), seed);
        }
        catch (InvalidOperationException)
        {
            // So many players do not fit into the largest world. The rest of the rows still say how far the game goes.
            return $"{players,7}{size,7}{"no fair world",16}";
        }

        TimeSpan making = watch.Elapsed;

        // A save needs a human player. The computer plays for them too, and fights their battles automatically.
        Campaign campaign = map.StartCampaign(content, seed, humanStart: 0);
        List<TimeSpan> spent = [];
        TimeSpan longestStep = TimeSpan.Zero;
        watch.Restart();
        while (campaign.State.Winner is null && campaign.State.Turn <= turns)
        {
            TimeSpan start = watch.Elapsed;
            int player = campaign.State.ActivePlayer;
            do
            {
                TimeSpan begun = watch.Elapsed;
                _ = campaign.IsHumanAttacked ? campaign.Execute(new FightAutomatically()).Events : CampaignAi.Step(campaign);
                longestStep = watch.Elapsed - begun > longestStep ? watch.Elapsed - begun : longestStep;
            }
            while (campaign.State.Winner is null && campaign.State.ActivePlayer == player);
            spent.Add(watch.Elapsed - start);
        }

        TimeSpan playing = watch.Elapsed;
        string file = Path.GetTempFileName();
        watch.Restart();
        SaveFile.Write(file, map, campaign.State);
        TimeSpan saving = watch.Elapsed;
        long length = new FileInfo(file).Length;
        watch.Restart();
        SaveFile.Load(file, content);
        TimeSpan loading = watch.Elapsed;
        File.Delete(file);
        long memory = GC.GetTotalMemory(forceFullCollection: true) - before;
        GC.KeepAlive(campaign);
        return $"{players,7}{size,7}{Seconds(making),12}{Seconds(playing / spent.Count),10}{Seconds(spent.Max()),10}{Seconds(longestStep),10}{Seconds(playing / (campaign.State.Turn - 1)),10}"
            + $"{Megabytes(length),10}{Seconds(saving),10}{Seconds(loading),10}{Megabytes(memory),10}";

        static string Seconds(TimeSpan time) => $"{time.TotalSeconds:F3} s";
        static string Megabytes(long bytes) => $"{bytes / 1048576.0:F1} MB";
    }
}
