using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>What the chronicles of the players tell, see <see cref="Chronicle"/>.</summary>
public sealed partial class Campaign
{
    /// <summary>From further away nobody would say that something happened near a place.</summary>
    private const int NearestPlace = 5 * Torus.StraightStep;

    /// <summary>Every human gets a chronicle that knows what they begin with. To begin again changes nothing.</summary>
    private void BeginChronicles()
    {
        for (int player = 0; player < State.Players.Count; player++)
        {
            if (IsHuman(player))
            {
                Measure(player);
            }
        }
    }

    /// <summary>Writes down what the last command has brought to the humans, in the words of what they know by now.</summary>
    private void KeepChronicles()
    {
        for (int player = 0; player < State.Players.Count; player++)
        {
            if (IsHuman(player))
            {
                Measure(player);
                Tell(player);
            }
        }
    }

    private void Measure(int player)
    {
        Chronicle chronicle = State.Players[player].Chronicle;
        chronicle.Since = chronicle.Since == 0 ? State.Turn : chronicle.Since;
        chronicle.MostPlaces = Math.Max(chronicle.MostPlaces, State.Sites.Count(site => site.Owner == player && PlaceOf(site).Kind != PlaceKind.Lair));
        foreach (Army army in State.Armies.Where(army => army.Owner == player))
        {
            if (StrengthOf(army.Squads) > (chronicle.StrongestArmy?.Strength ?? 0))
            {
                chronicle.StrongestArmy = ForceOf(army.Squads);
            }
        }
    }

    private void Tell(int player)
    {
        Chronicle chronicle = State.Players[player].Chronicle;

        // Whoever stands on a tile has fought for it before, but the event of the battle comes last.
        BattleResolved? battle = _events.OfType<BattleResolved>().FirstOrDefault(battle => battle.Attacker == player || battle.Defender == player);
        int? enemy = battle is null ? null : battle.Attacker == player ? battle.Defender : battle.Attacker;
        if (battle is not null)
        {
            Tell(chronicle, player, battle, enemy!.Value);
        }

        HashSet<int> gone = [];
        foreach (CampaignEvent happened in _events)
        {
            switch (happened)
            {
                // The places of whoever is out of the game belong to nobody from then on. Nobody took them.
                case SiteTaken taken when !(taken.To == Player.Nobody && gone.Contains(taken.From)):
                    Tell(chronicle, player, taken);
                    break;

                case LordFell fallen when fallen.Player == player:
                    chronicle.Add(new ChronicleEntry(State.Turn, ChronicleKind.LordFell, battle is null ? null : [WhereIs(player, battle.Target)], enemy ?? Player.Nobody));
                    break;

                // Of those who led their side, the entry above tells.
                case HeroFell { IsLord: false } fallen when fallen.Player == player:
                    chronicle.Add(new ChronicleEntry(State.Turn, ChronicleKind.HeroFell, battle is null ? null : [WhereIs(player, battle.Target)], enemy ?? Player.Nobody, [TitleOf(player, fallen.Squad, fallen.Unit)]));
                    break;

                case HeroReturned returned when returned.Player == player:
                    chronicle.Add(new ChronicleEntry(State.Turn, ChronicleKind.HeroReturned, [Named(player, State.Sites.Single(site => site.Id == returned.Site))], Units: [TitleOf(player, returned.Squad, returned.Unit)]));
                    break;

                // Everybody hears of it, but only those who were there know where it was. Whoever follows a lord can fall in the same
                // turn, and to hear the same words twice tells nothing.
                case LordFell fallen:
                    bool isOurs = fallen.Player == enemy;
                    ChronicleEntry news = new(State.Turn, ChronicleKind.RivalLordFell, isOurs ? [WhereIs(player, battle!.Target)] : null, fallen.Player, IsOurDeed: isOurs);
                    if (isOurs || !chronicle.Entries.Contains(news))
                    {
                        chronicle.Add(news);
                    }

                    break;

                case PlayerDefeated defeated:
                    gone.Add(defeated.Player);
                    if (defeated.Player != player)
                    {
                        bool isOurDeed = defeated.Player == enemy || _events.Exists(other => other is SiteTaken taken && taken.From == defeated.Player && taken.To == player);
                        chronicle.Add(new ChronicleEntry(State.Turn, ChronicleKind.RivalOut, Who: defeated.Player, IsOurDeed: isOurDeed));
                    }

                    break;

                case LordPromoted promoted when promoted.Player == player && ArmyOfLord(player)?.Squads.Find(squad => squad.Id == promoted.Squad) is { } lord:
                    chronicle.Add(new ChronicleEntry(State.Turn, ChronicleKind.LordFollowed, Units: [TitleOf(lord, player)]));
                    break;

                case SettlementGrew grown when grown.Player == player:
                    Site site = State.Sites.Single(site => site.Id == grown.Site);
                    bool isPlain = site.Name == PlaceOf(site).Name;
                    chronicle.Add(new ChronicleEntry(
                        State.Turn, ChronicleKind.VillageGrew, [Named(player, site) with { Name = isPlain ? Content.Places[grown.From].Name : site.Name }]));
                    break;

                // Nobody knows what was the first in a game that began before its chronicle.
                case SquadRecruited recruited when recruited.Player == player && chronicle.Since == 1:
                    TellOfTheFirst(chronicle, Content.Units[recruited.Unit], TitleOf(player, recruited.Squad, recruited.Unit), [Named(player, State.Sites.Single(site => site.Id == recruited.Site))]);
                    break;

                case CaptiveFreed freed when freed.Player == player:
                    Site lair = State.Sites.Single(site => site.Id == freed.Site);
                    chronicle.Add(new ChronicleEntry(State.Turn, ChronicleKind.CaptiveFreed, [Named(player, lair)], Units: [TitleOf(player, freed.Squad, freed.Unit)], Ids: [freed.Unit]));
                    break;

                case SetFound found when found.Player == player:
                    chronicle.Add(new ChronicleEntry(State.Turn, ChronicleKind.SetFound, [Named(player, State.Sites.Single(site => site.Id == found.Site))], Craft: found.Set.Craft));
                    break;
            }
        }
    }

