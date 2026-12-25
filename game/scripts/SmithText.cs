using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>Who shall work for an army: workshops, by the kinds of things that they make better, the temple, or all of them.</summary>
/// <param name="Kinds">What the workshops shall make better.</param>
/// <param name="Blesses">Whether the temple shall consecrate.</param>
internal readonly record struct EquipBy(GearKinds Kinds, bool Blesses = false)
{
    public static EquipBy Everybody { get; } = new(GearKinds.All, Blesses: true);

    public static EquipBy Workshops { get; } = new(GearKinds.All);

    public static EquipBy Temple { get; } = new(GearKinds.None, Blesses: true);

    public bool Includes(EquipBy others) => this == With(others);

    public EquipBy With(EquipBy others) => new(Kinds | others.Kinds, Blesses || others.Blesses);

    public EquipBy Without(EquipBy others) => new(Kinds & ~others.Kinds, Blesses && !others.Blesses);
}

/// <summary>Somebody at a place who can work for the army there: a workshop, or the temple.</summary>
/// <param name="Name">Of a workshop that of its first building, whatever has been built since.</param>
/// <param name="Does">What they do.</param>
/// <param name="Steps">How good the best is that they make, above plain things.</param>
internal sealed record EquipWorker(string Name, EquipBy Does, int Steps);

/// <summary>Says in words what workshops and temple can do for the army that stands at their place.</summary>
internal static class SmithText
{
    /// <summary>
    /// The button that opens their window: only where a workshop or a temple is, and locked while nobody is there whom they could equip, or
    /// the place is damaged.
    /// </summary>
    /// <param name="isOurs">Whether the place belongs to the player.</param>
    public static void Dress(Button button, PlayerView campaign, Site site, bool isOurs)
    {
        EquipWorker[] workers = isOurs ? WorkersAt(campaign, site) : [];
        button.Visible = workers.Length > 0;
        button.Disabled = site.IsResting || campaign.ArmyFor(site) is null;
        string[] about =
        [
            site.IsResting ? "This place is damaged. Nobody can be equipped here today."
                : button.Disabled ? "Bring an army here to equip it." : "For the army that stands here.",
            .. workers.Select(worker => worker.Does.Blesses ? $"The temple consecrates them, up to +{worker.Steps}." : $"{worker.Name}: better {NamesOf(worker.Does.Kinds)}, up to +{worker.Steps}."),
        ];
        button.TooltipText = string.Join('\n', about);
    }

    /// <summary>Above the squads in the window: what the player has, what it costs besides the gold, and who works there.</summary>
    public static string Introduce(PlayerView campaign, Site place)
    {
        EquipWorker[] workers = WorkersAt(campaign, place);

        // Large text leaves little room here. Of several, each one has a button that says what they are good for.
        string who = workers is [{ } only] ? About(campaign, place, only)
            : $"Here work: {string.Join(", ", workers.Select(worker => $"{(worker.Does.Blesses ? worker.Name.ToLowerInvariant() : worker.Name)} up to +{worker.Steps}"))}.";
        return $"You have {EffectText.Gold(campaign.State.Players[place.Owner].Gold)} gold. Whoever is equipped stays here for the rest of the turn.\n{who}";
    }

