using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>Who works in the window that equips an army.</summary>
[Flags]
internal enum EquipBy
{
    Smiths = 1,
    Temple = 2,
    Both = Smiths | Temple,
}

/// <summary>Says in words what smiths and temple can do for the army that stands at their place.</summary>
internal static class SmithText
{
    /// <summary>The button that opens their window: only where smiths or a temple work, and locked while nobody is there whom they could equip.</summary>
    /// <param name="isOurs">Whether the place belongs to the player.</param>
    public static void Dress(Button button, PlayerView campaign, Site site, bool isOurs)
    {
        (int craft, int blessing) = isOurs ? (campaign.CraftAt(site), campaign.BlessingAt(site)) : (0, 0);
        button.Visible = craft > 0 || blessing > 0;
        button.Disabled = campaign.ArmyFor(site) is null;
        string[] about =
        [
            button.Disabled ? "Bring an army here to equip it." : "For the army that stands here.",
            .. craft > 0 ? [$"Smiths make weapons and armour up to +{craft}."] : Array.Empty<string>(),
            .. blessing > 0 ? [$"The temple consecrates them, up to +{blessing}."] : Array.Empty<string>(),
        ];
        button.TooltipText = string.Join('\n', about);
    }

    /// <summary>
    /// Above the squads in the window: what the player has, what it costs besides the gold, and what everybody who works there is good for.
    /// </summary>
    public static string Introduce(PlayerView campaign, Site place)
    {
        GameContent content = campaign.Content;
        Player player = campaign.State.Players[place.Owner];
        string smiths = content.Rules.Equipment.EveryStep is { } better ? $": with every + your squads {EffectText.Does(better)}" : string.Empty;
        (int craft, int blessing) = (campaign.CraftAt(place), campaign.BlessingAt(place));
        return string.Join('\n',
        [
            $"You have {EffectText.Gold(player.Gold)} gold. Whoever is equipped stays here for the rest of the turn.",
            .. craft > 0 ? [$"Smiths, up to +{craft}{smiths}."] : Array.Empty<string>(),
            .. blessing > 0 ? [$"Temple, up to +{blessing}: with every + your squads {BlessingText.Does(content, player.Faction)}."] : Array.Empty<string>(),
        ]);
    }

    /// <summary>
    /// The card of a squad: who it is, what it gets for how much gold, and for infantry the way in which it will fight. If nobody
    /// can do anything for it, the second line says why.
    /// </summary>
    /// <param name="by">Whom the player has asked.</param>
    public static string Describe(PlayerView campaign, Site place, KitOffer offer, Grip? grip, EquipBy by)
    {
        (Squad squad, UnitDef unit) = (offer.Squad, campaign.Content.Units[offer.Squad.Unit]);
        (int craft, int blessing) = (squad.Kit?.Craft ?? 0, squad.Kit?.Blessing ?? 0);
        string forged = craft >= campaign.CraftAt(place) ? "other weapons" : $"+{craft} to +{campaign.CraftAt(place)}";
        string blessed = blessing > 0 ? $"consecrated +{blessing} to +{campaign.BlessingAt(place)}" : BlessingText.NameOf(campaign.BlessingAt(place));
        string[] has = [.. by.HasFlag(EquipBy.Smiths) ? [$"+{craft}"] : Array.Empty<string>(), .. by.HasFlag(EquipBy.Temple) ? [BlessingText.NameOf(blessing)] : Array.Empty<string>()];
        string change = offer.Refusal switch
        {
            // With both of them the price comes first, and in small letters what it is for.
            null when offer is { ForSmiths: > 0, ForTemple: > 0 } => $"{offer.Price} gold\n{forged}, {blessed}",
            null => $"{(offer.ForSmiths > 0 ? forged : blessed)}: {offer.Price} gold",
            "refusal.nothing-better" => $"{string.Join(", ", has)}, the best here",
            "refusal.has-new-set" => "gets a new set today",
            _ => "tired until next turn",
        };
        string way = offer.ForSmiths > 0 && unit.GripFor(campaign.State.Players[place.Owner].Faction, squad.Kit) is { } usual
            ? $"\n{KitText.NameOf(grip ?? usual).ToLowerInvariant()}{(WeaponsOf(campaign.Content, unit).Length > 1 ? ", weapon by lot" : string.Empty)}" : string.Empty;
        return $"{unit.Name}, level {squad.Level}\n{change}{way}";
    }

