using Covenant.Core.Balance;
using Covenant.Core.Definitions;

namespace Covenant.Core.Campaigns;

/// <content>
/// What somebody who casts knows, and how much mana they have. Both come from the town that they come from: its libraries and towers teach
/// nobody else. Battles, forecasts, the strength of an army, the cards and the computer all ask here.
/// </content>
public partial class CampaignView
{
    /// <summary>
    /// The spells that a squad knows: those of its faith that need no building, and those of the libraries that have taught it. Nobody
    /// without mana of their own knows any, and neither do creatures.
    /// </summary>
    public IReadOnlyList<SpellDef> SpellsOf(int owner, Squad squad) =>
        owner == Player.Nobody || Content.Units[squad.Unit].Mana == 0 ? [] : SpellsTaughtBy(owner, TaughtTo(owner, squad));

    /// <summary>
    /// Mana of a rested squad. The town that it comes from, artifacts and skills give more to those who have any, whatever their faith. Whoever
    /// only has some because of their path casts nothing with it, see <see cref="SpellsOf"/>, but heals with what is left, see <see cref="TendingOf"/>.
    /// </summary>
    public int FullMana(int owner, Squad squad)
    {
        UnitDef unit = Content.Units[squad.Unit];
        int learned = ManaOfPath(squad);
        if (unit.Mana + learned == 0)
        {
            return 0;
        }

        int lent = owner == Player.Nobody ? 0 : TaughtTo(owner, squad).Sum(building => Content.Buildings[building].Mana);
        return Combat.AtLevel(Content.Rules, unit, unit.Mana + lent + learned, squad.Level) + BenefitsOf([squad]).Sum(benefit => benefit.Mana);
    }

    /// <summary>Mana that somebody has at level 1 because of their path.</summary>
    private protected int ManaOfPath(Squad squad) => squad.Path is { } path ? Content.ManaOf(path, squad.PathStep) : 0;

    /// <summary>The town that somebody who casts comes from. Null as long as they have none, and for everybody else.</summary>
    public Site? HomeOf(Squad squad) => squad.HomeTown is { } home && Content.Units[squad.Unit].Mana > 0 ? State.Sites.Find(site => site.Id == home) : null;

    /// <summary>What somebody who casts knows from the day on which a place of a player takes them in: everything that a town teaches, and nothing elsewhere.</summary>
    public IReadOnlyList<SpellDef> SpellsForNewcomersAt(Site site) => SpellsTaughtBy(site.Owner, LessonsAt(site));

    /// <summary>The mana with which they set out from there, once they are rested.</summary>
    public int ManaForNewcomersAt(Site site, UnitDef unit, int level) => Combat.ManaOf(Content.Rules, unit, level, LessonsAt(site).Sum(building => Content.Buildings[building].Mana));

    /// <summary>How many squads in the armies of the owner of a town cast and come from there. Whatever is built there teaches them.</summary>
    public int CastersFrom(Site town) =>
        State.Armies.Where(army => army.Owner == town.Owner).Sum(army => army.Squads.Count(squad => squad.HomeTown == town.Id && Content.Units[squad.Unit].Mana > 0));

    /// <summary>Ids of the buildings of a town that teach those who cast and come from there.</summary>
    internal IEnumerable<string> LessonsAt(Site site) => PlaceOf(site).HasGuilds ? site.Buildings.Where(building => Content.Teaches(Content.Buildings[building])) : [];

    /// <summary>What stands in the town that a squad comes from and has not taught it yet. Nothing while somebody else holds that town.</summary>
    internal IReadOnlyList<string> LessonsFor(int owner, Squad squad) =>
        HomeOf(squad) is { } home && home.Owner == owner ? [.. LessonsAt(home).Except(squad.Taught)] : [];

    /// <summary>Ids of the buildings that have taught a squad, as far as this view knows them.</summary>
    private protected virtual IReadOnlyCollection<string> TaughtTo(int owner, Squad squad) => squad.Taught;

    private IReadOnlyList<SpellDef> SpellsTaughtBy(int owner, IEnumerable<string> buildings)
    {
        HashSet<string> teachers = [.. buildings];
        return [.. Content.SpellsOf(State.Players[owner].Faction.Faith).Where(spell => spell.Building is not { } building || teachers.Contains(building))];
    }
}
