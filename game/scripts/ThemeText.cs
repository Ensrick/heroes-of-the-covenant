using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Game;

/// <summary>
/// All sentences about those who belong to nobody, and about whoever joins the player. The names and lines come from the packs, see
/// <see cref="Themes"/>. A name never stands inside a sentence, only before a colon, a comma or a full stop and before "in sight", because
/// nobody knows whether it is one or many. Where there is no line, the sentences do without.
/// </summary>
internal static class ThemeText
{
    /// <summary>A plate on the map breaks a line after about so many letters.</summary>
    private const int LettersOnPlate = 45;

    /// <summary>Whose army it is, like "Wolf pack", or the name of a player.</summary>
    public static string NameOf(GameSession session, Army army) =>
        army.Owner == Player.Nobody && Themes.Of(session.Content, army) is { } theme ? theme.Name : session.NameOf(army.Owner);

    /// <summary>Who holds a place for nobody.</summary>
    public static string NameOf(GameSession session, Site site) => Themes.Of(session.Content, site)?.Name ?? "Guards";

    /// <summary>Whether a pack says who holds a place.</summary>
    public static bool IsKnown(GameContent content, Site site) => Themes.Of(content, site) is not null;

    /// <summary>What one sees or hears of a band. Empty for the army of a player.</summary>
    public static string LineOf(GameSession session, Army army) => army.Owner == Player.Nobody ? Themes.LineOf(session.Content, army) : string.Empty;

    /// <summary>For the plate at the mouse, below the numbers. With the largest text there is only room for those.</summary>
    public static string OnPlate(string line, bool isCrowded) => isCrowded ? string.Empty : Widgets.Wrapped(line, LettersOnPlate);

    /// <summary>For the list at the left, which has the strength in a line of its own.</summary>
    public static string InSight(GameSession session, Army army) => $"{NameOf(session, army)} in sight";

    /// <summary>For the message at the top, when somebody has come into sight.</summary>
    public static string Sighted(GameSession session, Army army, bool hasLine = true) =>
        And($"{InSight(session, army)}, strength {session.View.StrengthOf(army.Squads)}.", hasLine ? LineOf(session, army) : string.Empty);

    /// <summary>For the message at the top, when the player asks who that is.</summary>
    public static string About(GameSession session, Army army) =>
        And($"{NameOf(session, army)}, strength {session.View.StrengthOf(army.Squads)}.", LineOf(session, army));

    /// <summary>
    /// For the panel of a place: who holds it for nobody, or what they have left behind in a lair. The name is what ties a lair to
    /// its bands. Empty for all other places.
    /// </summary>
    /// <param name="isShort">Whether there is only room for the name.</param>
    public static string At(GameContent content, Site site, bool isShort = false)
    {
        string line = Themes.LineAt(content, site);
        return Themes.MomentAt(content, site) switch
        {
            null => string.Empty,
            Moment.Empty => line,
            _ => Themes.Of(content, site) is not { } theme ? string.Empty : isShort ? $"{theme.Name}." : And($"{theme.Name}.", line),
        };
    }

    /// <summary>Who has taken a place from the player, if they belong to nobody. Empty if that says no more than <paramref name="who"/>.</summary>
    /// <param name="who">What the news call them already.</param>
    public static string TakenBy(GameContent content, Site site, string who) =>
        site.Owner == Player.Nobody && Themes.Of(content, site) is { } theme && theme.Name != who ? theme.Name : string.Empty;

    /// <summary>What one sees or hears of somebody whom the player can recruit at a place of theirs, or has recruited there.</summary>
    public static string OfRecruit(PlayerView view, Site place, UnitDef unit) => LineOf(view, unit, view.PeopleOf(place), place.Id);

    /// <summary>The same for mercenaries. Nobody sends them.</summary>
    public static string OfMercenary(PlayerView view, Squad squad) => LineOf(view, view.Content.Units[squad.Unit], people: null, $"hired-{squad.Id}");

    /// <summary>For whoever was held captive in a lair.</summary>
    public static string OfCaptive(PlayerView view, CaptiveFreed freed) => LineOf(view, view.Content.Units[freed.Unit], people: null, freed.Site);

    /// <summary>For an army that comes by an event, one line for each kind of troops. If there are several, each says who it is about.</summary>
    /// <param name="id">That of the event.</param>
    public static string OfTroops(PlayerView view, IReadOnlyList<SquadSpec> troops, string id)
    {
        FactionDef ours = view.State.Players[view.Viewer].Faction;
        UnitDef[] units = [.. troops.Select(squad => view.Content.Units[view.Content.VersionFor(ours, squad.Unit)]).Distinct()];
        return string.Join('\n', units.Select(unit => (unit.Name, Line: LineOf(view, unit, people: null, id))).Where(unit => unit.Line.Length > 0)
            .Select(unit => units.Length == 1 ? unit.Line : $"{unit.Name}: {unit.Line}"));
    }

    /// <summary>The explanation of a card, with a line below it, after some space. With the largest text the explanation needs all the room there is.</summary>
    public static string Below(string explanation, string line, bool isCrowded) => isCrowded || line.Length == 0 ? explanation : $"{explanation}\n\n{line}";

    /// <summary>One sentence after the other.</summary>
    public static string And(string sentence, string line) => line.Length == 0 ? sentence : $"{sentence} {line}";

    private static string LineOf(PlayerView view, UnitDef unit, FactionDef? people, string where) =>
        Themes.ForRecruit(view.Content, unit, people, view.State.Players[view.Viewer].Faction, where);
}