    /// <summary>The same with everything that it changes, while the mouse rests on it.</summary>
    public static string Explain(PlayerView campaign, Site place, KitOffer offer, Grip? grip)
    {
        (GameContent content, FactionDef faction) = (campaign.Content, campaign.State.Players[place.Owner].Faction);
        (Squad squad, UnitDef unit) = (offer.Squad, content.Units[offer.Squad.Unit]);
        string now = $"{unit.Name}, level {squad.Level}\nNow: {KitText.ThingsOf(content, unit, faction, squad.Kit)}";
        if (offer.Refusal is not null)
        {
            return now;
        }

        bool isForged = offer.ForSmiths > 0;
        Kit then = (squad.Kit ?? new Kit(0)) with { Blessing = offer.ForTemple > 0 ? campaign.BlessingAt(place) : squad.Kit?.Blessing ?? 0 };
        then = isForged ? new Kit(Math.Max(campaign.CraftAt(place), then.Craft), Grip: grip ?? unit.GripFor(faction, squad.Kit), Blessing: then.Blessing) : then;
        string change = KitText.Changes(content, unit, faction, squad.Kit, then);
        WeaponShape[] weapons = WeaponsOf(content, unit);
        return $"{now}\nChange: {(change.Length > 0 ? change : "as strong as before")}"
            + (isForged && then.Grip is not null && weapons.Length > 1 ? $"\nWhich weapons they get is drawn by lot, from {EffectText.Listed([.. weapons.Select(KitText.Several)])}. All are equally good." : string.Empty);
    }

    /// <summary>What a squad looks like in the window: with what it carries, but in the way to fight that the player has chosen for the infantry.</summary>
    public static Kit? KitFor(GameContent content, KitOffer offer, Grip? grip) =>
        grip is not null && offer.ForSmiths > 0 && content.Units[offer.Squad.Unit].Arms is { Hands: true } ? (offer.Squad.Kit ?? new Kit(0)) with { Grip = grip } : offer.Squad.Kit;

    /// <summary>What the smiths have made and the temple has consecrated, for the line at the top.</summary>
    /// <param name="forged">What squads carry whom the smiths have equipped.</param>
    /// <param name="blessed">The same for the temple. Many are in both.</param>
    public static string Tell(GameContent content, FactionDef faction, IReadOnlyDictionary<Squad, Kit> forged, IReadOnlyDictionary<Squad, Kit> blessed)
    {
        if (forged.Keys.Union(blessed.Keys).ToArray() is [{ } only])
        {
            (UnitDef unit, Kit kit) = (content.Units[only.Unit], blessed.GetValueOrDefault(only) ?? forged[only]);
            string things = KitText.NameOf(content, unit, faction, kit);
            return $"{unit.Name}: {(things.Length > 0 ? things : "weapons and armour")}{KitText.HowMade(kit)}.";
        }

        List<string> news = [];
        if (forged.Count > 0)
        {
            int best = forged.Values.Max(kit => kit.Craft);
            news.Add(forged.Values.All(kit => kit.Craft == best) ? $"{Squads(forged.Count)} {KitText.Made(best)} weapons and armour now, +{best}."
                : $"{Squads(forged.Count)} better weapons and armour now, up to +{best}.");
        }

        if (blessed.Count > 0)
        {
            news.Add($"{Squads(blessed.Count)} consecrated {(forged.Count > 0 ? "ones" : "weapons and armour now")}, +{blessed.Values.Max(kit => kit.Blessing)}.");
        }

        return string.Join(' ', news);

        static string Squads(int count) => count == 1 ? "1 squad has" : $"{count} squads have";
    }

    /// <summary>Whom a player pays for who has not enough gold for everybody, like "2 Light Infantry and Archer".</summary>
    public static string NamesOf(GameContent content, IReadOnlyList<KitOffer> paid) =>
        EffectText.Listed([.. paid.GroupBy(offer => offer.Squad.Unit).Select(squads => $"{(squads.Count() > 1 ? $"{squads.Count()} " : string.Empty)}{content.Units[squads.Key].Name}")]);

    /// <summary>All weapons that the smiths can draw for a squad. None if it keeps the kind that it has.</summary>
    private static WeaponShape[] WeaponsOf(GameContent content, UnitDef unit) => [.. content.FamiliesOf(unit).SelectMany(family => family)];
}
