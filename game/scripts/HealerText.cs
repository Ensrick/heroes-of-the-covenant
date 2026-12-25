using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>Says in words what healers do for the army that stands at their place. They help nobody who is dead, see <see cref="FallenText"/>.</summary>
internal static class HealerText
{
    /// <summary>The button that opens their window: only where healers work, and locked while there is nobody whom they could help, or the place is damaged.</summary>
    /// <param name="isOurs">Whether the place belongs to the player.</param>
    public static void Dress(Button button, PlayerView campaign, Site site, bool isOurs)
    {
        button.Visible = isOurs && campaign.HealingAt(site) > 0;
        if (!button.Visible)
        {
            return;
        }

        HealingOffer offer = campaign.HealingOfferAt(site);
        button.Disabled = offer.Refusal is not null;
        button.TooltipText = offer.Refusal is { } reason ? WhyNot(reason) : $"They can heal {EffectText.Rooms(offer.Squads.Count)} here for {EffectText.Gold(offer.Price)} gold.";
    }

    /// <summary>Above everything else in the window: what the player has, what healers do, and what they ask if there is not enough gold for it.</summary>
    public static string Introduce(PlayerView campaign, Site place)
    {
        Player player = campaign.State.Players[place.Owner];
        HealingOffer offer = campaign.HealingOfferAt(place);
        return $"You have {EffectText.Gold(player.Gold)} gold. Whoever is healed stays here for the rest of the turn.\n"
            + $"Once in a turn healers give your army {Percent(campaign.HealingAt(place))} of its health, on top of rest. "
            + (offer.Refusal is { } reason ? WhyNot(reason) : $"{Wounded(offer.Squads.Count)} now{(offer.Price > player.Gold ? $", for {EffectText.Gold(offer.Price)} gold" : string.Empty)}.");
    }

    /// <summary>The short line about a building with healers.</summary>
    public static string Heals(BuildingDef building) => $"Heals armies here, {Percent(building.Healing)} in a turn";

    /// <summary>The same with all details.</summary>
    public static string About(GameContent content, BuildingDef building)
    {
        HealerRules rules = content.Rules.Healers;
        return $"Its healers give an army that stands here {Percent(building.Healing)} of its health once in a turn, on top of rest, for {Percent(rules.Price)} of what the wounds are worth.\n"
            + "They do nothing for the dead. A temple brings back champions";
    }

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
