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
            Content.Rules, Setups(attackers, attacker, _ => attacker != Player.Nobody), Setups(DefendersAt(target), defender, fleeing.Contains));
    }

    /// <summary>Whether a beaten army would find a way out of its tile. Whoever attacks it takes no way away that it could use.</summary>
    private bool CanFlee(Army army) => !army.HasFled && FreeTileBeside(army.Position, army.Position) is not null;

    private List<SquadSetup> Setups(IReadOnlyCollection<Squad> squads, int owner, Predicate<Squad> canFlee)
    {
        IReadOnlyList<SpellDef> spells = owner == Player.Nobody ? [] : SpellsOf(owner);

        // Everyone resists what the faction that they fight for resists, whoever they are. What their race has by nature comes on top.
        IReadOnlyList<IBenefit> benefits = BenefitsOf(squads);
        FactionDef? faction = owner == Player.Nobody ? null : State.Players[owner].Faction;
        return [.. squads.Select(squad => new SquadSetup(
            squad.Id, Content.Units[squad.Unit], squad.Level, [.. squad.FigureHealth], squad.Mana, Content.Units[squad.Unit].Mana > 0 ? spells : [],
            ChangesFor(squad, benefits, owner), Content.ResistanceOf(faction, Content.Units[squad.Unit], squad.Kit), canFlee(squad), Content.MagicOf(faction, squad.Kit)))];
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
