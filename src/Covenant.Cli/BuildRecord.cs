using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Cli;

/// <summary>What players build in one campaign, when they first have something out of it, and how much gold they do not use.</summary>
/// <param name="campaign">As it begins. The record does not keep it, because a report has the records of hundreds of games, and each of these is large.</param>
internal sealed class BuildRecord(GameContent content, Campaign campaign)
{
    /// <summary>On these turns it looks at the gold and the buildings of everybody.</summary>
    public static readonly int[] Moments = [5, 10, 15, 20, 30, 40];

    private readonly int _players = campaign.State.Players.Count;
    private readonly HashSet<string>[] _first = [.. campaign.State.Players.Select((_, player) => campaign.State.Sites.Where(site => site.Owner == player).SelectMany(site => site.Buildings).ToHashSet())];
    private readonly int[] _firstSpells = [.. campaign.State.Players.Select((_, player) => SpellsTaughtBy(content, campaign, player))];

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

    /// <summary>What everybody has on these turns: the strength of all armies and guards, the gold that they earn before upkeep, and their hamlets.</summary>
    public (int Strength, int Income, int Hamlets)[,] Standing { get; } = new (int, int, int)[Moments.Length, campaign.State.Players.Count];

    /// <summary>
    /// The first building with which each player could have worked up raw goods that nobody worked up yet, on the first turn on which they
    /// could have begun one. Of several it is the one that pays back first. Null for whoever never could.
    /// </summary>
    public Investment?[] FirstForRawGoods { get; } = new Investment?[campaign.State.Players.Count];

    /// <summary>The first such building that each player did begin.</summary>
    public Investment?[] FirstBegunForRawGoods { get; } = new Investment?[campaign.State.Players.Count];

    /// <summary>All the gold that lay around at the end of a turn, and in how many turns.</summary>
    public (long Gold, int Turns)[] Unused { get; } = new (long, int)[campaign.State.Players.Count];

    public int[] Built { get; } = new int[campaign.State.Players.Count];

    /// <summary>The most buildings that each player had under way at once.</summary>
    public int[] MostUnderWay { get; } = new int[campaign.State.Players.Count];

    /// <summary>What can be made out of raw goods, and by those who work somewhere.</summary>
    private static readonly Func<int, Goods, int>[] Products = [(gold, _) => gold, (_, goods) => goods.Food, (_, goods) => goods.Drink, (_, goods) => goods.Armaments, (_, goods) => goods.Crystal];

    /// <summary>A building, and what its owner has more every turn once it stands, with whoever would come to work there.</summary>
    public sealed record Investment(int Turn, int Price, int Gain)
    {
        /// <summary>For how many turns it has to stand until it has earned its price. Null when it never does.</summary>
        public int? PaysBackIn => Gain <= 0 ? null : (Price + Gain - 1) / Gain;
    }

    /// <param name="campaign">The one that this record is about.</param>
    /// <param name="turn">When these events happened.</param>
    /// <param name="mover">Who has just had their turn.</param>
    public void Watch(Campaign campaign, int turn, int mover, IEnumerable<CampaignEvent> events)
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
                    if (!unit.TakesFollower)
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

        if (SpellsTaughtBy(content, campaign, mover) > _firstSpells[mover])
        {
            Note(First.Spells, mover);
        }

        WatchRawGoods(campaign, turn, mover, events);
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
                campaign.IncomeOf(player),
                campaign.State.Sites.Count(site => site.Owner == player && campaign.PlaceOf(site).Kind == PlaceKind.Hamlet));
        }

        void Note(First first, int player, int? when = null) => Firsts[first][player] = Firsts[first][player] == 0 ? when ?? turn : Firsts[first][player];
    }

    /// <summary>How many spells of their faith somebody could know who came from any town of a player.</summary>
    private static int SpellsTaughtBy(GameContent content, Campaign campaign, int player) => content.SpellsOf(campaign.State.Players[player].Faction.Faith)
        .Count(spell => spell.Building is not { } building || campaign.State.Sites.Exists(site => site.Owner == player && site.Buildings.Contains(building)));

    private void WatchRawGoods(Campaign campaign, int turn, int player, IEnumerable<CampaignEvent> events)
    {
        foreach (BuildingBegan began in FirstBegunForRawGoods[player] is null ? events.OfType<BuildingBegan>().Where(began => began.Player == player && began.Building is not null) : [])
        {
            Site town = campaign.State.Sites.Single(site => site.Id == began.Site);
            BuildingDef building = content.Buildings[began.Building!];
            int place = town.UnderWay.FindIndex(work => work.Building == building.Id);
            if (town.Owner == player && place >= 0 && WorksUpMore(campaign, town, building))
            {
                // What it adds is what there would be without it, less what there is.
                Construction work = town.UnderWay[place];
                town.UnderWay.RemoveAt(place);
                FirstBegunForRawGoods[player] ??= ValueOf(town, building);
                town.UnderWay.Insert(place, work);
            }
        }

        FirstForRawGoods[player] ??= FirstBegunForRawGoods[player] ?? campaign.State.Sites.Where(site => site.Owner == player && campaign.PlaceOf(site).Ceiling > 0)
            .SelectMany(town => campaign.OffersAt(town).Where(building => WorksUpMore(campaign, town, building)), ValueOf).MinBy(offer => offer.PaysBackIn ?? int.MaxValue);

        Investment ValueOf(Site town, BuildingDef building) => new(turn, building.Price, campaign.NetIncomeOnceBuilt(town, building) - campaign.NetIncomeOnceBuilt(player));
    }

    /// <summary>Whether raw goods come to a town out of which this building makes something that nothing else makes of them there, not even what is under way.</summary>
    private static bool WorksUpMore(Campaign campaign, Site town, BuildingDef building)
    {
        BuildingDef[] others = [.. campaign.BuildingsAt(town).Concat(campaign.UnderWayAt(town)).Where(other => other != building)];
        Func<int, Goods, int>[] made = [.. Products.Where(product => Makes(building, product) && !Array.Exists(others, other => Makes(other, product)))];
        return made.Length > 0 && campaign.State.Sites.Exists(hamlet => hamlet.Owner == town.Owner && campaign.PlaceOf(hamlet).Raw is { } raw
            && Array.Exists(made, product => product(raw.Income, raw.Yields) > 0) && campaign.MarketOf(hamlet) == town);

        static bool Makes(BuildingDef building, Func<int, Goods, int> product) => product(building.IncomePerWorker, building.YieldsPerWorker) > 0;
    }
}
