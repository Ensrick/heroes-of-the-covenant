using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <content>Who would fight whom, as far as this view knows them.</content>
public partial class CampaignView
{
    /// <summary>What a battle on a tile would be like if these squads attacked it now.</summary>
    /// <param name="attackers">They belong to one player and march together.</param>
    public Encounter EncounterAt(GridPoint target, IReadOnlyCollection<Squad> attackers, int attacker)
    {
        // Beaten attackers stay where they were, and guards never leave their place. Creatures fight to the end, because nobody leads them.
        int defender = OwnerAt(target);
        Army? army = defender == Player.Nobody ? null : ArmyAt(target);
        IReadOnlyCollection<Squad> fleeing = army is not null && CanFlee(army) ? army.Squads : [];
        return new Encounter(
            Content.Rules, Setups(attackers, attacker, _ => attacker != Player.Nobody), Setups(DefendersAt(target), defender, fleeing.Contains),
            LayoutAt(target, attackers), SlotsAt(target));
    }

    /// <summary>How many squads of each side fight at once on a tile. Null in the open, where everybody does.</summary>
    public int? SlotsAt(GridPoint tile) => SiteAt(tile) is { } site ? PlaceOf(site).Slots : null;

    /// <summary>
    /// How strong squads are together in a battle on a tile. Where only so many of them fight at once, whoever waits counts for less.
    /// </summary>
    public int StrengthAt(GridPoint tile, IReadOnlyCollection<Squad> squads) => Combat.StrengthWithSlots(StrengthOf(squads), squads.Count, SlotsAt(tile));

    /// <summary>
    /// The map shows two armies that are one diagonal step apart straight above each other, or side by side. Those above each other
    /// fight from corner to corner, and everybody else from side to side. So a battle looks like the map did just before it.
    /// </summary>
    private FieldLayout LayoutAt(GridPoint target, IReadOnlyCollection<Squad> attackers)
    {
        // An army that has yet to march there may come from anywhere. It is told what most ways would bring.
        int first = attackers.Count > 0 ? attackers.First().Id : -1;
        Army? army = State.Armies.Find(army => army.Squads.Exists(squad => squad.Id == first));
        return army is not null && Map.Grid.Delta(army.Position, target) is { X: 1, Y: 1 } or { X: -1, Y: -1 } ? FieldLayout.Corners : FieldLayout.Sides;
    }

    /// <summary>Whether a beaten army would find a way out of its tile. Whoever attacks it takes no way away that it could use.</summary>
    private bool CanFlee(Army army) => !army.HasFled && FreeTileBeside(army.Position, army.Position) is not null;

    private List<SquadSetup> Setups(IReadOnlyCollection<Squad> squads, int owner, Predicate<Squad> canFlee)
    {
        IReadOnlyList<SpellDef> spells = owner == Player.Nobody ? [] : SpellsOf(owner);

        // Everyone resists what the faction that they fight for resists, whoever they are. The same goes for what their weapons do
        // of an element. What their race has by nature comes on top.
        IReadOnlyList<IBenefit> benefits = BenefitsOf(squads);
        FactionDef? faction = owner == Player.Nobody ? null : State.Players[owner].Faction;
        return [.. squads.Select(squad => new SquadSetup(
            squad.Id, Content.Units[squad.Unit], squad.Level, [.. squad.FigureHealth], squad.Mana, Content.Units[squad.Unit].Mana > 0 ? spells : [],
            ChangesFor(squad, benefits, owner), Content.ResistanceOf(faction, Content.Units[squad.Unit], squad.Kit), canFlee(squad), Content.MagicOf(faction, Content.Units[squad.Unit], squad.Kit), AbilitiesOf(squad)))];
    }

    /// <summary>What is different about a squad from the start to the end of a battle.</summary>
    /// <param name="benefits">What helps those with whom it fights, see <see cref="BenefitsOf"/>.</param>
    public IReadOnlyList<SquadChange> ChangesFor(Squad squad, IReadOnlyList<IBenefit> benefits, int owner) =>
    [
        .. HelpFor(Content.Units[squad.Unit], benefits, BenefitsOf([squad])),
        .. owner == Player.Nobody ? [] : Content.ChangesOf(State.Players[owner].Faction, Content.Units[squad.Unit]),
        .. Content.KitChangesOf(Content.Units[squad.Unit], owner == Player.Nobody ? null : State.Players[owner].Faction, squad.Kit),
    ];

    /// <summary>What artifacts and skills do for a squad in battle: those that help everybody, and its own.</summary>
    private static IEnumerable<SquadChange> HelpFor(UnitDef unit, IEnumerable<IBenefit> benefits, IEnumerable<IBenefit> own) =>
        benefits.Where(benefit => benefit.Shoots is null || benefit.Shoots == unit.Ranged is not null).Select(benefit => benefit.Army)
            .Concat(own.Select(benefit => benefit.Bearer)).OfType<SquadChange>();
}
