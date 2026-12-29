using Covenant.Content;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Cli;

/// <content>Which paths champions take, and whether any of them is worth more than its price or than another one.</content>
internal sealed partial class CampaignReport
{
    /// <summary>A champion whom a player has from the start, beside everybody else.</summary>
    /// <param name="Path">Id of the path that the champion is on, or null for none.</param>
    /// <param name="Steps">How many steps of it.</param>
    private sealed record HeroAtStart(string Unit, string? Path = null, int Steps = 0);

    private IReadOnlyList<PathDef> Paths => [.. _content.Paths.Values.OrderBy(path => path.Id, StringComparer.Ordinal)];

    /// <summary>
    /// First what computers take in ordinary games, and in games in which all halls stand from the start. Then both players have one more champion of
    /// the same kind. That of one player is on a path, and the other one has squads for its price, or a champion on another path.
    /// </summary>
    private void PrintPaths()
    {
        BuildingDef[] taught = [.. _content.Buildings.Values.Where(building => building.Paths is not null)];
        string[] halls = [.. taught.SelectMany(building => _content.NeededFor(building, [])).Where(building => !_content.IsAcademy(building)).Select(building => building.Id).Distinct()];
        string[] academies = [.. halls, .. taught.Select(building => building.Id).Except(halls)];
        foreach ((string start, string[]? opening) in ((string, string[]?)[])[("an ordinary start", null), ("all halls stand", halls), ("all academies stand", academies)])
        {
            foreach ((string name, Func<int, MapFile> worldOf) in WorldsForStudies().Where(world => IsWanted($"paths taken, {start}, {world.Name}")))
            {
                PrintTaken($"paths taken, {start}, {name}", worldOf, opening);
            }
        }

        int price = _content.Rules.Paths.Price;
        Console.WriteLine($"Both players begin with one more champion of the same kind and level {_content.Rules.Paths.Level}, whose path is all that differs. Whoever is on none has squads for its price instead. "
            + "A path should win 45 to 55 of 100, and against another one no more than 55. The rows without any path say what chance and the squads alone make of the same games.");
        foreach ((string name, Func<int, MapFile> worldOf) in WorldsForStudies())
        {
            foreach (string unit in Paths.Select(path => path.Units[^1]).Distinct())
            {
                PrintDuels($"{_content.Units[unit].Name} without a path against the same, {name}", worldOf, new Handicap(Hero: new(unit), OtherHero: new(unit)));
                PrintDuels($"{_content.Units[unit].Name} without a path against squads, {name}", worldOf, new Handicap(Hero: new(unit), OtherHero: new(unit), Compensation: price));
            }

            foreach (PathDef path in Paths)
            {
                foreach (int steps in ((int[])[1, path.Steps.Count]).Distinct())
                {
                    PrintDuels($"{path.Name} {steps} against squads, {name}", worldOf, new Handicap(Hero: new(path.Units[^1], path.Id, steps), OtherHero: new(path.Units[^1]), Compensation: price));
                }

                foreach (PathDef other in Paths.Where(other => other.Units.Contains(path.Units[^1]) && string.CompareOrdinal(path.Id, other.Id) < 0))
                {
                    PrintDuels($"{path.Name} against {other.Name}, {name}", worldOf, new Handicap(
                        Hero: new(path.Units[^1], path.Id, path.Steps.Count), OtherHero: new(path.Units[^1], other.Id, other.Steps.Count)));
                }
            }

            PrintDuels($"never takes a path, {name}", worldOf, new Handicap(Takes: _ => false));
            PrintDuels($"never takes a path, all academies stand, {name}", worldOf, new Handicap(Takes: _ => false, Opening: academies, Against: academies));
        }
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(string, int, int, int), byte> Seen = new();

    private void Tell(Campaign campaign, int game, int player)
    {
        CampaignState state = campaign.State;
        Site[] towns = [.. state.Sites.Where(site => site.Owner == player)];
        bool Has(string id) => Array.Exists(towns, site => site.Buildings.Contains(id));
        bool hasGold = campaign.GoldOf(player) is >= 400;
        bool isOffered = Array.Exists(towns, site => campaign.OffersAt(site).Any(_content.IsAcademy));
        Army[] armies = [.. state.Armies.Where(army => army.Owner == player)];
        bool hasChampion = armies.Any(army => army.Squads.Exists(squad => _content.Units[squad.Unit].Role == UnitRole.Champion && squad.Level >= 3 && squad.Id != state.Players[player].Lord));
        string offers = string.Join(" ", towns.SelectMany(site => campaign.OffersAt(site)).Count() is var open && open == 0 ? "nothing to build" : open < 5 ? "1 to 4 things to build" : "5 or more things to build");
        Say(true, " 0 plays");
        Say(Has("base:warriors-hall-2"), " 1 hall of warriors II");
        Say(Has("base:thieves-hall-2"), " 1 hall of thieves II");
        Say(Has("base:mages-tower-2"), " 1 tower of mages II");
        Say(Has("base:warriors-hall-2") && Has("base:mages-tower-2"), " 2 warriors and mages both II");
        Say(Has("base:thieves-hall-2") && Has("base:mages-tower-2"), " 2 thieves and mages both II");
        Say(Has("base:monument") || Has("base:shared-hall"), " 3 the main building of two guilds");
        Say(isOffered, " 4 an academy could be begun");
        Say(isOffered && hasChampion, " 4 and there is a champion of level 3 besides the lord");
        Say(Has("base:magic-academy") || Has("base:shared-academy"), " 5 an academy");
        Say(Has("base:warriors-hall-3") || Has("base:thieves-hall-3") || Has("base:mages-tower-3"), " 6 a third hall");
        Say(hasGold, " 7 400 gold or more left after the turn");
        Say(hasGold, $" 8 400 gold or more left, {offers}");
        Say(hasGold && isOffered, " 9 400 gold or more left, and an academy could be begun");
        Say(hasGold && isOffered && hasChampion, " 9 the same, and there is a champion of level 3 besides the lord");

        void Say(bool isTrue, string fact)
        {
            if (isTrue)
            {
                Seen.TryAdd((fact, game, player, state.Turn), 0);
            }
        }
    }

    private void PrintTaken(string row, Func<int, MapFile> worldOf, string[]? opening)
    {
        List<PathTaken>[] taken = new List<PathTaken>[games];
        (int Built, int Ended, int Champions)[] counted = new (int, int, int)[games];
        Parallel.For(0, games, Threads, game =>
        {
            Campaign campaign = worldOf(game).StartCampaign(_content, (ulong)game, humanStart: null);
            CampaignState state = campaign.State;
            foreach (Site capital in state.Sites.Where(site => site.Owner != Player.Nobody && opening is not null))
            {
                capital.Buildings.Clear();
                capital.Buildings.AddRange(opening!);
            }

            taken[game] = [];
            HashSet<int> champions = [];
            while (state.Winner is null && state.Turn <= LastTurn)
            {
                int mover = state.ActivePlayer;
                IReadOnlyList<CampaignEvent> events = CampaignAi.PlayTurn(campaign);
                if (mover != Player.Nobody)
                {
                    Tell(campaign, game, mover);
                }

                foreach (CampaignEvent happened in events)
                {
                    switch (happened)
                    {
                        case PathTaken begun:
                            taken[game].Add(begun);
                            break;
                        case PathEnded:
                            counted[game].Ended++;
                            break;
                        case BuildingBegan { Building: { } building } when _content.IsAcademy(_content.Buildings[building]):
                            counted[game].Built++;
                            break;
                    }
                }

                champions.UnionWith(state.Armies.Where(army => army.Owner != Player.Nobody).SelectMany(army => army.Squads)
                    .Where(squad => _content.Units[squad.Unit].Role == UnitRole.Champion && squad.Level >= _content.Rules.Paths.Level).Select(squad => squad.Id));
            }

            counted[game].Champions = champions.Count;
        });

        foreach (IGrouping<string, (string, int, int, int)> fact in Seen.Keys.GroupBy(key => key.Item1).OrderBy(fact => fact.Key, StringComparer.Ordinal))
        {
            int[] first = [.. fact.GroupBy(key => (key.Item2, key.Item3)).Select(player => player.Min(key => key.Item4)).Order()];
            Console.WriteLine($"    {fact.Key}: {first.Length} of {2 * games} players, for the first time on turn {first[first.Length / 2]} in the middle, {fact.Count()} turns of players");
        }

        Seen.Clear();
        PathTaken[] all = [.. taken.SelectMany(game => game)];
        Console.WriteLine($"{row}: {all.Length} in {games} games of two computer players, {100d * taken.Count(game => game.Count > 0) / games:F0}% of the games with one, {counted.Sum(game => game.Ended)} came to nothing, "
            + $"{counted.Sum(game => game.Champions)} champions of level {_content.Rules.Paths.Level} or above, {counted.Sum(game => game.Built)} steps of academies begun");
        foreach (PathDef path in Paths)
        {
            int ofClass = all.Count(begun => _content.Paths[begun.Path].Units[0] == path.Units[0]);
            int count = all.Count(begun => begun.Path == path.Id);
            Console.WriteLine($"  {path.Name,-20}{count,6}{100d * count / Math.Max(1, all.Length),7:F1}% of all{100d * count / Math.Max(1, ofClass),7:F1}% of its class");
        }
    }

    /// <summary>One more champion for a player, who stands with the lord and comes from the capital.</summary>
    private void AddHero(Campaign campaign, int player, HeroAtStart hero)
    {
        Squad squad = Squad.Fresh(campaign.Content, campaign.State.TakeId(), hero.Unit, campaign.Content.Rules.Paths.Level);
        Site capital = campaign.State.Sites.Single(site => site.Owner == player);
        (squad.Path, squad.PathStep, squad.Specialization) = (hero.Path, hero.Steps, Skills[0].Id);
        if (campaign.Content.Units[hero.Unit].Mana > 0)
        {
            squad.HomeTown = capital.Id;
            squad.Taught.AddRange(capital.Buildings.Where(building => campaign.Content.Teaches(campaign.Content.Buildings[building])));
        }

        squad.Mana = campaign.FullMana(player, squad);
        squad.Movement = campaign.Content.Units[hero.Unit].March;
        campaign.ArmyOfLord(player)!.Squads.Add(squad);
    }
}
