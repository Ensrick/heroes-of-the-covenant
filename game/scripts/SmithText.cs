using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>Who works in the window that equips an army.</summary>
[Flags]
internal enum EquipBy
{
    Workshops = 1,
    Temple = 2,
    Both = Workshops | Temple,
}

/// <summary>Says in words what workshops and temple can do for the army that stands at their place.</summary>
internal static class SmithText
{
    /// <summary>The button that opens their window: only where a workshop or a temple is, and locked while nobody is there whom they could equip.</summary>
    /// <param name="isOurs">Whether the place belongs to the player.</param>
    public static void Dress(Button button, PlayerView campaign, Site site, bool isOurs)
    {
        (string, int)[] workshops = isOurs ? WorkshopsAt(campaign, site) : [];
        int blessing = isOurs ? campaign.BlessingAt(site) : 0;
        button.Visible = workshops.Length > 0 || blessing > 0;
        button.Disabled = campaign.ArmyFor(site) is null;
        string[] about =
        [
            button.Disabled ? "Bring an army here to equip it." : "For the army that stands here.",
            .. workshops.Length > 0 ? Kit.Kinds.Where(kind => campaign.CraftAt(site, kind) > 0).Select(kind => $"{WorkerFor(campaign, site, kind)}: better {KitText.NameOf(kind)}, up to +{campaign.CraftAt(site, kind)}.") : [],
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
        (string Name, int Steps)[] workshops = WorkshopsAt(campaign, place);
        int blessing = campaign.BlessingAt(place);
        return string.Join('\n',
        [
            $"You have {EffectText.Gold(player.Gold)} gold. Whoever is equipped stays here for the rest of the turn.",
            .. workshops.Length > 0 ? [$"Here work: {string.Join(", ", workshops.Select(workshop => $"{workshop.Name} up to +{workshop.Steps}"))}."] : Array.Empty<string>(),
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
        int blessing = squad.Kit?.Blessing ?? 0;
        string forged = Better(unit, squad.Kit, offer.Then) is { Length: > 0 } better ? better : "other weapons";
        string blessed = blessing > 0 ? $"consecrated +{blessing} to +{campaign.BlessingAt(place)}" : BlessingText.NameOf(campaign.BlessingAt(place));
        string made = by.HasFlag(EquipBy.Workshops) ? InShort(unit, squad.Kit, campaign.MadeAt(place)) : string.Empty;
        string[] has = [.. made.Length > 0 ? [made] : Array.Empty<string>(), .. by.HasFlag(EquipBy.Temple) && blessing > 0 ? [BlessingText.NameOf(blessing)] : Array.Empty<string>()];
        string change = offer.Refusal switch
        {
            // With both of them the price comes first, and in small letters what it is for.
            null when offer is { ForSmiths: > 0, ForTemple: > 0 } => $"{offer.Price} gold\n{forged}, {blessed}",
            null => $"{(offer.ForSmiths > 0 ? forged : blessed)}: {offer.Price} gold",
            "refusal.nothing-better" => has.Length > 0 ? $"{string.Join(", ", has)}, the best here" : "nothing better for them here",
            "refusal.not-for-them" => "nothing for them here",
            "refusal.has-new-set" => "gets a new set today",
            _ => "tired until next turn",
        };
        string way = offer.IsDrawn && unit.GripFor(campaign.State.Players[place.Owner].Faction, squad.Kit) is { } usual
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

        string change = KitText.Changes(content, unit, faction, squad.Kit, offer.Then);
        WeaponShape[] weapons = WeaponsOf(content, unit);
        return $"{now}\nChange: {(change.Length > 0 ? change : "as strong as before")}"
            + (offer.IsDrawn && weapons.Length > 1 ? $"\nWhich weapons they get is drawn by lot, from {EffectText.Listed([.. weapons.Select(KitText.Several)])}. All are equally good." : string.Empty);
    }

    /// <summary>What a squad looks like in the window: with what it carries, but in the way to fight that the player has chosen for the infantry.</summary>
    public static Kit? KitFor(GameContent content, KitOffer offer, Grip? grip) =>
        grip is not null && offer.IsDrawn && content.Units[offer.Squad.Unit].Arms is { Hands: true } ? (offer.Squad.Kit ?? new Kit(0)) with { Grip = grip } : offer.Squad.Kit;

    /// <summary>
    /// The same with the armour that they make for it, because a pack can show better armour with other pictures. The figures that the
    /// game draws itself only show how good the best things are that somebody has now.
    /// </summary>
    public static Kit? KitThen(GameContent content, KitOffer offer, Grip? grip) =>
        offer.Then is { } then ? (KitFor(content, offer, grip) ?? new Kit(0)).With(GearKind.Armour, then.StepsOf(GearKind.Armour)) : KitFor(content, offer, grip);

    /// <summary>What the workshops have made and the temple has consecrated, for the line at the top.</summary>
    /// <param name="forged">What squads carry whom the workshops have equipped.</param>
    /// <param name="blessed">The same for the temple. Many are in both.</param>
    public static string Tell(GameContent content, FactionDef faction, IReadOnlyDictionary<Squad, Kit> forged, IReadOnlyDictionary<Squad, Kit> blessed)
    {
        if (forged.Keys.Union(blessed.Keys).ToArray() is [{ } only])
        {
            (UnitDef unit, Kit kit) = (content.Units[only.Unit], blessed.GetValueOrDefault(only) ?? forged[only]);
            string things = KitText.NameOf(content, unit, faction, kit);
            return $"{unit.Name}: {(things.Length > 0 ? things : "weapons and armour")}{KitText.HowMade(unit, kit)}.";
        }

        List<string> news = [];
        if (forged.Count > 0)
        {
            int[] steps = [.. forged.SelectMany(entry => GameContent.NumbersOf(content.Units[entry.Key.Unit], entry.Value)).Select(number => number.Steps).Distinct()];
            int best = steps.Max();
            news.Add(steps.Length == 1 ? $"{Squads(forged.Count)} {KitText.Made(best)} weapons and armour now, +{best}."
                : $"{Squads(forged.Count)} better weapons and armour now, up to +{best}.");
        }

        if (blessed.Count > 0)
        {
            news.Add($"{Squads(blessed.Count)} consecrated {(forged.Count > 0 ? "ones" : "weapons and armour now")}, +{blessed.Values.Max(kit => kit.Blessing)}.");
        }

        return string.Join(' ', news);

        static string Squads(int count) => count == 1 ? "1 squad has" : $"{count} squads have";
    }

    /// <summary>
    /// For the owner of a game that is older than the workshops: what its smiths have become, where, and what that costs. Empty if they
    /// had none.
    /// </summary>
    public static string TellMoved(PlayerView campaign, IEnumerable<Moved> moved)
    {
        GameContent content = campaign.Content;
        Moved[] ours = [.. moved.Where(entry => entry.Owner == campaign.Viewer)];

        // Every step says so for itself, but only the best one of each workshop is worth a word.
        string[] towns = [.. ours.GroupBy(entry => entry.Site).Select(entries =>
        {
            string[] ids = [.. entries.Select(entry => entry.Building)];
            string names = EffectText.Listed([.. ids.Where(id => !Array.Exists(ids, other => content.Buildings[other].After == id)).Select(id => content.Buildings[id].Name)]);
            return $"{names} in {campaign.State.Sites.Single(site => site.Id == entries.Key).Name}";
        })];
        return towns.Length == 0 ? string.Empty
            : $"Your smiths make better weapons and armour in the guilds now: {string.Join(", ", towns)}. They need {EffectText.Amounts(0, Goods.Sum(ours.Select(entry => content.Buildings[entry.Building].Needs)))} per turn.";
    }

    /// <summary>Whom a player pays for who has not enough gold for everybody, like "2 Light Infantry and Archer".</summary>
    public static string NamesOf(GameContent content, IReadOnlyList<KitOffer> paid) =>
        EffectText.Listed([.. paid.GroupBy(offer => offer.Squad.Unit).Select(squads => $"{(squads.Count() > 1 ? $"{squads.Count()} " : string.Empty)}{content.Units[squads.Key].Name}")]);

    /// <summary>
    /// The workshops of a place by the names of their first buildings, and how good the best is that each of them makes. Whoever makes
    /// better things of several kinds has a single entry.
    /// </summary>
    public static (string Name, int Steps)[] WorkshopsAt(PlayerView campaign, Site place) =>
        [.. Kit.Kinds.Where(kind => campaign.CraftAt(place, kind) > 0).GroupBy(kind => WorkerFor(campaign, place, kind)).Select(kinds => (kinds.Key, kinds.Max(kind => campaign.CraftAt(place, kind))))];

    /// <summary>Who makes better things of one kind at a place: the first building of its branch that does.</summary>
    private static string WorkerFor(PlayerView campaign, Site place, GearKind kind)
    {
        GameContent content = campaign.Content;
        BuildingDef made = place.Buildings.Select(id => content.Buildings[id]).First(building => building.Crafts?.Of(kind) > 0);
        return content.WayTo(made).First(step => step.Crafts?.Of(kind) > 0).Name;
    }

    /// <summary>What gets better, with the number that it will have, like "weapons +2, armour +1". Empty if a squad only gets other weapons.</summary>
    private static string Better(UnitDef unit, Kit? before, Kit? then) =>
        InShort(unit, then, Kit.Kinds.Where(kind => then?.StepsOf(kind) > (before?.StepsOf(kind) ?? 0)).Together());

    /// <summary>
    /// What a squad has of some kinds, as short as a card needs it: "everything +2" if all that it uses is as good, and otherwise two
    /// kinds in every line. Empty if all of that is plain.
    /// </summary>
    private static string InShort(UnitDef unit, Kit? kit, GearKinds kinds)
    {
        string each = KitText.StepsOf(unit, kit, kinds);
        string[] parts = each.Split(", ");
        int[] steps = [.. GameContent.NumbersOf(unit, kit).Select(number => number.Steps).Distinct()];
        return each.Length == 0 ? string.Empty
            : steps is [{ } all] ? $"everything +{all}"
            : string.Join(",\n", parts.Chunk(2).Select(line => string.Join(", ", line)));
    }

    /// <summary>All weapons that the workshops can draw for a squad. None if it keeps the kind that it has.</summary>
    private static WeaponShape[] WeaponsOf(GameContent content, UnitDef unit) => [.. content.FamiliesOf(unit).SelectMany(family => family)];
}
