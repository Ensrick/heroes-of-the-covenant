using Covenant.Core.Balance;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>Mercenaries and merchants: where they go, how they walk there, and what they offer.</summary>
public sealed partial class Campaign
{
    /// <summary>
    /// Sends the travellers on their way. Every player is the first host of as many of them as every other. Every merchant sets
    /// out with an artifact, but all of them together with no more than half of those that merchants sell, so that the lairs
    /// keep the others in a world for many players too. Only a new campaign needs this, before the artifacts are hidden.
    /// </summary>
    public void SendTravellers()
    {
        TravellerRules rules = Content.Rules.Travellers;
        int players = State.Players.Count;
        for (int number = 0; number < rules.Bands * players; number++)
        {
            State.Travellers.Add(new Traveller { Kind = TravellerKind.Mercenaries, Host = number % players, Until = rules.First });
        }

        Rng dice = Rng.ForPurpose(State.Seed, "travellers");
        List<string> wares = [.. FreeArtifacts()];

        // When that is not enough for every merchant, chance decides who carries one.
        List<int> carriers = [.. Enumerable.Range(0, rules.Merchants * players)];
        while (carriers.Count > wares.Count / 2)
        {
            carriers.RemoveAt(dice.Next(carriers.Count));
        }

        for (int number = 0; number < rules.Merchants * players; number++)
        {
            string? artifact = carriers.Contains(number) ? wares[dice.Next(wares.Count)] : null;
            wares.Remove(artifact ?? string.Empty);
            State.Travellers.Add(new Traveller { Kind = TravellerKind.Merchant, Host = number % players, Until = rules.First, Artifact = artifact });
        }

        for (int number = 0; number < State.Travellers.Count; number++)
        {
            SetOutFromAfar(State.Travellers[number], Rng.ForPurpose(State.Seed, $"traveller-{number}", State.Turn));
        }
    }

    /// <summary>
    /// The first journey begins on a tile drawn by lot, out of the land that any player knows when the game begins, so that
    /// nobody sees them first. It lies close enough to the place that they go to for them to arrive there in the turn in which
    /// all of them arrive for the first time, at the pace of an army. Where every such tile lies in the land of somebody, they
    /// set out from those that lie farthest from all starts.
    /// </summary>
    private void SetOutFromAfar(Traveller traveller, Rng dice)
    {
        Site? goal = DrawGoal(traveller, dice);
        GridPoint around = goal?.Position ?? State.Starts.FirstOrDefault();
        int legs = Math.Max(1, traveller.Until - State.Turn);
        int[] costs = Pathfinder.CostsTo(Map, around, limit: goal is null ? Pathfinder.Unreachable : legs * Content.Rules.Travellers.March);
        (GridPoint Tile, int Distance)[] tiles = [.. Enumerable.Range(0, costs.Length).Where(index => costs[index] != Pathfinder.Unreachable)
            .Select(index => Map.Grid.PointAt(index)).Select(tile => (tile, State.Starts.Select(start => Map.Grid.Distance(start, tile)).DefaultIfEmpty().Min()))];
        int farthest = tiles.Max(tile => tile.Distance);
        GridPoint[] afar = [.. tiles.Where(tile => tile.Distance > Content.Rules.Sight.Homeland || tile.Distance == farthest).Select(tile => tile.Tile)];
        (traveller.Position, traveller.Goal) = (afar[dice.Next(afar.Length)], goal?.Id);
        if (goal is not null)
        {
            Plan(traveller, Pathfinder.Find(Map, traveller.Position, goal.Position)?.TotalCost ?? 0, firstLeg: State.Turn + 1);
        }
    }

    /// <summary>
    /// When a new turn begins, travellers whose time is up set out for the next player, and everyone on the way walks a part of
    /// it. Those who come to their goal in time arrive there.
    /// </summary>
    private void MoveTravellers()
    {
        TravellerRules rules = Content.Rules.Travellers;
        for (int number = 0; number < State.Travellers.Count; number++)
        {
            Traveller traveller = State.Travellers[number];
            if (traveller.Site is not null && traveller.Until > State.Turn)
            {
                continue;
            }

            Rng dice = Rng.ForPurpose(State.Seed, $"traveller-{number}", State.Turn);
            if (traveller.Site is not null)
            {
                // Whoever has not been hired goes along. The next band is drawn anew where it arrives.
                traveller.Site = null;
                traveller.Squads.Clear();
                traveller.Sets.Clear();
                traveller.Host = NextHost(traveller.Host);
                traveller.Until = State.Turn + dice.Between(rules.RoamLeast, rules.RoamMost);
            }

            Walk(traveller, dice);
        }
    }

    /// <summary>The next player in turn who is still in the game.</summary>
    private int NextHost(int host) =>
        Enumerable.Range(1, State.Players.Count).Select(offset => (host + offset) % State.Players.Count).FirstOrDefault(player => !State.Players[player].IsDefeated, host);

