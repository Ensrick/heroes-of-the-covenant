using Covenant.Core.Balance;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Campaigns;

/// <summary>What makes a deed a step harder.</summary>
public enum DeedHurdle
{
    /// <summary>The place is a town.</summary>
    Town,

    /// <summary>The place is a dangerous lair.</summary>
    StrongLair,

    /// <summary>Somebody there is as hard to notice as those who come.</summary>
    StealthyGuards,

    /// <summary>The champion is not alone, and others notice those who are along.</summary>
    Company,
}

/// <summary>What a champion could do at a place of others, and how likely it works.</summary>
/// <param name="Army">The one with which the champion marches.</param>
/// <param name="Refusal">Why they cannot do it now, as the key of a text. Null if they can.</param>
/// <param name="Odds">
/// In basis points. A player does not know guards whom they do not see, so for them it is what they have to expect, and it can be a
/// step harder.
/// </param>
/// <param name="Gold">What they would bring. Null for a lair, because nobody can tell from outside how much gold is there, and for whoever steals nothing.</param>
public sealed record DeedOffer(AbilityDef Ability, Army Army, Squad Squad, Site Site, string? Refusal, int Odds, int? Gold, IReadOnlyList<DeedHurdle> Hurdles);

/// <summary>What champions could steal and damage at places of others.</summary>
public partial class CampaignView
{
    /// <summary>
    /// Gold that can be stolen at a place now. This is the only one who knows what there is to take, and where. From a rival it is
    /// what the place itself makes in some turns, because nobody sees from outside who works there. Goods are worth one gold each.
    /// </summary>
    /// <param name="better">By how much whoever steals does it better, see <see cref="AbilityDef.Better"/>.</param>
    /// <remarks>In what a player knows there is no gold in lairs of others, see <see cref="DeedOffer.Gold"/>.</remarks>
    public int StealableAt(Site site, int better = 0)
    {
        PlaceDef place = PlaceOf(site);
        return Content.Rules.Deeds is not { } rules || site.IsRobbed ? 0
            : place.Kind == PlaceKind.Lair ? rules.FromLairWith(site.Loot, better)
            : DeedRules.More(rules.StolenTurns * (place.Income + place.Yields.Drink + place.Yields.Armaments + place.Yields.Crystal + place.Yields.Food), better);
    }

    /// <summary>Whether everybody there expects somebody like that, so that nobody can do a deed: in a whole realm, or in a lair of nobody.</summary>
    public bool IsOnWatch(Site site) => State.Turn < WatchedUntil(site);

    /// <summary>The first turn in which nobody is on watch there any more. It can be long ago.</summary>
    public int WatchedUntil(Site site) => site.Owner == Player.Nobody ? site.WatchUntil : State.Players[site.Owner].WatchUntil;

    /// <summary>For how many more turns of its owner a place is damaged, with the one that they play now. 0 for a place that is not.</summary>
    public int DamagedFor(Site site) => site.Rests + (site.IsResting && State.ActivePlayer == site.Owner ? 1 : 0);

    /// <summary>
    /// What the champions of a player who are close enough could do at a place, those with the best odds first. Offers that they
    /// cannot take now are among them, because a player wants to know why. What nobody ever does at such a place is not.
    /// </summary>
    public IReadOnlyList<DeedOffer> DeedsAt(Site site, int player) => Content.Rules.Deeds is not { } rules ? [] :
    [
        .. State.Armies.Where(army => army.Owner == player && Map.Grid.Distance(army.Position, site.Position) <= rules.Reach)
            .SelectMany(army => army.Squads, (army, squad) => (Army: army, Squad: squad))
            .SelectMany(champion => AbilitiesOf(champion.Squad).Where(ability => ability.Deed is { } deed && IsFor(deed, site, player)), (champion, ability) => DeedAt(champion.Army, champion.Squad, ability, site))
            .OrderBy(offer => offer.Refusal is null ? 0 : 1).ThenByDescending(offer => offer.Odds),
    ];