    private void Tell(Chronicle chronicle, int player, BattleResolved battle, int enemy)
    {
        bool isAttack = battle.Attacker == player;
        bool? isWon = battle.Outcome switch
        {
            BattleOutcome.AttackerWins => isAttack,
            BattleOutcome.DefenderWins => !isAttack,
            _ => null,
        };
        (chronicle.BattlesWon, chronicle.BattlesLost) = (chronicle.BattlesWon + (isWon == true ? 1 : 0), chronicle.BattlesLost + (isWon == false ? 1 : 0));
        (ArmyForce ours, ArmyForce theirs) = isAttack ? (battle.Attacking, battle.Defending) : (battle.Defending, battle.Attacking);
        chronicle.Add(new ChronicleEntry(State.Turn, ChronicleKind.Battle, [WhereIs(player, battle.Target)], enemy, Battle: new ChronicleBattle(isAttack, isWon, ours, theirs)));
    }

    private void Tell(Chronicle chronicle, int player, SiteTaken taken)
    {
        Site site = State.Sites.Single(site => site.Id == taken.Site);
        PlaceKind kind = PlaceOf(site).Kind;
        if (kind == PlaceKind.Lair)
        {
            return;
        }

        bool isTaken = taken.To == player;
        bool isLarge = kind is PlaceKind.Town or PlaceKind.Temple or PlaceKind.Castle;
        if (isTaken || taken.From == player)
        {
            int other = isTaken ? taken.From : taken.To;
            if (isLarge)
            {
                chronicle.AddTown(new ChronicleEntry(
                    State.Turn, isTaken ? ChronicleKind.TownTaken : ChronicleKind.TownLost, [Named(player, site)], other,
                    IsFirstTown: taken.From != Player.Nobody && StartOf(taken.From) == site.Position, IsAgain: chronicle.Tells(ChronicleKind.TownLost, site.Position)));
            }
            else
            {
                chronicle.AddSmall(new ChronicleEntry(State.Turn, isTaken ? ChronicleKind.PlacesTaken : ChronicleKind.PlacesLost, Who: other), Named(player, site));
            }
        }
        else if (isLarge && taken.To != Player.Nobody && new Lookout(this, player).Sees(site.Position))
        {
            chronicle.AddTown(new ChronicleEntry(State.Turn, ChronicleKind.TownSeenTaken, [Named(player, site)], taken.To, IsAgain: chronicle.Tells(ChronicleKind.TownSeenTaken, site.Position)));
        }
    }

    private void TellOfTheFirst(Chronicle chronicle, UnitDef unit, string title, IReadOnlyList<ChroniclePlace> where)
    {
        if (unit.Role == UnitRole.Champion && !chronicle.Entries.Exists(entry => entry.Kind == ChronicleKind.FirstHero))
        {
            chronicle.Add(new ChronicleEntry(State.Turn, ChronicleKind.FirstHero, where, Units: [title]));
        }
        else if (!unit.TakesFollower && !chronicle.Entries.Exists(entry => entry.Kind is ChronicleKind.CreaturesCalled or ChronicleKind.CaptiveFreed && entry.IsAbout(unit, title)))
        {
            chronicle.Add(new ChronicleEntry(State.Turn, ChronicleKind.CreaturesCalled, where, Units: [title], Ids: [unit.Id]));
        }
    }

    /// <summary>A tile, by the name of what is there, or of the closest place that the player knows.</summary>
    private ChroniclePlace WhereIs(int player, GridPoint point) =>
        SiteAt(point) is { } site ? Named(player, site)
            : ViewOf(player).State.Sites.Where(site => Map.Grid.Distance(site.Position, point) <= NearestPlace).MinBy(site => Map.Grid.Distance(site.Position, point)) is { } near
                ? Named(player, near) with { Position = point, IsNear = true }
                : new ChroniclePlace(point, string.Empty);

    private ChroniclePlace Named(int player, Site site) => new(site.Position, site.Name, IsPlain: site.Name == PlaceOf(site).Name, IsHome: StartOf(player) == site.Position);

    private ArmyForce ForceOf(List<Squad> squads) => new(StrengthOf(squads), squads.Count, squads.Sum(squad => squad.FigureHealth.Count));
}
