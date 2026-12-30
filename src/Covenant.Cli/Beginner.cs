using Covenant.Core.Balance;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Cli;

/// <summary>
/// Somebody who plays by simple rules of thumb, with what the screen of a human player says. It builds what soon pays for
/// itself, recruits the dearest squads that it can feed, keeps everybody in one army, defends places that are in danger,
/// equips those who stand at a workshop, and attacks whoever is clearly weaker. Captains lead all of its battles.
/// </summary>
/// <param name="player">Number of the player.</param>
/// <param name="habits">How careful it is.</param>
/// <param name="resolve">Fights the battle that waits.</param>
internal sealed class Beginner(Campaign campaign, int player, Beginner.Habits habits, Action resolve)
{
    /// <summary>It gives no more orders than this to an army in a turn, and buys no more squads.</summary>
    private const int MostOrders = 16;

    /// <summary>An army with fewer squads stays at home when it finds nothing to do, and a second one waits there until it has as many.</summary>
    private const int Few = 6;

    /// <summary>With so many squads, and from this turn on, it goes for its rivals first.</summary>
    private const int Many = 9;

    private const int Late = 20;

    /// <summary>It picks spots to look at with this many tiles between them. Nobody aims better on a map.</summary>
    private const int BetweenSpots = 4;

    private readonly string _capital = campaign.State.Sites.First(site => site.Owner == player).Id;

    /// <summary>How strong others may be whom it attacks, in percent of its own strength.</summary>
    /// <param name="Wild">Creatures, and guards of places that nobody owns.</param>
    /// <param name="Places">Places of rivals.</param>
    /// <param name="Armies">Armies of rivals nearby.</param>
    /// <param name="StaysHome">It never leaves its capital, and builds whatever gives that more guards before anything else that does not pay.</param>
    /// <param name="Never">What the ids of buildings begin with that it never builds because they are cheap, like "base:tavern". Null for none.</param>
    /// <param name="First">The id of a building that comes before anything else in its capital, with all that it needs, whatever that costs. Null for none.</param>
    /// <param name="Scries">Whether it looks at the land far away through magic as often as its towns can.</param>
    public sealed record Habits(string Name, int Wild, int Places, int Armies, bool StaysHome = false, string? Never = null, string? First = null, bool Scries = true);

    /// <summary>It takes more risks than a careful one.</summary>
    public static Habits Bold { get; } = new("bold", Wild: 62, Places: 88, Armies: 95);

    /// <summary>It hopes that nobody can take what it has.</summary>
    public static Habits AtHome { get; } = new("at home", Wild: 0, Places: 0, Armies: 0, StaysHome: true);

    /// <summary>What came of its orders. Whoever reads it empties it.</summary>
    public List<CampaignEvent> Events { get; } = [];

    /// <summary>Hears what it pays for every squad that it hires.</summary>
    public Action<int>? Hired { get; init; }

    private GameContent Content => campaign.Content;

    private CampaignState State => campaign.State;

    private bool IsOver => State.Winner is not null || State.Players[player].IsDefeated;

    private Site? Capital => State.Sites.Find(site => site.Id == _capital && site.Owner == player);

    private IEnumerable<Site> Settlements => State.Sites.Where(site => site.Owner == player && campaign.PlaceOf(site).Kind != PlaceKind.Lair);

    public void PlayTurn()
    {
        if (State.Players[player].Lord is null && campaign.ChampionsOf(player).MaxBy(campaign.WorthOf) is { } heir)
        {
            Do(new PromoteLord(heir.Id));
        }

        Learn();
        Scry();
        Buy();
        if (Leading() is { } leading)
        {
            Equip(leading);
            Lead(leading);
        }

        foreach (int other in State.Armies.Where(army => army.Owner == player).Select(army => army.Id).ToArray())
        {
            if (!IsOver && campaign.FindArmy(other) is { } army && Leading() is { } leader && army != leader && CampaignView.MovementLeft(army.Squads) > 0)
            {
                Equip(army);
                if (leader.Squads.Count + army.Squads.Count <= Content.Rules.Opponent.FullArmy)
                {
                    Do(new MoveArmy(army.Id, leader.Position));
                }
                else if (army.Squads.Count >= Few)
                {
                    Lead(army);
                }
            }
        }

        if (!IsOver)
        {
            Buy();
            SendGuards();
            Do(new EndTurn());
        }
    }

    /// <summary>The list of what is left to do names every champion who can learn something. They take what stands first in the window.</summary>
    private void Learn()
    {
        foreach (Squad champion in campaign.ChampionsOf(player).OrderBy(squad => squad.Id).ToArray())
        {
            for (int choices = campaign.ChoicesLeft(champion); choices > 0; choices--)
            {
                Do(new LearnSkill(champion.Id, campaign.LearnableBy(champion)[0].Id));
            }
        }
    }

