using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>Says in words who is dead, who was only injured, and which temple brings back champions.</summary>
internal static class FallenText
{
    /// <summary>The short line about a building that does it.</summary>
    public const string Returns = "Brings back fallen champions";

    /// <summary>The same about a place that does it without any building, whoever owns it.</summary>
    public const string OfPlace = "Its owner can bring back fallen champions here, as at a temple in a town.";

    /// <summary>A word for the card of a squad that lies on the field and lives if its side wins, or that has come away from there.</summary>
    public const string Injured = "Injured";

    /// <summary>The same for everybody else who lies there.</summary>
    public const string Dead = "Dead";

    /// <summary>What a battle says of a squad in the moment when the last of it goes down.</summary>
    /// <param name="isOurs">Whether it fights for the player.</param>
    public static string Fate(bool isInjured, bool isOurs) => !isInjured ? Dead : $"{Injured}: lives if {(isOurs ? "you" : "they")} win";

    /// <summary>The same as a whole sentence, for a champion.</summary>
    /// <param name="who">Like "Your lord".</param>
    public static string Fate(string who, bool isInjured, bool isOurs) => isInjured ? $"{who} is injured, and lives if {(isOurs ? "you" : "they")} win." : $"{who} is dead.";

    /// <summary>
    /// For the explanation of a squad: how likely it is that it is only injured, and what that comes from. With the largest text there is
    /// room for a single line of it. Empty if nobody ever is.
    /// </summary>
    public static string ChanceOf(GameRules rules, UnitDef unit, int level) => rules.Injuries.ChanceOf(unit, level) is > 0 and var chance
        ? $"{(unit.Figures == 1 ? "Survives a fall" : "Lives if all fall")} in a victory: {chance / 100}% at level {level}" : string.Empty;

    /// <summary>
    /// The button that opens the window of a temple: only while somebody is dead whom it could bring back, or a temple of another faith.
    /// It is locked while the place is damaged.
    /// </summary>
    /// <param name="isOurs">Whether the place belongs to the player.</param>
    public static void Dress(Button button, PlayerView campaign, Site site, bool isOurs)
    {
        FallenHero[] fallen = isOurs && campaign.HasTemple(site) ? [.. campaign.State.Players[site.Owner].Fallen] : [];
        button.Visible = fallen.Length > 0;
        int here = fallen.Count(hero => campaign.BringsBack(site, hero.Hero));
        button.Disabled = site.IsResting;
        button.TooltipText = site.IsResting ? "This place is damaged. Nobody can come back here today."
            : (here == 0 ? "The temple can bring back nobody of yours." : $"The temple can bring back {Champions(here)} of yours who {(here == 1 ? "is" : "are")} dead.")
            + (here < fallen.Length ? $"\n{Champions(fallen.Length - here)} {(fallen.Length - here == 1 ? "needs" : "need")} a temple of another faith." : string.Empty);
    }

    /// <summary>Above the cards of the dead in the window of a temple.</summary>
    public static string Introduce(PlayerView campaign, Site place) =>
        $"You have {EffectText.Gold(campaign.State.Players[place.Owner].Gold)} gold. Whoever comes back stays here for the rest of the turn.\n"
            + "Your champions who are dead. They come back hardly alive, with all that they know and what is left of what they carried:";

    /// <summary>The card of a champion who is dead: who it is, what they know, and what it costs to bring them back.</summary>
    public static string Describe(PlayerView campaign, Site place, FallenHero fallen)
    {
        string skills = SkillText.Listed(campaign, [fallen.Hero]);
        string[] artifacts = [.. campaign.ArtifactsOf([fallen.Hero]).Select(artifact => artifact.Name)];
        string[] lines =
        [
            $"{NameOf(campaign, place.Owner, fallen.Hero)}, level {fallen.Hero.Level}",
            campaign.BringsBack(place, fallen.Hero) ? $"Bring back: {EffectText.Gold(campaign.PriceOfReturn(fallen.Hero))} gold" : $"Needs a temple of {FaithOf(campaign, place.Owner, fallen.Hero)}",
            skills,
            artifacts.Length == 0 ? string.Empty : $"Carries: {string.Join(", ", artifacts)}",
        ];
        return string.Join('\n', lines.Where(line => line.Length > 0));
    }

    /// <summary>Everything about a building that brings back champions, for its explanation.</summary>
    public static string About(GameContent content) =>
        $"It brings back champions who are dead and share the faith of the town, for as much as a new one costs and {content.Rules.Healers.PerLevel} gold for every level above the first";

    /// <summary>
    /// What a battle has cost the player: first every champion who is dead, with what brings them back, and then everybody who went down
    /// and was only injured.
    /// </summary>
    /// <param name="ours">Those who fought for the player.</param>
    public static IEnumerable<string> AfterBattle(GameSession session, IReadOnlyList<CampaignEvent> events, Fighters ours)
    {
        foreach (HeroFell fell in DeadIn(session, events))
        {
            string name = session.View.TitleOf(fell.Player, fell.Squad, fell.Unit);
            yield return $"{(fell.IsLord ? $"Your lord is dead: the {name}, level {fell.Level}." : $"Your {name}, level {fell.Level}, is dead.")} {WhoHelps(session, fell.Squad)}".TrimEnd();
        }

        HashSet<int> injured = [.. events.OfType<BattleResolved>().Single().Left.Where(left => left.IsInjured).Select(left => left.Squad).Intersect(ours.Squads.Select(fighter => fighter.Before.Squad))];
        string[] names =
        [
            .. session.HumanArmies.SelectMany(army => army.Squads).Concat(session.HumanPlaces.SelectMany(place => place.Defenders())).Where(squad => injured.Contains(squad.Id))
                .Select(squad => NameOf(session.View, session.HumanPlayer, squad)),
        ];
        if (names.Length > 0)
        {
            yield return $"Went down and {(names.Length == 1 ? "was" : "were")} only injured: {EffectText.Squads(names)}. {(names.Length == 1 ? "What is left of them is" : "What is left of each is")} hardly alive.";
        }
    }

