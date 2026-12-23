using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>Says in words what smiths can do for the army that stands at their place.</summary>
internal static class SmithText
{
    /// <summary>The button that opens their window: only where smiths work, and locked while nobody is there whom they could equip.</summary>
    /// <param name="isOurs">Whether the place belongs to the player.</param>
    public static void Dress(Button button, PlayerView campaign, Site site, bool isOurs)
    {
        int craft = isOurs ? campaign.CraftAt(site) : 0;
        button.Visible = craft > 0;
        button.Disabled = campaign.ArmyFor(site) is null;
        button.TooltipText = button.Disabled ? $"Bring an army here to equip it.\nSmiths make weapons and armour up to +{craft} here."
            : $"Smiths make better weapons and armour, up to +{craft}, for the army that stands here.";
    }

    /// <summary>Above the squads in the window: what the player has, what it is good for, and what it costs besides the gold.</summary>
    public static string Introduce(GameContent content, int craft, int gold)
    {
        string step = content.Rules.Equipment.Step is { } better ? $" With every + your squads {EffectText.Does(better)}." : string.Empty;
        return $"You have {EffectText.Gold(gold)} gold. Smiths make weapons and armour up to +{craft} here.{step} Whoever is equipped stays here for the rest of the turn.";
    }

    /// <summary>
    /// The card of a squad: who it is, what it gets for how much gold, and for infantry the way in which it will fight. If the
    /// smiths can do nothing for it, the second line says why.
    /// </summary>
    public static string Describe(GameContent content, SmithOffer offer, FactionDef faction, int craft, Grip? grip)
    {
        (Squad squad, UnitDef unit) = (offer.Squad, content.Units[offer.Squad.Unit]);
        int now = squad.Kit?.Craft ?? 0;
        string change = offer.Refusal switch
        {
            null when now >= craft => $"other weapons: {offer.Price} gold",
            null => $"+{now} to +{craft}: {offer.Price} gold",
            "refusal.nothing-better" => $"+{now}, the best here",
            "refusal.has-new-set" => "gets a new set today",
            _ => "tired until next turn",
        };
        string way = unit.GripFor(faction, squad.Kit) is { } usual && offer.Refusal is null
            ? $"\n{KitText.NameOf(grip ?? usual).ToLowerInvariant()}{(WeaponsOf(content, unit).Length > 1 ? ", weapon by lot" : string.Empty)}" : string.Empty;
        return $"{unit.Name}, level {squad.Level}\n{change}{way}";
    }

    /// <summary>The same with everything that it changes, while the mouse rests on it.</summary>
    public static string Explain(GameContent content, SmithOffer offer, FactionDef faction, int craft, Grip? grip)
    {
        (Squad squad, UnitDef unit) = (offer.Squad, content.Units[offer.Squad.Unit]);
        string now = $"{unit.Name}, level {squad.Level}\nNow: {KitText.ThingsOf(content, unit, faction, squad.Kit)}";
        if (offer.Refusal is not null)
        {
            return now;
        }

        Kit then = new(Math.Max(craft, squad.Kit?.Craft ?? 0), Grip: grip ?? unit.GripFor(faction, squad.Kit));
        string change = KitText.Changes(content, unit, faction, squad.Kit, then);
        WeaponShape[] weapons = WeaponsOf(content, unit);
        return $"{now}\nChange: {(change.Length > 0 ? change : "as strong as before")}"
            + (then.Grip is not null && weapons.Length > 1 ? $"\nWhich weapons they get is drawn by lot, from {EffectText.Listed([.. weapons.Select(KitText.Several)])}. All are equally good." : string.Empty);
    }

    /// <summary>What a squad looks like in the window: with what it carries, but in the way to fight that the player has chosen for the infantry.</summary>
    public static Kit? KitFor(GameContent content, SmithOffer offer, Grip? grip) =>
        grip is not null && offer.Refusal is null && content.Units[offer.Squad.Unit].Arms is { Hands: true } ? (offer.Squad.Kit ?? new Kit(0)) with { Grip = grip } : offer.Squad.Kit;

    /// <summary>What the smiths have made, for the line at the top.</summary>
    public static string Tell(GameContent content, FactionDef faction, IReadOnlyList<(Squad Squad, Kit Kit)> equipped)
    {
        if (equipped is [(Squad only, Kit kit)])
        {
            UnitDef unit = content.Units[only.Unit];
            string made = KitText.Made(kit.Craft);
            return KitText.NameOf(content, unit, faction, kit) is { Length: > 0 } things ? $"{unit.Name}: {things}, {made} +{kit.Craft}." : $"{unit.Name}: {made} weapons and armour, +{kit.Craft}.";
        }

        int best = equipped.Max(squad => squad.Kit.Craft);
        return equipped.All(squad => squad.Kit.Craft == best) ? $"{equipped.Count} squads have {KitText.Made(best)} weapons and armour now, +{best}."
            : $"{equipped.Count} squads have better weapons and armour now, up to +{best}.";
    }

    /// <summary>All weapons that the smiths can draw for a squad. None if it keeps the kind that it has.</summary>
    private static WeaponShape[] WeaponsOf(GameContent content, UnitDef unit) => [.. content.FamiliesOf(unit).SelectMany(family => family)];
}