    /// <summary>
    /// The list of what is left to do says when a town can look at a spot through magic. While its owner has never seen all of the land
    /// that it reaches, that is where most of it is new: somewhere there the rival has to be. Later it is where the closest army of a
    /// rival was the last time, or else their closest place.
    /// </summary>
    private void Scry()
    {
        foreach (Site town in habits.Scries ? Settlements.Where(site => campaign.ScryingAt(site) is { Refusal: null }).ToArray() : [])
        {
            PlayerView view = campaign.ViewOf(player);
            Torus grid = campaign.Map.Grid;
            int sight = Content.Rules.Scrying.Sight;
            (GridPoint spot, int unseen) = grid.TilesWithin(town.Position, Content.Rules.Scrying.Reach).Where(tile => tile.X % BetweenSpots == 0 && tile.Y % BetweenSpots == 0)
                .Select(tile => (tile, grid.TilesWithin(tile, sight).Count(seen => view.Map.TerrainAt(seen) == PlayerView.Unexplored)))
                .OrderByDescending(offer => offer.Item2).ThenBy(offer => grid.Distance(town.Position, offer.tile)).FirstOrDefault();
            if (unseen * 4 < grid.TilesWithin(town.Position, sight).Count())
            {
                GridPoint[] rivals =
                [
                    .. State.Players[player].Knowledge.Armies.Where(army => army.Owner != Player.Nobody).Select(army => army.Position).OrderBy(position => grid.Distance(town.Position, position)),
                    .. view.State.Sites.Where(site => site.Owner != player && site.Owner != Player.Nobody).Select(site => site.Position).OrderBy(position => grid.Distance(town.Position, position)),
                ];
                if (rivals.Where(position => campaign.CanScry(town, position)).Select(position => (GridPoint?)position).FirstOrDefault() is not { } rival)
                {
                    continue;
                }

                spot = rival;
            }

            Do(new Scry(town.Id, spot));
        }
    }

    /// <summary>
    /// The list of what is left to do says when an army stands at a workshop. If at least half of it would get something, somebody
    /// opens the window and presses the button for all, for as much gold as there is. Whoever has something new stays today.
    /// </summary>
    private void Equip(Army army)
    {
        if (campaign.SiteAt(army.Position) is not { } site || site.Owner != player)
        {
            return;
        }

        IReadOnlyList<KitOffer> offers = CampaignView.Affordable(campaign.SmithOffersAt(site), State.Players[player].Gold);
        if (2 * offers.Count >= army.Squads.Count)
        {
            foreach (KitOffer offer in offers)
            {
                Do(new ForgeKit(site.Id, offer.Squad.Id));
            }
        }
    }

    /// <summary>Carries out an order, and fights at once if it leads to a battle.</summary>
    private bool Do(CampaignCommand command)
    {
        CommandResult result = campaign.Execute(command);
        Events.AddRange(result.Events);
        if (State.Pending is not null)
        {
            resolve();
        }

        return result.IsDone;
    }

    private Army? Leading() => campaign.ArmyOfLord(player) ?? State.Armies.Where(army => army.Owner == player).MaxBy(army => campaign.StrengthOf(army.Squads));

    private void Lead(Army army)
    {
        for (int order = 0; order < MostOrders && !IsOver && campaign.FindArmy(army.Id) == army && CampaignView.MovementLeft(army.Squads) > 0; order++)
        {
            GridPoint from = army.Position;
            int battles = State.BattleCount;
            if (GoalOf(army) is not { } goal || goal == from)
            {
                break;
            }

            // Beside a castle it pays for the siege, and then it waits there.
            bool begins = campaign.SiteAt(goal) is { } castle && campaign.CanBesiege(army, castle) && Do(new Besiege(army.Id, castle.Id));
            if (begins || !Do(new MoveArmy(army.Id, goal)) || (army.Position == from && State.BattleCount == battles))
            {
                break;
            }
        }
    }

