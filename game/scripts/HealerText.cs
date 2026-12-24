using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>Says in words what healers do for the army that stands at their place, and for champions who have fallen.</summary>
internal static class HealerText
{
    public const string Returns = "Brings back fallen champions";

    /// <summary>The button that opens their window: only where healers work, and locked while there is nobody whom they could help, or the place is damaged.</summary>
    /// <param name="isOurs">Whether the place belongs to the player.</param>
    public static void Dress(Button button, PlayerView campaign, Site site, bool isOurs)
    {
        button.Visible = isOurs && campaign.HealingAt(site) > 0;
        if (!button.Visible)
        {
            return;
        }

        int fallen = campaign.State.Players[site.Owner].Fallen.Count;
        HealingOffer offer = campaign.HealingOfferAt(site);
        button.Disabled = site.IsResting || (offer.Refusal is not null && fallen == 0);
        button.TooltipText = site.IsResting ? WhyNot(offer.Refusal!) : $"{(offer.Refusal is { } reason ? WhyNot(reason) : $"They can heal {EffectText.Rooms(offer.Squads.Count)} here for {EffectText.Gold(offer.Price)} gold.")}\n"
            + (fallen == 0 ? "None of your champions has fallen." : $"They can bring back {(fallen == 1 ? "1 champion" : $"{fallen} champions")} of yours.");
    }

    /// <summary>Above everything else in the window: what the player has, what healers do, and what they ask if there is not enough gold for it.</summary>
    public static string Introduce(PlayerView campaign, Site place)
    {
        Player player = campaign.State.Players[place.Owner];
        HealingOffer offer = campaign.HealingOfferAt(place);
        return $"You have {EffectText.Gold(player.Gold)} gold. Whoever is healed or comes back stays here for the rest of the turn.\n"
            + $"Once in a turn healers give your army {Percent(campaign.HealingAt(place))} of its health, on top of rest. "
            + (offer.Refusal is { } reason ? $"{WhyNot(reason)}\n" : $"{Wounded(offer.Squads.Count)} now{(offer.Price > player.Gold ? $", for {EffectText.Gold(offer.Price)} gold" : string.Empty)}.\n")
            + (player.Fallen.Count == 0 ? "None of your champions has fallen." : "Your champions who have fallen. They come back hardly alive, with all that they know and without artifacts:");
    }

    /// <summary>The card of a champion who has fallen: who it is, what they know, and what it costs to bring them back.</summary>
    public static string Describe(PlayerView campaign, FallenHero fallen)
    {
        string skills = SkillText.Listed(campaign, [fallen.Hero]);
        return $"{campaign.Content.Units[fallen.Hero.Unit].Name}, level {fallen.Hero.Level}\nBring back: {EffectText.Gold(campaign.PriceOfReturn(fallen.Hero))} gold{(skills.Length > 0 ? $"\n{skills}" : string.Empty)}";
    }

    /// <summary>One of the two short lines about a building with healers. <see cref="Returns"/> is the other.</summary>
    public static string Heals(BuildingDef building) => $"Heals armies here, {Percent(building.Healing)} in a turn";

    /// <summary>The same with all details.</summary>
    public static string About(GameContent content, BuildingDef building)
    {
        HealerRules rules = content.Rules.Healers;
        return $"Its healers give an army that stands here {Percent(building.Healing)} of its health once in a turn, on top of rest, for {Percent(rules.Price)} of what the wounds are worth.\n"
            + $"They bring back champions who have fallen, for as much as a new one costs and {rules.PerLevel} gold for every level above the first";
    }

    /// <summary>
    /// For the news of a battle: where the player can bring back the champions who have just fallen, or what to build for it. Empty if
    /// none has, or if there is no town for it.
    /// </summary>
    /// <param name="fought">Ids of those who fought for the player.</param>
    public static string AfterDeath(GameSession session, IReadOnlySet<int> fought)
    {
        PlayerView view = session.View;
        string[] lost = [.. view.State.Players[session.HumanPlayer].Fallen.Where(fallen => fought.Contains(fallen.Hero.Id)).Select(fallen => session.Content.Units[fallen.Hero.Unit].Name).Distinct()];
        if (lost.Length == 0)
        {
            return string.Empty;
        }

        string who = $"your {EffectText.Listed(lost)}";
        return view.HealersOf(session.HumanPlayer) is [{ } place, ..] ? $"Healers at {place.Name} can bring back {who}."
            : TownFor(session) is { } town ? $"To bring back {who}, build {town.Building.Name} at {town.Site.Name}." : string.Empty;
    }

    /// <summary>The town of the player that has room for healers and needs the least before them. Null for none.</summary>
    public static (Site Site, BuildingDef Building)? TownFor(GameSession session) => session.HumanPlaces
        .SelectMany(site => session.View.BuildingsFor(site).Where(building => building.Healing > 0), (site, building) => (Site: site, Building: building))
        .OrderBy(way => session.Content.NeededFor(way.Building, way.Site.Buildings).Count).Select(way => ((Site, BuildingDef)?)way).FirstOrDefault();

    /// <summary>Why healers can do nothing for the army at their place, for the middle of a text.</summary>
    private static string WhyNot(string reason) => reason switch
    {
        "refusal.damaged" => "This place is damaged. Healers can help nobody here today.",
        "refusal.no-army-here" => "No army of yours stands here.",
        "refusal.nobody-wounded" => "Nobody here is wounded.",
        "refusal.healed-today" => "They have healed everybody here today.",
        _ => "Your wounded have marched too far today.",
    };

    private static string Wounded(int squads) => squads == 1 ? "1 squad needs it" : $"{squads} squads need it";

    private static string Percent(int share) => $"{share / 100}%";
}