    /// <summary>
    /// A traveller walks on along the cheapest way to their goal, the same as an army's, at the pace that brings them there in
    /// the turn in which they arrive. When they set out, or their host has lost the place on the way, they choose another place
    /// of the host. While the host has none they walk on to where they were going, and only if the host still has none when
    /// their time is up does the next player in turn have the visit. Nobody can stop them, and armies do not block them.
    /// </summary>
    private void Walk(Traveller traveller, Rng dice)
    {
        Site? goal = State.Sites.Find(site => site.Id == traveller.Goal);
        if (goal is null || !IsSettlementOf(goal, traveller.Host))
        {
            Site? other = SettlementsOf(traveller.Host).Length > 0 ? DrawGoal(traveller, dice)
                : traveller.Until <= State.Turn ? ClosestPlaceOfNext(traveller)
                : goal is null ? DrawGoal(traveller, dice)
                : null;
            if (other is not null)
            {
                goal = other;
                Plan(traveller, Pathfinder.Find(Map, traveller.Position, goal.Position)?.TotalCost ?? 0, firstLeg: State.Turn);
            }

            traveller.Goal = goal?.Id;
        }

        if (goal is null)
        {
            // Nobody has a place for them yet. They wait where they are, and try again in the next turn.
            return;
        }

        TravelPath? path = Pathfinder.Find(Map, traveller.Position, goal.Position);
        if (path is not null)
        {
            // The same share of what is left in every turn, and all of it in the last. Counting in long keeps a damaged save harmless.
            long legs = Math.Max(1, (long)traveller.Until - State.Turn + 1);
            long pace = (path.TotalCost + legs - 1) / legs;
            long walked = 0;
            foreach (PathStep step in path.Steps)
            {
                walked += step.Cost;
                if (walked > pace)
                {
                    break;
                }

                traveller.Position = step.Point;
            }
        }

        if (traveller.Position == goal.Position && traveller.Until <= State.Turn && IsSettlementOf(goal, traveller.Host))
        {
            Arrive(traveller, goal, dice);
        }
    }

    /// <summary>
    /// A way that is too long for the time that chance gave them takes as long as it would take an army: they arrive in the turn
    /// in which they could have walked all of it at that pace.
    /// </summary>
    /// <param name="cost">What the whole way costs.</param>
    /// <param name="firstLeg">The turn in which they walk its first part.</param>
    private void Plan(Traveller traveller, int cost, int firstLeg)
    {
        int march = Content.Rules.Travellers.March;
        int legs = Math.Max(1, (cost / march) + (cost % march > 0 ? 1 : 0));
        traveller.Until = Math.Max(traveller.Until, firstLeg + legs - 1);
    }

    /// <summary>
    /// The place that travellers go to: a settlement of the player whom they visit, drawn by lot, so that they are spread over the
    /// whole realm. While that player has none, they go to one of the next player in turn who has, but the visit is still the
    /// host's, who may have a place again when they are due. Null when no player has any.
    /// </summary>
    private Site? DrawGoal(Traveller traveller, Rng dice)
    {
        Site[]? settlements = Enumerable.Range(0, State.Players.Count)
            .Select(offset => SettlementsOf((traveller.Host + offset) % State.Players.Count)).FirstOrDefault(places => places.Length > 0);
        return settlements?[dice.Next(settlements.Length)];
    }

    /// <summary>
    /// When the host has no settlement when travellers are due, the next player in turn who has one has the visit, at the one
    /// that is the cheapest to walk to from where they are: mostly the place that they were walking to, when that player took
    /// it. Null when no player has any.
    /// </summary>
    private Site? ClosestPlaceOfNext(Traveller traveller)
    {
        int[] costs = Pathfinder.CostsFrom(Map, traveller.Position);
        for (int offset = 1; offset < State.Players.Count; offset++)
        {
            int host = (traveller.Host + offset) % State.Players.Count;
            if (SettlementsOf(host).MinBy(site => costs[Map.Grid.IndexOf(site.Position)]) is { } closest)
            {
                traveller.Host = host;
                return closest;
            }
        }

        return null;
    }

    private Site[] SettlementsOf(int player) => [.. State.Sites.Where(site => IsSettlementOf(site, player))];

    /// <summary>Whether travellers would visit a player at a place: a town, village or temple of theirs, while they are in the game.</summary>
    private bool IsSettlementOf(Site site, int player) => site.Owner == player && !State.Players[player].IsDefeated && PlaceOf(site).IsSettled;

    /// <summary>They stay at the place whoever holds it, and only its owner hears of them.</summary>
    private void Arrive(Traveller traveller, Site site, Rng dice)
    {
        (traveller.Site, traveller.Goal, traveller.Until) = (site.Id, null, State.Turn + Content.Rules.Travellers.Stay);
        if (traveller.Kind == TravellerKind.Mercenaries)
        {
            traveller.Squads.AddRange(DrawMercenaries(dice));
        }
        else
        {
            traveller.Artifact ??= TakeFreeArtifact(dice);
            traveller.Sets.AddRange(DrawWares(traveller));
        }

        _events.Add(new TravellerArrived(traveller.Host, site.Id, traveller.Kind, traveller.Until));
    }