    /// <summary>Where an army goes next: to weaker armies nearby, home against stronger ones, and then to the closest place that it can take.</summary>
    private GridPoint? GoalOf(Army army)
    {
        if (habits.StaysHome)
        {
            return Capital?.Position;
        }

        PlayerView view = campaign.ViewOf(player);
        long ours = view.StrengthOf(army.Squads);
        TravelField costs = view.TravelCosts(army);
        int march = view.FullMovement(army.Squads);
        Army[] rivals = [.. view.State.Armies.Where(other => other.Owner != player && other.Owner != Player.Nobody).OrderBy(other => costs.CostOf(other.Position))];
        if (Array.Find(rivals, rival => view.StrengthOf(view.DefendersAt(rival.Position)) * 100L <= ours * habits.Armies && costs.CostOf(rival.Position) <= march * 3 / 2) is { } prey)
        {
            return prey.Position;
        }

        foreach (Army rival in rivals)
        {
            long theirs = view.StrengthOf(rival.Squads);
            TravelField reach = view.TravelCosts(rival, view.FullMovement(rival.Squads));
            Site? threatened = Settlements.Where(site => view.PlaceOf(site).IsSettled && reach.CostOf(site.Position) < Pathfinder.Unreachable)
                .OrderByDescending(site => site.Id == _capital).ThenByDescending(site => view.PlaceOf(site).Fame).FirstOrDefault();
            if (threatened is not null && costs.CostOf(threatened.Position) <= march * 2 && (ours + view.StrengthOf(threatened.Defenders())) * 100 >= theirs * 85)
            {
                return threatened.Position;
            }

            if ((reach.CostOf(army.Position) < Pathfinder.Unreachable || view.Map.Grid.AreAdjacent(rival.Position, army.Position)) && theirs * 100 >= ours * 115 && Capital is { } refuge)
            {
                return refuge.Position;
            }
        }

        if (army.Squads.Exists(squad => Content.Units[squad.Unit].Role == UnitRole.Champion)
            && Closest(Settlements.Where(site => site.Position != army.Position && State.Artifacts.Exists(artifact => artifact.Site == site.Id))) is { } gift)
        {
            return gift.Position;
        }

        bool isLate = State.Turn >= Late && army.Squads.Count >= Many;
        Site[] weaker = [.. view.State.Sites.Where(site => site.Owner != player && !(view.PlaceOf(site).Kind == PlaceKind.Lair && site.Guards.Count == 0) && !view.IsAtPeace(site) && CanTry(view, site)
            && view.StrengthOf(view.DefendersAt(site.Position)) * 100L <= ours * (site.Owner == Player.Nobody ? habits.Wild : habits.Places))];
        Site? next = isLate
            ? Closest(weaker.Where(site => site.Owner != Player.Nobody)) ?? Closest(weaker.Where(site => costs.CostOf(site.Position) <= march))
            : Closest(weaker);
        return next?.Position ?? (army.Squads.Count < Few && Capital is { } home ? home.Position : view.WhereToLook(army.Position));

        Site? Closest(IEnumerable<Site> sites) => sites.Where(site => costs.CostOf(site.Position) < Pathfinder.Unreachable).MinBy(site => costs.CostOf(site.Position));
    }

    /// <summary>Whether there is a way into a place. A castle takes siege equipment, and somebody else may besiege it already.</summary>
    private bool CanTry(PlayerView view, Site site) => !view.IsShutTo(player, site)
        || (site.Siege is { } siege ? siege.Player == player : State.Players[player].Gold >= Content.Rules.Sieges!.Price);

