using Covenant.Core.Definitions;

namespace Covenant.Core.Campaigns;

/// <summary>What a place can do for one champion about one path.</summary>
/// <param name="Price">Gold that it costs, also if there is not enough of it. 0 where they cannot take it.</param>
/// <param name="Turns">How long it takes. 0 where they cannot take it.</param>
/// <param name="Refusal">Why they cannot, as the key of a text. Null if they can. It says nothing about gold.</param>
public sealed record PathOffer(PathDef Path, int Price, int Turns, string? Refusal);

/// <content>What a champion can become besides what they are, for how much, and why not. The rules, the windows, the list, reports and the computer all ask here.</content>
public partial class CampaignView
{
    /// <summary>The path that a champion is on, or null.</summary>
    public PathDef? PathOf(Squad champion) => champion.Path is { } path ? Content.Paths.GetValueOrDefault(path) : null;

    /// <summary>Whether champions of any kind can begin a path at a place.</summary>
    public bool HasPaths(Site site) => site.Buildings.Exists(building => Content.Buildings[building].BeginsPaths);

    /// <summary>
    /// The paths that a champion can take or could take at a place, sorted by id. Nothing for whoever is on one, because nobody ever leaves it,
    /// and nothing for others than champions.
    /// </summary>
    public IReadOnlyList<PathOffer> PathsAt(Site site, Squad champion) => champion.Path is not null || !HasPaths(site) ? []
        : [.. LessonsOfPathsAt(site).Where(lesson => lesson.Step == 1).Select(lesson => Content.Paths[lesson.Path]).Where(path => path.Units.Contains(champion.Unit))
            .DistinctBy(path => path.Id).OrderBy(path => path.Id, StringComparer.Ordinal).Select(path => PathAt(site, champion, path))];

    /// <summary>
    /// The one answer to whether a champion can take a path at a place, for how much, and why not. They need the level for it, and take
    /// one path at most in all their life.
    /// </summary>
    public PathOffer PathAt(Site site, Squad champion, PathDef path)
    {
        PathRules rules = Content.Rules.Paths;
        string? refusal = !path.Units.Contains(champion.Unit) ? "refusal.other-path"
            : champion.Path is not null ? "refusal.has-path"
            : !LessonsOfPathsAt(site).Any(lesson => lesson.Path == path.Id && lesson.Step == 1) ? "refusal.path-not-taught"
            : ArmyFor(site)?.Squads.Exists(squad => squad.Id == champion.Id) != true ? "refusal.not-at-school"
            : site.IsResting ? "refusal.damaged"
            : champion.Study is not null ? "refusal.studying"
            : champion.Level < rules.Level ? "refusal.level-for-path"
            : null;
        return refusal is not null ? new PathOffer(path, 0, 0, refusal) : new PathOffer(path, rules.Price, rules.Turns, null);
    }

    /// <summary>Whether a champion can begin any path at the place where they stand, if there is the gold for it.</summary>
    public bool CanTakePathAt(Site site, Squad champion) => PathsAt(site, champion).Any(offer => offer.Refusal is null);

    /// <summary>The champions of the owner who stand at a place and could take a path there one day, in the order of the army.</summary>
    public IReadOnlyList<Squad> ChoosersAt(Site site) => !HasPaths(site) ? [] : [.. (ArmyFor(site)?.Squads ?? []).Where(squad => PathsAt(site, squad).Count > 0)];

    /// <summary>
    /// How many steps of a path the places of a player teach. Each step of an academy is one, and the best academy counts, wherever it stands. At
    /// least one, because nobody is on a path without the first.
    /// </summary>
    public int StepsTaught(int player, string path) => State.Sites.Where(site => site.Owner == player).SelectMany(LessonsOfPathsAt)
        .Where(lesson => lesson.Path == path).Select(lesson => lesson.Step).DefaultIfEmpty(1).Max();

    private IEnumerable<PathLesson> LessonsOfPathsAt(Site site) => site.Buildings.SelectMany(building => Content.Buildings[building].Paths ?? []);

    /// <summary>The districts whose schools teach a champion: that of their guild, and the one that their path opens to them.</summary>
    internal IEnumerable<string> GuildsOf(Squad squad) => ((string?[])[Content.Units[squad.Unit].SchoolDistrict, PathOf(squad)?.Guild]).OfType<string>().Distinct();
}
