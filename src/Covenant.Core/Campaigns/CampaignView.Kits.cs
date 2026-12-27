using Covenant.Core.Balance;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Campaigns;

/// <content>What better weapons and armour are worth to whom.</content>
public partial class CampaignView
{
    /// <summary>The gold that a healthy squad would be worth more with a set than with what it carries now. 0 for whoever has better already, or takes no such things.</summary>
    public int GainFrom(Kit set, Squad squad)
    {
        UnitDef unit = Content.Units[squad.Unit];
        bool isBetter = GameContent.NumbersOf(unit, squad.Kit).Any(own => set.StepsOf(own.Kind) > own.Steps)
            || GameContent.EnchantmentsOf(unit, squad.Kit).Any(own => set.EnchantmentOf(own.Kind) > own.Steps);
        return isBetter && Content.PutOn(squad.Kit, set, unit) is { } kit ? Math.Max(1, WorthWith(kit) - WorthWith(squad.Kit)) : 0;

        int WorthWith(Kit? carried) => FixedMath.ApplyBasisPoints(WorthOf(squad), GainFromKit(unit, carried));
    }

    /// <summary>What a player has found and nobody has put on yet. Of others nobody knows it.</summary>
    public IReadOnlyList<NewSet> NewSetsOf(int player) => player == Player.Nobody ? [] : State.Players[player].NewSets;

    /// <summary>
    /// Who can take a set that somebody was going to put on, that one included: everybody in the same army who would be better
    /// off. If they have something new themselves, the two swap, so that has to be of use as well.
    /// </summary>
    public IReadOnlyList<Squad> TakersOf(int player, NewSet set)
    {
        IReadOnlyList<Squad> squads = State.Armies.Find(army => army.Owner == player && army.Squads.Exists(squad => squad.Id == set.Squad))?.Squads ?? [];
        Squad? now = squads.FirstOrDefault(squad => squad.Id == set.Squad);
        return [.. squads.Where(squad => GainFrom(set.Set, squad) > 0
            && (squad == now || NewSetsOf(player).FirstOrDefault(other => other.Squad == squad.Id) is not { } other || GainFrom(other.Set, now!) > 0))];
    }

    /// <summary>
    /// Who takes a new set by themselves: whoever gains the most. The faction has chosen how its infantry fights, so those who
    /// would have to change that only come after everybody else, and so do those who have found something this turn already.
    /// </summary>
    /// <returns>Null if nobody would gain anything.</returns>
    private protected Squad? TakerOf(Kit set, Army army) => army.Squads.Where(squad => GainFrom(set, squad) > GainFromNewSet(army.Owner, squad))
        .OrderBy(squad => GainFromNewSet(army.Owner, squad) > 0).ThenBy(squad => ChangesGrip(set, squad, army.Owner)).ThenByDescending(squad => GainFrom(set, squad)).FirstOrDefault();

    /// <summary>What better weapons and armour add to the strength of a squad with the wounds that it has.</summary>
    private int StrengthOfKit(Squad squad) => squad.Kit is null ? 0 : FixedMath.ApplyBasisPoints(WorthLeftOf([squad]), GainFromKit(Content.Units[squad.Unit], squad.Kit));

    /// <summary>What a squad gains in battle because its weapons and armour are better made and enchanted, as a share of its worth in basis points.</summary>
    private int GainFromKit(UnitDef unit, Kit? kit) => GearWorth.GainFrom(Content.Rules, unit, SquadChange.Sum(Content.CraftOf(unit, kit)), Content.EnchantmentOf(unit, kit));

    private int GainFromNewSet(int player, Squad squad) => NewSetsOf(player).Where(set => set.Squad == squad.Id).Sum(set => GainFrom(set.Set, squad));

    private bool ChangesGrip(Kit set, Squad squad, int owner)
    {
        UnitDef unit = Content.Units[squad.Unit];
        FactionDef faction = State.Players[owner].Faction;
        return unit.GripFor(faction, Content.PutOn(squad.Kit, set, unit)) != unit.GripFor(faction, squad.Kit);
    }
}