    /// <summary>A new band. Mercenaries have the level of creatures who move into a lair close to a start at the same time.</summary>
    private List<Squad> DrawMercenaries(Rng dice)
    {
        UnitDef[] units = [.. Content.Units.Values.Where(unit => unit.Mercenary).OrderBy(unit => unit.Id, StringComparer.Ordinal)];
        int level = Math.Min(1 + (State.Turn / Content.Rules.Wild.TurnsPerLevel), Combat.MaximumLevel);
        return units.Length == 0 ? []
            : [.. Enumerable.Range(0, Content.Rules.Travellers.Squads).Select(_ => Squad.Fresh(Content, State.TakeId(), units[dice.Next(units.Length)].Id, level))];
    }

    /// <summary>
    /// Ids of the artifacts that merchants can sell and that nobody has: no champion carries them, no site holds them, and no
    /// other merchant has them. They are lost, or the world had no lair left for them.
    /// </summary>
    private IEnumerable<string> FreeArtifacts() =>
        Content.Artifacts.Values.Where(artifact => artifact.Price > 0).Select(artifact => artifact.Id).Order(StringComparer.Ordinal)
            .Where(id => !State.Artifacts.Exists(artifact => artifact.Id == id && (artifact.Bearer is not null || artifact.Site is not null))
                && !State.Travellers.Exists(traveller => traveller.Artifact == id));

    /// <summary>A merchant who has nothing to sell takes one of the artifacts that nobody has, if there is one.</summary>
    private string? TakeFreeArtifact(Rng dice)
    {
        string[] free = [.. FreeArtifacts()];
        if (free.Length == 0)
        {
            return null;
        }

        string taken = free[dice.Next(free.Length)];
        State.Artifacts.RemoveAll(artifact => artifact.Id == taken);
        return taken;
    }

    /// <summary>The place of the player whose turn it is, or null if it is somebody else's or does not exist.</summary>
    private Site? OwnPlace(string id) =>
        State.ActivePlayer != Player.Nobody && State.Sites.Find(site => site.Id == id) is { } site && site.Owner == State.ActivePlayer ? site : null;

    private string? Hire(HireMercenary order)
    {
        if (OwnPlace(order.Site) is not { } site)
        {
            return "refusal.not-your-place";
        }

        if (MercenariesAt(site).FirstOrDefault(candidate => candidate.Id == order.Squad) is not { } squad)
        {
            return "refusal.no-mercenary";
        }

        Player player = State.Players[site.Owner];
        int price = WorthOf(squad);
        if (player.Gold < price)
        {
            return "refusal.no-gold";
        }

        Army? host = HostAt(site);
        if (GatheringPoint(site, host) is not { } position)
        {
            return "refusal.army-full";
        }

        player.Gold -= price;
        State.Travellers.ForEach(traveller => traveller.Squads.Remove(squad));
        Army army = Gather(site, host, position, squad);
        _events.Add(new MercenaryHired(site.Owner, site.Id, army.Id, army.Position, squad.Id, squad.Unit));
        return null;
    }

    private string? Buy(BuyArtifact order)
    {
        if (OwnPlace(order.Site) is not { } site)
        {
            return "refusal.not-your-place";
        }

        if (MerchantsAt(site).FirstOrDefault(merchant => merchant.Artifact == order.Artifact) is not { } seller)
        {
            return "refusal.not-for-sale";
        }

        Player player = State.Players[site.Owner];
        int price = Content.Artifacts[order.Artifact].Price;
        if (player.Gold < price)
        {
            return "refusal.no-gold";
        }

        player.Gold -= price;
        seller.Artifact = null;
        State.Artifacts.Add(new Artifact { Id = order.Artifact, Site = site.Id });
        _events.Add(new ArtifactBought(site.Owner, site.Id, order.Artifact));
        if (ArmyAt(site.Position) is { } army)
        {
            TakeArtifacts(army);
        }

        return null;
    }

    private string? Deal(BuyTrade order)
    {
        if (OwnPlace(order.Site) is not { } site)
        {
            return "refusal.not-your-place";
        }

        if (MerchantsAt(site).Count == 0)
        {
            return "refusal.no-merchant";
        }

        Player player = State.Players[site.Owner];
        if (player.TradeDeal > 0)
        {
            return "refusal.has-deal";
        }

        TravellerRules rules = Content.Rules.Travellers;
        if (player.Gold < rules.TradePrice)
        {
            return "refusal.no-gold";
        }

        player.Gold -= rules.TradePrice;
        player.TradeDeal = rules.TradeTurns;
        _events.Add(new TradeImproved(site.Owner, site.Id, rules.TradeTurns));
        return null;
    }
}
