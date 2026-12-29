using Covenant.Content;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Cli;

/// <content>What champions study at schools, how much stronger that makes them, and what a school is worth.</content>
internal sealed partial class CampaignReport
{
    /// <summary>The turn on which the champions are compared.</summary>
    private const int Compared = 40;

    /// <summary>
    /// Ordinary games between computer players, once with schools and once without, in the same worlds. The heroes of turn <see cref="Compared"/> are
    /// compared with themselves without what they have studied, because the two games are not the same any more by then. At last one of the players
    /// has no schools and the other one does.
    /// </summary>
    private void PrintStudies()
    {
        BuildingDef[] schools = [.. _content.Buildings.Values.Where(building => building.IsSchool).OrderBy(building => building.Id, StringComparer.Ordinal)];
        foreach ((string name, Func<int, MapFile> worldOf) in WorldsForStudies())
        {
            foreach (bool hasSchools in ((bool[])[false, true]).Where(hasSchools => IsWanted($"{(hasSchools ? "with" : "without")} schools, {name}")))
            {
                Studied[] results = new Studied[games];
                Parallel.For(0, games, Threads, game => results[game] = PlayWithStudies(worldOf(game), (ulong)game, hasSchools));
                (Squad Hero, int Now, int Before)[] heroes = [.. results.SelectMany(result => result.Heroes)];
                Console.WriteLine($"{(hasSchools ? "with" : "without")} schools, {name}: {games} games between two computer players, up to turn {LastTurn}. They end on turn {Spread(results.Select(result => result.End), "")}, {heroes.Length / (2d * games):F2} heroes for each player on turn {Compared}, "
                    + $"level {Middle(heroes.Select(hero => hero.Hero.Level))}, strength {Middle(heroes.Select(hero => hero.Now))}, skills {heroes.Select(hero => hero.Hero.Skills.Count + hero.Hero.Studied.Count + 1).DefaultIfEmpty().Average():F1}, "
                    + $"strength of the armies on turn {Compared} {Middle(results.SelectMany(result => result.Armies))}");
                if (!hasSchools)
                {
                    continue;
                }

                (string Skill, int Rank)[] begun = [.. results.SelectMany(result => result.Begun)];
                Console.WriteLine($"  Each player began {begun.Length / (2d * games):F2} times to study, and {Percent(results.Sum(result => result.Ended), begun.Length)} of that came to nothing. {Percent(results.Sum(result => result.Students), 2 * games)} of the players had anybody study.");
                Console.WriteLine("  Players who have built " + string.Join(", ", schools.Select(school => $"{school.Name} {Percent(results.Sum(result => result.Built.Count(built => built.Building == school.Id)), 2 * games)}"
                    + $" (turn {Middle(results.SelectMany(result => result.Built).Where(built => built.Building == school.Id).Select(built => built.Turn))})")) + ".");
                Console.WriteLine("  Studied " + string.Join(", ", Skills.Select(skill => $"{skill.Name} {Percent(begun.Count(study => study.Skill == skill.Id), begun.Length)}")) + ".");
                Console.WriteLine("  By guild " + string.Join(", ", schools.GroupBy(school => school.District).Select(guild => $"{_content.Districts[guild.Key].Name} {Percent(begun.Count(study => guild.Any(step => step.Studies?.Contains(study.Skill) == true)), begun.Length)}")) + ".");
                Console.WriteLine($"  Heroes on turn {Compared} who have studied {Percent(heroes.Count(hero => hero.Hero.Studied.Count > 0), heroes.Length)}, more than two ranks {Percent(heroes.Count(hero => hero.Hero.Studied.Count > 2), heroes.Length)}, "
                    + $"more than a fifth stronger by it {Percent(heroes.Count(hero => hero.Now * 5L > hero.Before * 6L), heroes.Length)}, at most stronger by {heroes.Select(hero => (hero.Now * 100 / Math.Max(1, hero.Before)) - 100).DefaultIfEmpty().Max()}%.");
            }

            PrintDuels($"never builds a school, {name}", worldOf, new Handicap(Builds: building => !building.IsSchool));
        }

        static string Percent(int part, int whole) => $"{100d * part / Math.Max(1, whole):F1}%";

        static string Middle(IEnumerable<int> numbers) => numbers.Order().ToArray() is { Length: > 0 } sorted ? $"{sorted[sorted.Length / 2]}" : "none";
    }

