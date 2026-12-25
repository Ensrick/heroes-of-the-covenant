using Covenant.Core.Balance;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Campaigns;

/// <summary>What the healers of a place can do today for the army that stands there.</summary>
/// <param name="Squads">Whom they would heal, in the order of the army. Nobody if they can do nothing.</param>
/// <param name="Price">Gold that they ask for all of them together. 0 if they can do nothing.</param>
/// <param name="Refusal">Why they can do nothing, as the key of a text. Null if they can.</param>
public sealed record HealingOffer(IReadOnlyList<Squad> Squads, int Price, string? Refusal);

/// <content>Whom healers heal and bring back, and for how much. The rules, the windows and the computer all ask here.</content>
public partial class CampaignView
{
    /// <summary>
    /// The share of its full health that the healers of a place give back to a squad in a turn, in basis points. Those of other places
    /// do not count. 0 where there are none, and then nobody comes back there either. While somebody has damaged the place, they do
    /// nothing at all, see <see cref="Site.IsResting"/>.
    /// </summary>
    public int HealingAt(Site site) => Math.Min(FixedMath.Whole, site.Buildings.Sum(building => Content.Buildings[building].Healing));

    /// <summary>
    /// What the healers of a place can do for the army that stands there: whoever is wounded, has time for it and has not been with
    /// them in this turn. They are paid for the wounds that they heal, and not for those that are left.
    /// </summary>
    public HealingOffer HealingOfferAt(Site site)
    {
        int share = HealingAt(site);
        Squad[] wounded = [.. (ArmyFor(site)?.Squads ?? []).Where(squad => HealthWith(squad, FixedMath.Whole).Sum() > squad.FigureHealth.Sum())];

        // Whoever stays for the smiths has time for the healers as well.
        Squad[] healed = [.. wounded.Where(squad => !squad.HealedToday && (squad.Movement > 0 || squad.StaysToday))];
        string? refusal = share == 0 ? "refusal.no-healers"
            : site.IsResting ? "refusal.damaged"
            : ArmyFor(site) is null ? "refusal.no-army-here"
            : wounded.Length == 0 ? "refusal.nobody-wounded"
            : healed.Length > 0 ? null
            : Array.TrueForAll(wounded, squad => squad.HealedToday) ? "refusal.healed-today"
            : "refusal.too-tired";
        return refusal is null ? new HealingOffer(healed, Math.Max(1, FixedMath.ApplyBasisPoints(healed.Sum(WoundsHealed), Content.Rules.Healers.Price)), null) : new HealingOffer([], 0, refusal);

        int WoundsHealed(Squad squad) =>
            Combat.StrengthOf(Content.Rules, Content.Units[squad.Unit], squad.Level, HealthWith(squad, share).Sum() - squad.FigureHealth.Sum());
    }

    /// <summary>What it costs to bring back a champion who has fallen: as much as a new one, and more for every level that they had.</summary>
    public int PriceOfReturn(Squad hero) => Content.Units[hero.Unit].Price + (Content.Rules.Healers.PerLevel * (hero.Level - 1));

    /// <summary>
    /// How much stronger an army would be with a champion who has come back and recovered, in gold as in <see cref="StrengthOf"/>. What
    /// they can teach nobody else there counts, too.
    /// </summary>
    /// <param name="army">Null when they would be alone.</param>
    internal int WorthOfReturn(int player, Squad hero, Army? army)
    {
        Squad back = hero.Copy();
        back.FigureHealth.AddRange(HealthWith(back, FixedMath.Whole));
        back.Mana = FullMana(player, back);
        List<Squad> others = army?.Squads ?? [];
        return StrengthOf([.. others, back]) - StrengthOf(others);
    }

    /// <summary>
    /// The places of a player where healers work, the best ones first, and those last where they can do nothing today because somebody
    /// has damaged the place. Any of them can bring back everybody who has fallen.
    /// </summary>
    public IReadOnlyList<Site> HealersOf(int player) =>
        [.. State.Sites.Where(site => site.Owner == player && HealingAt(site) > 0).OrderBy(site => site.IsResting).ThenByDescending(HealingAt)];

    /// <summary>
    /// The health of each figure of a squad after some healing. Living figures recover first. What is left over brings fallen ones back,
    /// so a surviving squad regrows.
    /// </summary>
    /// <param name="share">Part of the squad's full health, in basis points.</param>
    private protected List<int> HealthWith(Squad squad, int share)
    {
        UnitDef unit = Content.Units[squad.Unit];
        int full = Combat.AtLevel(Content.Rules, unit, unit.Health, squad.Level);
        return HealthWith(squad.FigureHealth, unit, full, FixedMath.ApplyBasisPoints(full * unit.Figures, share));
    }

    /// <param name="full">Health of an unhurt figure.</param>
    /// <param name="healing">Health that there is for all of them together.</param>
    private protected static List<int> HealthWith(IEnumerable<int> figures, UnitDef unit, int full, int healing)
    {
        List<int> health = [];
        foreach (int left in figures)
        {
            int given = Math.Min(healing, full - left);
            health.Add(left + given);
            healing -= given;
        }

        while (healing > 0 && health.Count < unit.Figures)
        {
            int given = Math.Min(healing, full);
            health.Add(given);
            healing -= given;
        }

        return health;
    }
}
