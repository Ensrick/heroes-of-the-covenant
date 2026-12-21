using Covenant.Core.Balance;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Campaigns;

/// <summary>Mercenaries and merchants: where they go, and what they offer.</summary>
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
    }

    /// <summary>
    /// When a new turn begins, travellers whose time is up move on to the next player, and those who have come far enough
    /// arrive at a settlement of the player whom they visit.
    /// </summary>
    private void MoveTravellers()
    {
        TravellerRules rules = Content.Rules.Travellers;
        for (int number = 0; number < State.Travellers.Count; number++)
        {
            Traveller traveller = State.Travellers[number];
            if (traveller.Until > State.Turn)
            {
                continue;
            }

            Rng dice = Rng.ForPurpose(State.Seed, $"traveller-{number}", State.Turn);
            if (traveller.Site is not null)
            {
                // Whoever has not been hired goes along. The next band is drawn anew where it arrives.
                traveller.Site = null;
                traveller.Squads.Clear();
                traveller.Host = (traveller.Host + 1) % State.Players.Count;
                traveller.Until = State.Turn + dice.Between(rules.RoamLeast, rules.RoamMost);
            }
            else
            {
                Arrive(traveller, dice);
            }
        }
    }

    /// <summary>
    /// Travellers come to a settlement of the player whom they visit, drawn by lot. Whoever is out of the game or has none is left
    /// out, and the next player in turn has the visit. Without any such player they try again in the next turn.
    /// </summary>
    private void Arrive(Traveller traveller, Rng dice)
    {
        for (int offset = 0; offset < State.Players.Count; offset++)
        {
            int host = (traveller.Host + offset) % State.Players.Count;
            Site[] settlements = State.Players[host].IsDefeated ? [] : [.. State.Sites.Where(site => site.Owner == host && PlaceOf(site).Kind != PlaceKind.Lair)];
            if (settlements.Length == 0)
            {
                continue;
            }

            Site site = settlements[dice.Next(settlements.Length)];
            (traveller.Host, traveller.Site, traveller.Until) = (host, site.Id, State.Turn + Content.Rules.Travellers.Stay);
            if (traveller.Kind == TravellerKind.Mercenaries)
            {
                traveller.Squads.AddRange(DrawMercenaries(dice));
            }
            else
            {
                traveller.Artifact ??= TakeFreeArtifact(dice);
            }

            _events.Add(new TravellerArrived(host, site.Id, traveller.Kind, traveller.Until));
            return;
        }

        traveller.Until = State.Turn + 1;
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