    /// <summary>
    /// Both capitals begin with all steps of the hall of a guild. In that of one player its school stands as well, and the other player has squads
    /// for the same gold. That says what a school is worth, but not what becomes of those who study. So in other rows both begin with the same
    /// schools, and one of the players never has anybody study and never builds another one, because by their numbers nothing there is worth anything.
    /// </summary>
    private void PrintSchools()
    {
        BuildingDef[] schools = [.. _content.Buildings.Values.Where(building => building.IsSchool)];
        Console.WriteLine("One player begins with a school, and the other one with squads for the same gold. Both have the hall of its guild with all steps. More than 58 or less than 45 of 100 would be too much.");
        foreach (IGrouping<string, BuildingDef> guild in schools.GroupBy(building => building.District).OrderBy(guild => guild.Key, StringComparer.Ordinal))
        {
            foreach (int steps in (int[])[1, 3])
            {
                BuildingDef[] school = [.. guild.OrderBy(building => building.Tier).Take(steps)];
                BuildingDef[] needed = [.. guild.SelectMany(building => _content.NeededFor(building, [])).Where(building => !building.IsSchool).Distinct()];
                foreach ((string name, Func<int, MapFile> worldOf) in WorldsForStudies())
                {
                    PrintDuels($"begins with {school[^1].Name}, {name}", worldOf, new Handicap(
                        Opening: [.. needed.Concat(school).Select(building => building.Id)], Against: [.. needed.Select(building => building.Id)], Compensation: school.Sum(building => building.Price)));
                }
            }
        }

        Console.WriteLine("Both players begin with the same schools and halls, and one of them never has anybody study. If studying is a fair choice, that player wins about half.");
        GameContent without = _content with { Rules = _content.Rules with { Opponent = _content.Rules.Opponent with { StudyWorth = 0 } } };
        foreach ((string which, BuildingDef[] own) in schools.GroupBy(building => building.District).OrderBy(guild => guild.Key, StringComparer.Ordinal)
            .Select(guild => (guild.MinBy(building => building.Tier)!.Name, guild.ToArray())).Prepend(("all schools", schools)))
        {
            string[] standing = [.. own.SelectMany(building => _content.WayTo(building)).Select(building => building.Id).Distinct()];
            foreach ((string name, Func<int, MapFile> worldOf) in WorldsForStudies())
            {
                PrintDuels($"never studies, {which}, {name}", worldOf, new Handicap(Content: without, Opening: standing, Against: standing));
            }
        }
    }

    private IEnumerable<(string Name, Func<int, MapFile> WorldOf)> WorldsForStudies() =>
        [.. MapFile.LoadAll(_content, packs).Select(map => (map.Name, Mirrored(map))), ("random worlds", RandomWorld)];

    /// <summary>Gives a player these buildings in the capital, and squads who join there for about this much gold. What is left over is gold.</summary>
    private static void Reinforce(Campaign campaign, int player, IReadOnlyList<string> buildings, int gold)
    {
        CampaignState state = campaign.State;
        Site capital = state.Sites.Single(site => site.Owner == player);
        UnitDef[] troops = [.. campaign.RecruitableTroops(capital).Where(unit => unit.Role != UnitRole.Champion && unit.Mana == 0).OrderByDescending(unit => unit.Price).ThenBy(unit => unit.Id, StringComparer.Ordinal)];
        capital.Buildings.Clear();
        capital.Buildings.AddRange(buildings);
        while (Array.Find(troops, unit => unit.Price <= gold) is { } next)
        {
            Squad squad = Squad.Fresh(campaign.Content, state.TakeId(), next.Id, level: 1);
            squad.Movement = next.March;
            state.Armies.Find(army => army.Owner == player)!.Squads.Add(squad);
            gold -= next.Price;
        }

        campaign.GiveGold(player, campaign.GoldOf(player) + gold);
    }

    private Studied PlayWithStudies(MapFile map, ulong seed, bool hasSchools)
    {
        Campaign campaign = map.StartCampaign(_content, seed, humanStart: null);
        CampaignState state = campaign.State;
        Studied result = new();
        HashSet<int> students = [];
        while (state.Winner is null && state.Turn <= LastTurn)
        {
            (int turn, int mover) = (state.Turn, state.ActivePlayer);
            if (mover != Player.Nobody && turn == Compared)
            {
                foreach (Squad hero in campaign.ChampionsOf(mover))
                {
                    Squad before = hero.Copy();
                    before.Studied.Clear();
                    result.Heroes.Add((hero.Copy(), campaign.StrengthOf([hero]), campaign.StrengthOf([before])));
                }

                result.Armies.Add(StrengthOf(campaign, mover));
            }

            foreach (CampaignEvent happened in CampaignAi.PlayTurn(campaign, hasSchools ? null : building => !building.IsSchool))
            {
                switch (happened)
                {
                    case StudyBegan began:
                        result.Begun.Add((began.Skill, 0));
                        students.Add(began.Player);
                        break;
                    case StudyEnded:
                        result.Ended++;
                        break;
                    case BuildingBegan { Building: { } building } work when _content.Buildings[building].IsSchool && !result.Built.Exists(built => built.Building == building && built.Player == work.Player):
                        result.Built.Add((building, turn, work.Player));
                        break;
                }
            }
        }

        (result.End, result.Students) = (state.Turn, students.Count);
        return result;
    }

    private sealed class Studied
    {
        public List<(Squad Hero, int Now, int Before)> Heroes { get; } = [];

        public List<int> Armies { get; } = [];

        public List<(string Skill, int Rank)> Begun { get; } = [];

        public List<(string Building, int Turn, int Player)> Built { get; } = [];

        public int Ended { get; set; }

        public int Students { get; set; }

        public int End { get; set; }
    }
}