    /// <param name="ability">One of <see cref="AbilityKind.Deed"/>.</param>
    public DeedOffer DeedAt(Army army, Squad squad, AbilityDef ability, Site site)
    {
        (DeedRules? rules, DeedKind? deed) = (Content.Rules.Deeds, ability.Deed);
        if (rules is null || deed is null)
        {
            throw new ArgumentException($"{ability.Id} is no deed, or the rules know none.", nameof(ability));
        }

        PlaceDef place = PlaceOf(site);
        (bool IsThere, DeedHurdle Hurdle)[] hurdles =
        [
            (place.Kind == PlaceKind.Town, DeedHurdle.Town),
            (place.Kind == PlaceKind.Lair && place.Tier >= rules.StrongLair, DeedHurdle.StrongLair),
            (DefendersAt(site.Position).Exists(guard => Content.Units[guard.Unit].Stealthy), DeedHurdle.StealthyGuards),
            (army.Squads.Exists(other => other != squad && !Content.Units[other.Unit].Stealthy), DeedHurdle.Company),
        ];
        DeedHurdle[] harder = [.. hurdles.Where(hurdle => hurdle.IsThere).Select(hurdle => hurdle.Hurdle)];
        int step = harder.Length - rules.EasierAt.Count(level => squad.Level >= level) - (ability.Better > 0 ? 1 : 0);
        string? refusal = !IsFor(deed.Value, site, army.Owner) ? "refusal.no-deed-here"
            : Map.Grid.Distance(army.Position, site.Position) > rules.Reach ? "refusal.too-far-for-deed"
            : IsOnWatch(site) ? "refusal.on-watch"
            : deed == DeedKind.Steal && (site.IsRobbed || (place.Kind != PlaceKind.Lair && StealableAt(site) == 0)) ? "refusal.nothing-to-take"
            : squad.Study is not null ? "refusal.studying"
            : squad.Movement < rules.Movement ? "refusal.too-tired"
            : squad.FigureHealth.Sum() <= HarmTo(squad) ? "refusal.too-hurt"
            : null;
        return new DeedOffer(
            ability, army, squad, site, refusal, rules.Odds[Math.Clamp(step, 0, rules.Odds.Count - 1)],
            deed == DeedKind.Steal && place.Kind != PlaceKind.Lair ? StealableAt(site, ability.Better) : null, harder);
    }

    /// <summary>What a champion loses who is caught.</summary>
    internal int HarmTo(Squad squad)
    {
        UnitDef unit = Content.Units[squad.Unit];
        return FixedMath.ApplyBasisPoints(Combat.AtLevel(Content.Rules, unit, unit.Health, squad.Level) * unit.Figures, Content.Rules.Deeds?.Harm ?? 0);
    }

    /// <summary>
    /// Whether a player could ever do any deed at such a place, now or once nobody there is on watch any more. There is none at a place
    /// of their own, at a hamlet, or at a lair where nobody lives.
    /// </summary>
    public bool IsForDeeds(Site site, int player) => Array.Exists(Enum.GetValues<DeedKind>(), deed => IsFor(deed, site, player));

    /// <summary>Whether a player could ever do this at such a place: at larger places of rivals, and stealing also where creatures live.</summary>
    private bool IsFor(DeedKind deed, Site site, int player) => PlaceOf(site).Kind switch
    {
        PlaceKind.Lair => deed == DeedKind.Steal && site.Owner == Player.Nobody && site.EmptyUntil is null,
        PlaceKind.Town or PlaceKind.Village or PlaceKind.Temple => site.Owner != Player.Nobody && site.Owner != player,
        _ => false,
    };

    /// <summary>What a place itself makes every turn, without those who work there.</summary>
    private (int Income, Goods Yields) MadeBy(Site site) => LeftAt(site, (PlaceOf(site).Income, PlaceOf(site).Yields));

    /// <summary>What is left of something that is made at a place, if the place is damaged: only the food.</summary>
    private static (int Income, Goods Yields) LeftAt(Site site, (int Income, Goods Yields) made) => site.Rests > 0 ? (0, new Goods(Food: made.Yields.Food)) : made;
}