    /// <summary>What somebody who works at a place is good for, like "Weaponsmith, up to +2: with every + your squads do 15% more damage with blows."</summary>
    public static string About(PlayerView campaign, Site place, EquipWorker worker)
    {
        GameContent content = campaign.Content;
        string does = worker.Does.Blesses ? BlessingText.Does(content, campaign.State.Players[place.Owner].Faction)
            : EffectText.Does(SquadChange.Sum(Kit.Kinds.Where(kind => worker.Does.Kinds.Include(kind)).Select(kind => content.Rules.Equipment.Steps?.Of(kind)?.Change).OfType<SquadChange>()));
        return $"{worker.Name}, up to +{worker.Steps}: with every + your squads {does}.";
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
        string made = InShort(unit, squad.Kit, campaign.MadeAt(place) & by.Kinds);
        string[] has = [.. made.Length > 0 ? [made] : Array.Empty<string>(), .. by.Blesses && blessing > 0 && campaign.BlessingAt(place) > 0 ? [BlessingText.NameOf(blessing)] : Array.Empty<string>()];

        // Somebody whom the player has not asked may still have something for them.
        string here = Array.TrueForAll(WorkersAt(campaign, place), worker => by.Includes(worker.Does)) ? " here" : string.Empty;
        string change = offer.Refusal switch
        {
            // With both of them the price comes first, and in small letters what it is for.
            null when offer is { ForSmiths: > 0, ForTemple: > 0 } => $"{offer.Price} gold\n{forged}, {blessed}",
            null => $"{(offer.ForSmiths > 0 ? forged : blessed)}: {offer.Price} gold",
            "refusal.nothing-better" => has.Length > 0 ? $"{string.Join(", ", has)}, the best here" : $"nothing better for them{here}",
            "refusal.not-for-them" => $"nothing for them{here}",
            "refusal.has-new-set" => "gets a new set today",
            "refusal.damaged" => "not at a damaged place",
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
    /// <param name="forged">What the workshops have done, for each squad that they have equipped.</param>
    /// <param name="blessed">What squads carry for whom the temple has worked. Many are in both.</param>
    public static string Tell(GameContent content, FactionDef faction, IReadOnlyDictionary<Squad, KitImproved> forged, IReadOnlyDictionary<Squad, Kit> blessed)
    {
        if (forged.Keys.Union(blessed.Keys).ToArray() is [{ } only])
        {
            (UnitDef unit, Kit kit) = (content.Units[only.Unit], blessed.GetValueOrDefault(only) ?? forged[only].Kit);
            string things = KitText.NameOf(content, unit, faction, kit);
            return $"{unit.Name}: {KitText.ThingsOf(things, unit, kit)}.";
        }

        List<string> news = [];
        if (forged.Count > 0)
        {
            (GearKind Kind, int Steps)[] better =
            [
                .. forged.SelectMany(entry => Kit.Kinds.Where(kind => KindsBetter(content.Units[entry.Key.Unit], entry.Value.Before, entry.Value.Kit).Include(kind)).Select(kind => (kind, entry.Value.Kit.StepsOf(kind)))),
            ];
            int[] steps = [.. better.Select(kind => kind.Steps).Distinct()];
            news.Add($"{(forged.Count == 1 ? "1 squad has" : $"{forged.Count} squads have")} "
                + (steps.Length == 0 ? "other weapons now." : $"better {NamesOf(better.Select(kind => kind.Kind).Together())} now, {(steps.Length > 1 ? "up to " : string.Empty)}+{steps.Max()}."));
        }

        if (blessed.Count > 0)
        {
            news.Add($"{(blessed.Count == 1 ? "1 squad is" : $"{blessed.Count} squads are")} {BlessingText.NameOf(blessed.Values.Max(kit => kit.Blessing))} now.");
        }

        return string.Join(' ', news);
    }

    /// <summary>What squads could get there, for the list at the left, like "get better weapons and armour".</summary>
    public static string Promise(GameContent content, IReadOnlyList<KitOffer> offers)
    {
        GearKinds kinds = Kit.Kinds.Where(kind => offers.Any(offer => offer.ForSmiths > 0 && KindsBetter(content.Units[offer.Squad.Unit], offer.Squad.Kit, offer.Then).Include(kind))).Together();
        return kinds == GearKinds.None ? "have their weapons and armour consecrated" : $"get better {NamesOf(kinds)}";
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
    /// Everybody who works at a place for an army: the workshops in the order of what they make, and then the temple. Whoever makes better
    /// things of several kinds is there only once.
    /// </summary>
    public static EquipWorker[] WorkersAt(PlayerView campaign, Site place) =>
    [
        .. Kit.Kinds.Where(kind => campaign.CraftAt(place, kind) > 0).GroupBy(kind => WorkerFor(campaign, place, kind))
            .Select(kinds => new EquipWorker(kinds.Key, new EquipBy(kinds.Together()), kinds.Max(kind => campaign.CraftAt(place, kind)))),
        .. campaign.BlessingAt(place) is > 0 and var blessing ? [new EquipWorker("Temple", EquipBy.Temple, blessing)] : Array.Empty<EquipWorker>(),
    ];

    /// <summary>Who makes better things of one kind at a place: the first building of its branch that does.</summary>
    private static string WorkerFor(PlayerView campaign, Site place, GearKind kind)
    {
        GameContent content = campaign.Content;
        BuildingDef made = place.Buildings.Select(id => content.Buildings[id]).First(building => building.Crafts?.Of(kind) > 0);
        return content.WayTo(made).First(step => step.Crafts?.Of(kind) > 0).Name;
    }

    /// <summary>What gets better, with the number that it will have, like "weapons +2, armour +1". Empty if a squad only gets other weapons.</summary>
    private static string Better(UnitDef unit, Kit? before, Kit? then) => InShort(unit, then, KindsBetter(unit, before, then));

    /// <summary>Which of the things that a squad uses are better than before.</summary>
    private static GearKinds KindsBetter(UnitDef unit, Kit? before, Kit? then) =>
        Kit.Kinds.Where(kind => GameContent.Uses(unit, kind) && then?.StepsOf(kind) > (before?.StepsOf(kind) ?? 0)).Together();

    /// <summary>Like "weapons, armour and aim".</summary>
    private static string NamesOf(GearKinds kinds) => EffectText.Listed([.. Kit.Kinds.Where(kind => kinds.Include(kind)).Select(KitText.NameOf)]);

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