    /// <summary>The title of the window after a battle. A champion who is dead stands in it, so that nobody misses that in a victory.</summary>
    /// <param name="result">Like "Victory".</param>
    public static string Title(GameSession session, IReadOnlyList<CampaignEvent> events, string result, bool isWon)
    {
        HeroFell[] dead = [.. DeadIn(session, events)];
        return dead.Length == 0 ? result
            : $"{result}{(isWon ? ", but" : ":")} {(dead.Length == 1 ? $"your {(dead[0].IsLord ? "lord" : session.View.TitleOf(dead[0].Player, dead[0].Squad, dead[0].Unit))} is dead" : $"{dead.Length} of your champions are dead")}";
    }

    /// <summary>What it costs to have somebody back, as a whole sentence.</summary>
    public static string PriceOf(PlayerView campaign, Squad hero) => $"The {NameOf(campaign, campaign.Viewer, hero)}, level {hero.Level}, comes back for {EffectText.Gold(campaign.PriceOfReturn(hero))} gold.";

    /// <summary>Where a temple would bring somebody back, for the middle of a sentence.</summary>
    public static string TempleOf(PlayerView campaign, Site place) => campaign.PlaceOf(place).BringsBack ? place.Name : $"the temple at {place.Name}";

    /// <summary>What brings back a champion who has just died: the closest temple, or where one can be built. What it costs, in any case.</summary>
    private static string WhoHelps(GameSession session, int squad)
    {
        PlayerView view = session.View;
        if (view.State.Players[session.HumanPlayer].Fallen.Find(fallen => fallen.Hero.Id == squad) is not { Hero: { } hero })
        {
            return string.Empty;
        }

        string price = $"for {EffectText.Gold(view.PriceOfReturn(hero))} gold";
        if (TempleFor(session, hero) is { } temple)
        {
            string who = TempleOf(view, temple);
            return $"{char.ToUpperInvariant(who[0])}{who[1..]} can bring them back {price}{(view.DamagedFor(temple) > 0 ? ", but not before the damage there is repaired" : string.Empty)}.";
        }

        if (TempleToBuild(session, hero) is not { } way)
        {
            return $"A temple of {FaithOf(view, session.HumanPlayer, hero)} could bring them back {price}, but no place of yours has room for one.";
        }

        if (ConstructionText.LeftOf(view, way.Site, way.Building) is { } left)
        {
            return $"The {way.Building.Name} at {way.Site.Name} can bring them back {price} once it stands: {left}.";
        }

        IReadOnlyList<BuildingDef> steps = session.Content.NeededFor(way.Building, way.Site.Buildings);
        string temples = session.HumanPlaces.Any(view.HasTemple) ? $"A temple of {FaithOf(view, session.HumanPlayer, hero)}" : "A temple";
        return $"{temples} can bring them back {price}, but you have none. Build {EffectText.Listed([.. steps.Select(step => step.Name)])} at {way.Site.Name}: {ConstructionText.CostOf(steps.Sum(step => step.Price), steps.Sum(step => step.Turns))}.{(view.DamagedFor(way.Site) > 0 ? " Nothing begins there before the damage is repaired." : string.Empty)}";
    }

    /// <summary>
    /// The place of the player that can bring somebody back and is closest to their lord, or to their first army or place without one. One
    /// that is damaged only comes if there is no other. Null for none.
    /// </summary>
    public static Site? TempleFor(GameSession session, Squad hero) => session.View.TemplesFor(session.HumanPlayer, hero, WhereWeAre(session)) is [{ } closest, ..] ? closest : null;

    /// <summary>Where the player could build a temple for somebody, or is building it, and which building that is. Null for nowhere.</summary>
    public static (Site Site, BuildingDef Building)? TempleToBuild(GameSession session, Squad hero) =>
        session.View.TemplesToBuild(session.HumanPlayer, hero) is [{ } first, ..] ? (first.Site, first.Way[^1]) : null;

    public static string NameOf(PlayerView campaign, int player, Squad hero) => campaign.TitleOf(hero, player);

    private static string FaithOf(PlayerView campaign, int player, Squad hero) => campaign.Content.Faiths[campaign.FaithOf(player, hero)].Name;

    private static string Champions(int count) => count == 1 ? "1 champion" : $"{count} champions";

    private static IEnumerable<HeroFell> DeadIn(GameSession session, IEnumerable<CampaignEvent> events) => events.OfType<HeroFell>().Where(fell => fell.Player == session.HumanPlayer);

    private static GridPoint WhereWeAre(GameSession session) =>
        (session.View.ArmyOfLord(session.HumanPlayer) ?? session.HumanArmies.FirstOrDefault())?.Position ?? session.HumanPlaces.Select(place => place.Position).FirstOrDefault();
}
