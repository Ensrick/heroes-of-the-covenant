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
    /// keep the others in a world for many players too. Whatever else they offer they have from the beginning as well. Only a
    /// new campaign needs this, before the artifacts are hidden.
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
            Rng luck = Rng.ForPurpose(State.Seed, $"traveller-{number}", State.Turn);
            SetOutFromAfar(State.Travellers[number], luck);
            Stock(State.Travellers[number], luck);
        }
    }

    /// <summary>
    /// Bands had nobody with them on the road in games that were saved before armies could deal with them there. Whoever goes on
    /// with such a game must not find an empty band.
    /// </summary>
    public void FillBands()
    {
        for (int number = 0; number < State.Travellers.Count; number++)
        {
            if (State.Travellers[number] is { Kind: TravellerKind.Mercenaries, Site: null, Squads.Count: 0 } band)
            {
                Stock(band, Rng.ForPurpose(State.Seed, $"traveller-{number}", State.Turn));
            }
        }
    }

    /// <summary>Everybody whom a band brings, or the weapons and armour that a merchant sells. Nothing of what they had before is left.</summary>
    private void Stock(Traveller traveller, Rng dice)
    {
        traveller.Squads.Clear();
        traveller.Sets.Clear();
        if (traveller.Kind == TravellerKind.Mercenaries)
        {
            traveller.Squads.AddRange(DrawMercenaries(Content.Rules.Travellers.Squads, dice));
        }
        else
        {
            traveller.Sets.AddRange(DrawWares(traveller));
        }
    }

    /// <summary>
    /// Everybody in a band has been hired, so it is gone. A new one sets out at once from as far away as the first ones, where
    /// nobody sees it. It goes to the next player, but if somebody else has hired those who were on their way to one, that
    /// player still gets the visit.
    /// </summary>
    /// <param name="last">The squad that was hired last. It gives the new band luck of its own.</param>
    private void Replace(Traveller band, Squad last)
    {
        if (band.Host == State.ActivePlayer)
        {
            band.Host = NextHost(band.Host);
        }

        Rng dice = Rng.ForPurpose(State.Seed, $"band-{last.Id}", State.Turn);
        (band.Site, band.Goal, band.Until) = (null, null, State.Turn + Content.Rules.Travellers.First - 1);
        Forget(band);
        SetOutFromAfar(band, dice);
        Stock(band, dice);
    }

    /// <summary>
    /// The first journey begins on a tile drawn by lot, out of the land that any player knows when the game begins, and out of
    /// everybody's sight, so that nobody sees them first. It lies close enough to the place that they go to for them to arrive
    /// there in the turn in which all of them arrive for the first time, at the pace of an army. Where every such tile lies in
    /// the land of somebody, they set out from those that lie farthest from all starts.
    /// </summary>
    private void SetOutFromAfar(Traveller traveller, Rng dice)
    {
        Site? goal = DrawGoal(traveller, from: null, dice);
        GridPoint around = goal?.Position ?? State.Starts.FirstOrDefault();
        int legs = Math.Max(1, traveller.Until - State.Turn);
        int[] costs = Pathfinder.CostsTo(Map, around, limit: goal is null ? Pathfinder.Unreachable : legs * Content.Rules.Travellers.March);
        (GridPoint Tile, int Distance)[] tiles = [.. Enumerable.Range(0, costs.Length).Where(index => costs[index] != Pathfinder.Unreachable)
            .Select(index => Map.Grid.PointAt(index)).Select(tile => (tile, State.Starts.Select(start => Map.Grid.Distance(start, tile)).DefaultIfEmpty().Min()))];
        int farthest = tiles.Max(tile => tile.Distance);
        GridPoint[] afar = [.. tiles.Where(tile => tile.Distance > Content.Rules.Sight.Homeland || tile.Distance == farthest).Select(tile => tile.Tile)];
        Lookout[] lookouts = [.. State.Players.Select((_, player) => new Lookout(this, player))];
        afar = Array.FindAll(afar, tile => !Array.Exists(lookouts, lookout => lookout.Sees(tile))) is { Length: > 0 } unseen ? unseen : afar;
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
                traveller.Site = null;
                traveller.Host = NextHost(traveller.Host);
                traveller.Until = State.Turn + dice.Between(rules.RoamLeast, rules.RoamMost);
                Stock(traveller, dice);
                if (traveller.Kind == TravellerKind.Merchant)
                {
                    traveller.Artifact ??= TakeFreeArtifact(dice);
                }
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
    /// their time is up does the next player in turn have the visit. Nobody can stop them, and armies do not block them. On the way to
    /// a tavern they look around, because they are going to be asked there.
    /// </summary>
    private void Walk(Traveller traveller, Rng dice)
    {
        Site? goal = State.Sites.Find(site => site.Id == traveller.Goal);
        if (goal is null || !IsSettlementOf(goal, traveller.Host))
        {
            Site? other = SettlementsOf(traveller.Host).Length > 0 ? DrawGoal(traveller, traveller.Position, dice)
                : traveller.Until <= State.Turn ? ClosestPlaceOfNext(traveller)
                : goal is null ? DrawGoal(traveller, traveller.Position, dice)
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

        Lookout? listener = HostsAt(goal) is null ? null : new(this, goal.Owner);
        if (listener is not null)
        {
            Notice(traveller, goal.Owner, listener);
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
                if (listener is not null)
                {
                    Notice(traveller, goal.Owner, listener);
                }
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
    /// The place that travellers go to: a tavern of the player whom they visit, see <see cref="CampaignView.TavernFor"/>, or else a
    /// settlement of theirs, drawn by lot, so that they are spread over the whole realm. While that player has none, they go to one of
    /// the next player in turn who has, but the visit is still the host's, who may have a place again when they are due. Null when no
    /// player has any.
    /// </summary>
    /// <param name="from">Where they are, or null if that follows from where they go.</param>
    private Site? DrawGoal(Traveller traveller, GridPoint? from, Rng dice)
    {
        Site[]? settlements = Enumerable.Range(0, State.Players.Count)
            .Select(offset => SettlementsOf((traveller.Host + offset) % State.Players.Count)).FirstOrDefault(places => places.Length > 0);

        // The lot is always drawn, so a tavern changes where they go, and nothing else about their luck.
        Site? drawn = settlements?[dice.Next(settlements.Length)];
        return drawn is null ? null : TavernFor(drawn.Owner, from) ?? drawn;
    }

    /// <summary>
    /// When the host has no settlement when travellers are due, the next player in turn who has one has the visit, at a tavern, or
    /// else at the one that is the cheapest to walk to from where they are: mostly the place that they were walking to, when that
    /// player took it. Null when no player has any.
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
                return TavernFor(host, traveller.Position) ?? closest;
            }
        }

        return null;
    }

    private Site[] SettlementsOf(int player) => [.. State.Sites.Where(site => IsSettlementOf(site, player))];

    /// <summary>Whether travellers would visit a player at a place: a town, village or temple of theirs, while they are in the game.</summary>
    private bool IsSettlementOf(Site site, int player) => site.Owner == player && !State.Players[player].IsDefeated && PlaceOf(site).IsSettled;

    /// <summary>
    /// They stay at the place whoever holds it, and only its owner hears of them. They bring whatever nobody has bought on the
    /// road. A merchant with nothing left has found something new. In a tavern they tell what they have seen, and more mercenaries can
    /// wait there for their band.
    /// </summary>
    private void Arrive(Traveller traveller, Site site, Rng dice)
    {
        (traveller.Site, traveller.Goal, traveller.Until) = (site.Id, null, State.Turn + StayAt(site));
        if (traveller.Kind == TravellerKind.Merchant)
        {
            traveller.Artifact ??= TakeFreeArtifact(dice);
            if (traveller.Sets.Count == 0)
            {
                Stock(traveller, dice);
            }
        }

        _events.Add(new TravellerArrived(traveller.Host, site.Id, traveller.Kind, traveller.Until));
        if (HostsAt(site) is { } tavern)
        {
            if (traveller.Kind == TravellerKind.Mercenaries)
            {
                traveller.Squads.AddRange(DrawMercenaries(tavern.Squads, dice));
            }

            Tell(traveller, site);
        }

        Forget(traveller);
    }

    /// <summary>
    /// Squads for a band. Mercenaries have the level of creatures who move into a lair close to a start at the same time. They serve nobody,
    /// so a pack that lets conventional troops travel sends nobody in a form that is only there for some factions.
    /// </summary>
    private List<Squad> DrawMercenaries(int squads, Rng dice)
    {
        UnitDef[] units = [.. Content.Units.Values.Where(unit => unit is { Mercenary: true, Form: null }).OrderBy(unit => unit.Id, StringComparer.Ordinal)];
        int level = Math.Min(1 + (State.Turn / Content.Rules.Wild.TurnsPerLevel), Combat.MaximumLevel);
        return units.Length == 0 ? []
            : [.. Enumerable.Range(0, squads).Select(_ => Squad.Fresh(Content, State.TakeId(), units[dice.Next(units.Length)].Id, level, culture: Squad.OfNoPeople))];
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

        if (!Pay(site.Owner, WorthOf(squad), at: site, by: null))
        {
            return "refusal.no-gold";
        }

        LeaveBand(squad);
        Army army = Gather(site, squad);
        _events.Add(new MercenaryHired(site.Owner, site.Id, army.Id, army.Position, squad.Id, squad.Unit));
        return null;
    }

    /// <summary>A squad that has been hired leaves its band.</summary>
    private void LeaveBand(Squad squad)
    {
        Traveller band = State.Travellers.Single(traveller => traveller.Squads.Contains(squad));
        band.Squads.Remove(squad);
        if (band.Squads.Count == 0)
        {
            Replace(band, squad);
        }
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

        if (!Pay(site.Owner, Content.Artifacts[order.Artifact].Price, at: site, by: null))
        {
            return "refusal.no-gold";
        }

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

        return Deal(site.Owner, site, army: null);
    }

    /// <param name="site">The place where the merchant stays, or null on the road.</param>
    /// <param name="army">Who deals with them on the road.</param>
    private string? Deal(int buyer, Site? site, Army? army)
    {
        Player player = State.Players[buyer];
        if (player.TradeDeal > 0)
        {
            return "refusal.has-deal";
        }

        TravellerRules rules = Content.Rules.Travellers;
        if (!Pay(buyer, rules.TradePrice, at: site, by: army))
        {
            return "refusal.no-gold";
        }

        player.TradeDeal = rules.TradeTurns;
        _events.Add(new TradeImproved(buyer, site?.Id, rules.TradeTurns));
        return null;
    }
}