    /// <summary>Mercenaries and artifacts, at its places and with its armies, then what earns its price within ten turns, then squads, and at last whatever else its capital can build.</summary>
    private void Buy()
    {
        Player buyer = State.Players[player];
        if (habits.First is { } first && Capital is { } seat && Content.NeededFor(Content.Buildings[first], seat.Buildings).FirstOrDefault(campaign.OffersAt(seat).Contains) is { } wanted && wanted.Price <= buyer.Gold)
        {
            Do(new ConstructBuilding(seat.Id, wanted.Id));
        }

        BringBack(buyer);
        foreach (Site site in Settlements.ToArray())
        {
            foreach (Squad squad in campaign.MercenariesAt(site).ToArray())
            {
                if (campaign.WorthOf(squad) <= buyer.Gold && campaign.NetIncomeOnTheMarch(player, squad) >= 0)
                {
                    Hire(new HireMercenary(site.Id, squad.Id));
                }
            }

            foreach (string artifact in campaign.MerchantsAt(site).Select(merchant => merchant.Artifact).OfType<string>().ToArray())
            {
                if (campaign.ChampionsOf(player).Count > 0 && Content.Artifacts[artifact].Price <= buyer.Gold)
                {
                    Do(new BuyArtifact(site.Id, artifact));
                }
            }
        }

        // Whoever stands with somebody on the road deals with them there.
        foreach (Army army in State.Armies.Where(army => army.Owner == player).ToArray())
        {
            foreach (Squad squad in campaign.MercenariesWith(army).ToArray())
            {
                if (campaign.WorthOf(squad) <= buyer.Gold && campaign.NetIncomeOnTheMarch(player, squad) >= 0)
                {
                    Hire(new HireOnTheRoad(army.Id, squad.Id));
                }
            }

            foreach (string artifact in campaign.MerchantsWith(army).Select(merchant => merchant.Artifact).OfType<string>().ToArray())
            {
                if (campaign.HasChampion(army) && Content.Artifacts[artifact].Price <= buyer.Gold)
                {
                    Do(new BuyArtifactOnTheRoad(army.Id, artifact));
                }
            }
        }

        foreach (Site town in Settlements.Where(site => campaign.PlaceOf(site).Ceiling > 0).ToArray())
        {
            int before = campaign.NetIncomeOnceBuilt(player);
            (BuildingDef building, int gain) = campaign.OffersAt(town).Where(building => building.Pays && building.Price <= buyer.Gold)
                .Select(building => (building, campaign.NetIncomeOnceBuilt(town, building) - before)).OrderByDescending(offer => offer.Item2 * 1000L / offer.building.Price).FirstOrDefault();
            if (building is not null && gain * 10 >= building.Price)
            {
                Do(new ConstructBuilding(town.Id, building.Id));
            }
        }

        for (int bought = 0; bought < MostOrders; bought++)
        {
            // With gold to spare it feeds more than it earns.
            int least = buyer.Gold > 400 ? -12 : 0;
            (Site Site, UnitDef Unit)[] offers = [.. Settlements.Where(site => campaign.RecruitsLeftAt(site) > 0)
                .SelectMany(site => campaign.TroopsReadyAt(site), (site, unit) => (site, unit))
                .Where(offer => campaign.PriceAt(offer.site, offer.unit) <= buyer.Gold && (offer.unit.Role != UnitRole.Champion || buyer.Lord is null)
                    && campaign.NetIncomeOnTheMarch(offer.site, offer.unit) >= least)];
            if (offers.Length == 0)
            {
                break;
            }

            (Site place, UnitDef dearest) = offers.MaxBy(offer => campaign.PriceAt(offer.Site, offer.Unit));
            if (!Do(new RecruitSquad(place.Id, dearest.Id)))
            {
                break;
            }
        }

        if (Capital is { } home
            && campaign.OffersAt(home).Where(building => !building.Pays && (habits.Never is not { } never || !building.Id.StartsWith(never, StringComparison.Ordinal))).OrderByDescending(building => habits.StaysHome ? building.Room : 0).ThenBy(building => building.Price).ThenBy(building => building.Id, StringComparer.Ordinal).FirstOrDefault() is { } cheapest
            && cheapest.Price <= buyer.Gold)
        {
            Do(new ConstructBuilding(home.Id, cheapest.Id));
        }
    }

    private void Hire(CampaignCommand command)
    {
        int gold = State.Players[player].Gold;
        if (Do(command))
        {
            Hired?.Invoke(gold - State.Players[player].Gold);
        }
    }

    /// <summary>
    /// What the list of what is left to do says about champions who are dead: the best one for whom there is enough gold comes back in
    /// the closest temple that is not damaged, and without a temple that would take them, the next building on the way to one comes before
    /// everything else.
    /// </summary>
    private void BringBack(Player buyer)
    {
        foreach (Squad hero in buyer.Fallen.Select(fallen => fallen.Hero).OrderByDescending(hero => hero.Level).ThenBy(hero => hero.Id).ToArray())
        {
            if (campaign.TemplesFor(player, hero, Capital?.Position ?? default) is [{ } temple, ..])
            {
                if (!temple.IsResting && campaign.PriceOfReturn(hero) <= buyer.Gold)
                {
                    Do(new BringBackHero(temple.Id, hero.Id));
                }
            }
            else if (campaign.TemplesToBuild(player, hero) is [{ Way: [{ } next, ..] } plan, ..] && campaign.OffersAt(plan.Site).Contains(next) && next.Price <= buyer.Gold)
            {
                Do(new ConstructBuilding(plan.Site.Id, next.Id));
            }
        }
    }

    /// <summary>One squad of guards for every settlement that nobody defends, as long as followers are there for it.</summary>
    private void SendGuards()
    {
        foreach (Site place in Settlements.Where(site => campaign.PlaceOf(site).IsSettled && site.Home.Count == 0 && site.Guards.Count + campaign.GuardsComingTo(site).Count == 0 && campaign.FreeRoomAt(site) > 0).ToArray())
        {
            foreach (Site town in Settlements.Where(site => site.Followers > 0 && campaign.PlaceOf(site).HasGuilds)
                .OrderBy(site => campaign.Map.Grid.Distance(site.Position, place.Position)).ToArray())
            {
                if (campaign.GuardsOffered(town, place) is { Count: > 0 } offered && Do(new SendFollowers(town.Id, place.Id, 1, campaign.ChooseGuard(offered, place).Id)))
                {
                    break;
                }
            }
        }
    }
}
