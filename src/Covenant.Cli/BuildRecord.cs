using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Cli;

/// <summary>What players build in one campaign, when they first have something out of it, and how much gold they do not use.</summary>
internal sealed class BuildRecord(GameContent content, Campaign campaign)
{
    /// <summary>On these turns it looks at the gold and the buildings of everybody.</summary>
    public static readonly int[] Moments = [5, 10, 15, 20, 30, 40];

    private readonly int _players = campaign.State.Players.Count;
    private readonly HashSet<string>[] _first = [.. campaign.State.Players.Select((_, player) => campaign.State.Sites.Where(site => site.Owner == player).SelectMany(site => site.Buildings).ToHashSet())];
    private readonly int[] _firstSpells = [.. campaign.State.Players.Select((_, player) => campaign.SpellsOf(player).Count)];

    /// <summary>What a player can have for the first time.</summary>
    public enum First
    {
        /// <summary>Anything that was built in the game.</summary>
        Building,

        /// <summary>A squad that nobody could recruit in the beginning.</summary>
        NewTroops,

        /// <summary>One that needs a building of the third tier or above.</summary>
        HeavyTroops,

        /// <summary>One that comes by magic.</summary>
        Creatures,

        Spells,

        /// <summary>The last of three buildings in which followers work.</summary>
        LastOfAnIndustry,

        /// <summary>A village that has become a town.</summary>
        Growth,

        /// <summary>A building that makes better weapons, armour, bows or arrows.</summary>
        Workshop,

        /// <summary>A squad that got something better in one of those.</summary>
        BetterGear,
    }

    /// <summary>The turn on which each player had each of these, or 0.</summary>
    public Dictionary<First, int[]> Firsts { get; } = Enum.GetValues<First>().ToDictionary(first => first, _ => new int[campaign.State.Players.Count]);

    /// <summary>Gold of each player at the end of their turn, buildings that they have built until then, and how many are not ready yet. Null once the game is over for them.</summary>
    public (int Gold, int Built, int UnderWay)?[,] States { get; } = new (int, int, int)?[Moments.Length, campaign.State.Players.Count];

    /// <summary>What everybody has on these turns: the strength of all armies and guards, and the gold that they earn before upkeep.</summary>
    public (int Strength, int Income)[,] Standing { get; } = new (int, int)[Moments.Length, campaign.State.Players.Count];

    /// <summary>All the gold that lay around at the end of a turn, and in how many turns.</summary>
    public (long Gold, int Turns)[] Unused { get; } = new (long, int)[campaign.State.Players.Count];

    public int[] Built { get; } = new int[campaign.State.Players.Count];

    /// <summary>The most buildings that each player had under way at once.</summary>
    public int[] MostUnderWay { get; } = new int[campaign.State.Players.Count];

    /// <param name="turn">When these events happened.</param>
    /// <param name="mover">Who has just had their turn.</param>
    public void Watch(int turn, int mover, IEnumerable<CampaignEvent> events)
    {
        foreach (CampaignEvent happened in events)
        {
            switch (happened)
            {
                case BuildingFinished finished:
                    // It stands when the turn of its owner begins, which may be the first of the next round.
                    Built[finished.Player]++;
                    Note(First.Building, finished.Player, campaign.State.Turn);
                    if (content.Buildings[finished.Building] is { Pays: true } building && content.WayTo(building).Count > 2)
                    {
                        Note(First.LastOfAnIndustry, finished.Player, campaign.State.Turn);
                    }

                    if (content.Buildings[finished.Building].Crafts is not null)
                    {
                        Note(First.Workshop, finished.Player, campaign.State.Turn);
                    }

                    break;
                case KitImproved improved:
                    Note(First.BetterGear, improved.Player);
                    break;
                case SettlementGrew grown:
                    Note(First.Growth, grown.Player, campaign.State.Turn);
                    break;
                case SquadRecruited recruited when content.Units[recruited.Unit] is { Building: { } needed } unit:
                    if (unit.Role == UnitRole.Creature)
                    {
                        Note(First.Creatures, recruited.Player);
                    }
                    else if (!_first[recruited.Player].Contains(needed))
                    {
                        Note(First.NewTroops, recruited.Player);
                        if (content.Buildings[needed].Tier > 2)
                        {
                            Note(First.HeavyTroops, recruited.Player);
                        }
                    }

                    break;
                default:
                    break;
            }
        }

        if (mover == Player.Nobody || campaign.State.Players[mover].IsDefeated)
        {
            return;
        }

        if (campaign.SpellsOf(mover).Count > _firstSpells[mover])
        {
            Note(First.Spells, mover);
        }

        int gold = campaign.State.Players[mover].Gold;
        Unused[mover] = (Unused[mover].Gold + gold, Unused[mover].Turns + 1);
        int underWay = campaign.State.Sites.Where(site => site.Owner == mover).Sum(site => site.UnderWay.Count);
        MostUnderWay[mover] = Math.Max(MostUnderWay[mover], underWay);
        int moment = Array.IndexOf(Moments, turn);
        if (moment < 0)
        {
            return;
        }

        States[moment, mover] = (gold, Built[mover], underWay);
        for (int player = 0; player < _players; player++)
        {
            Standing[moment, player] = (
                campaign.State.Armies.Where(army => army.Owner == player).Sum(army => campaign.StrengthOf(army.Squads)) + campaign.State.Sites.Where(site => site.Owner == player).Sum(site => campaign.StrengthOf(site.Guards)),
                campaign.IncomeOf(player));
        }

        void Note(First first, int player, int? when = null) => Firsts[first][player] = Firsts[first][player] == 0 ? when ?? turn : Firsts[first][player];
    }
}
