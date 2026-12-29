using Covenant.Core.Definitions;

namespace Covenant.Core.Campaigns;

/// <content>
/// What squads are called, see docs/design/titles-and-texts.md. Everybody who names one asks here, so that it has the same name everywhere.
/// </content>
public partial class CampaignView
{
    /// <summary>What a squad is called by the people that it comes from, or else the name of its unit.</summary>
    /// <param name="owner">Whom it follows, or <see cref="Player.Nobody"/>.</param>
    /// <param name="at">The place that it defends, if there is one. Where nobody rules, those who defend it are its people.</param>
    public string TitleOf(Squad squad, int owner, Site? at = null)
    {
        (FactionDef? people, string? culture, string? faith) = OriginOf(squad, owner, at);
        return Content.TitleOf(Content.Units[squad.Unit], people, culture, faith);
    }

    /// <summary>What there is to tell of a squad, see <see cref="GameContent.StoryOf"/>.</summary>
    /// <param name="owner">Whom it follows, or <see cref="Player.Nobody"/>.</param>
    /// <param name="at">The place that it defends, if there is one.</param>
    public string StoryOf(Squad squad, int owner, Site? at = null)
    {
        (FactionDef? people, string? culture, string? faith) = OriginOf(squad, owner, at);
        return Content.StoryOf(Content.Units[squad.Unit], people, culture, faith);
    }

    /// <summary>What there is to tell of its people, see <see cref="GameContent.StoryOfPeople"/>.</summary>
    /// <param name="owner">Whom it follows, or <see cref="Player.Nobody"/>.</param>
    /// <param name="at">The place that it defends, if there is one.</param>
    public string StoryOfPeople(Squad squad, int owner, Site? at = null)
    {
        (FactionDef? people, string? culture, string? faith) = OriginOf(squad, owner, at);
        return Content.StoryOfPeople(Content.Units[squad.Unit], people, culture, faith);
    }

    /// <summary>
    /// What a squad is called of which an event tells. It can be dead by now, or where the player does not see it. Then it counts as one of the
    /// people of its ruler.
    /// </summary>
    /// <param name="unit">Id of its unit.</param>
    public string TitleOf(int player, int squad, string unit) =>
        (FindSquad(squad) ?? State.Players[player].Fallen.Find(fallen => fallen.Hero.Id == squad)?.Hero) is { } known ? TitleOf(known, player)
            : Content.TitleOf(Content.Units[unit], State.Players[player].Faction);

    /// <summary>What a squad would be called that joins at a place. The people there give it its name.</summary>
    public string TitleOf(UnitDef unit, Site joinsAt) => Content.TitleOf(unit, State.Players[joinsAt.Owner].Faction, joinsAt.People?.Culture, joinsAt.People?.Faith);

    /// <summary>What a follower of one place would be called who stands guard at another one of their side.</summary>
    public string TitleOfGuard(Site from, Site to, UnitDef unit) => TitleOf(unit, TrainerOf(from, to, unit));

    /// <summary>What those are called whom <see cref="GuardsComingTo"/> lists.</summary>
    public IReadOnlyList<string> TitlesOfGuardsComingTo(Site site) =>
        [.. State.Journeys.Where(journey => journey.To == site.Id && journey.Owner == site.Owner && journey.Guard is not null).Select(journey => TitleOfGuard(journey.From, site, journey.Guard!))];

    /// <summary>What those are called who go this way to stand guard.</summary>
    public IReadOnlyList<string> TitlesOf(FollowerWay way) =>
        State.Sites.Find(site => site.Id == way.To) is { } goal ? [.. way.Guards.Select(guard => TitleOfGuard(way.From, goal, guard))] : [.. way.Guards.Select(guard => Content.Units[guard].Name)];

    /// <param name="from">Id of the place that they come from.</param>
    private string TitleOfGuard(string from, Site to, string unit) => TitleOfGuard(State.Sites.Find(site => site.Id == from) ?? to, to, Content.Units[unit]);

    private (FactionDef? People, string? Culture, string? Faith) OriginOf(Squad squad, int owner, Site? at) => squad.Culture == Squad.OfNoPeople ? default
        : (owner == Player.Nobody ? at?.People : State.Players[owner].Faction, squad.Culture, squad.Faith);
}
