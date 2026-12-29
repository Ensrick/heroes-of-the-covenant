using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>Who shall work for an army: workshops, by the kinds of things that they make better, the Enchanter, or all of them.</summary>
/// <param name="Kinds">What the workshops shall make better.</param>
/// <param name="Enchants">Whether the Enchanter shall work, on everything that it can.</param>
internal readonly record struct EquipBy(GearKinds Kinds, bool Enchants = false)
{
    public static EquipBy Everybody { get; } = new(GearKinds.All, Enchants: true);

    public static EquipBy Workshops { get; } = new(GearKinds.All);

    public static EquipBy Enchanter { get; } = new(GearKinds.None, Enchants: true);

    public bool Includes(EquipBy others) => this == With(others);

    public EquipBy With(EquipBy others) => new(Kinds | others.Kinds, Enchants || others.Enchants);

    public EquipBy Without(EquipBy others) => new(Kinds & ~others.Kinds, Enchants && !others.Enchants);
}

/// <summary>Somebody at a place who can work for the army there: a workshop, or the Enchanter.</summary>
/// <param name="Name">That of its first building, whatever has been built since.</param>
/// <param name="Does">What they do.</param>
/// <param name="Steps">How good the best is that they make, above plain things, or how often they enchant what they enchant the most.</param>
internal sealed record EquipWorker(string Name, EquipBy Does, int Steps);

/// <summary>Says in words what workshops and Enchanter can do for the army that stands at their place.</summary>
internal static class SmithText
{
    /// <summary>How long a line of a card may be, so that three of them stand beside each other with the largest text, too.</summary>
    private const int LettersOnCard = 32;

    /// <summary>
    /// The button that opens their window: only where a workshop is, and locked while nobody is there whom they could equip, or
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
            .. workers.Select(worker => $"{worker.Name}: {(worker.Does.Enchants ? "enchanted" : "better")} {NamesOf(worker.Does.Enchants ? campaign.EnchantedAt(site) : worker.Does.Kinds)}, up to +{worker.Steps}."),
        ];
        button.TooltipText = string.Join('\n', about);
    }

    /// <summary>Above the squads in the window: what the player has, what it costs besides the gold, and who works there.</summary>
    public static string Introduce(PlayerView campaign, Site place)
    {
        EquipWorker[] workers = WorkersAt(campaign, place);

        // Large text leaves little room here. Of several, each one has a button that says what they are good for.
        string who = workers is [{ } only] ? About(campaign, place, only)
            : $"Here work: {string.Join(", ", workers.Select(worker => $"{worker.Name} up to +{worker.Steps}"))}.";
        return $"You have {EffectText.Gold(campaign.State.Players[place.Owner].Gold)} gold. Whoever is equipped stays here for the rest of the turn.\n{who}";
    }

    /// <summary>What somebody who works at a place is good for, like "Weaponsmith, up to +2: with every + your squads do 15% more damage with blows."
    /// For the Enchanter also what keeps it from more.</summary>
    public static string About(PlayerView campaign, Site place, EquipWorker worker)
    {
        GameContent content = campaign.Content;
        string does = worker.Does.Enchants ? EnchantText.Does(content, campaign.State.Players[place.Owner].Faction, campaign.EnchantedAt(place))
            : EffectText.Does(SquadChange.Sum(Kit.Kinds.Where(kind => worker.Does.Kinds.Include(kind)).Select(kind => content.Rules.Equipment.Steps?.Of(kind)?.Change).OfType<SquadChange>()));
        string about = $"{worker.Name}, up to +{worker.Steps}: with every + your squads {does}.";
        return !worker.Does.Enchants ? about : string.Join('\n', [about, .. EnchantText.LimitsAt(campaign, place, campaign.EnchanterAt(place), GearKinds.All).Select(limit => $"{limit}.")]);
    }

    /// <summary>
    /// The card of a squad: who it is, what it gets for how much gold, and for infantry the way in which it will fight. If nobody
    /// can do anything for it, the second line says why.
    /// </summary>
    /// <param name="by">Whom the player has asked.</param>
    public static string Describe(PlayerView campaign, Site place, KitOffer offer, Grip? grip, EquipBy by)
    {
        (Squad squad, UnitDef unit) = (offer.Squad, campaign.Content.Units[offer.Squad.Unit]);
        string forged = Better(unit, squad.Kit, offer.Then) is { Length: > 0 } better ? better : "other weapons";
        string enchanted = InLines(EnchantText.Of(unit, offer.Then));
        string made = InShort(unit, squad.Kit, campaign.MadeAt(place) & by.Kinds);
        string[] has = [.. made.Length > 0 ? [made] : Array.Empty<string>(), .. by.Enchants && EnchantText.Of(unit, squad.Kit) is { Length: > 0 } now ? [InLines(now)] : Array.Empty<string>()];

        // Somebody whom the player has not asked may still have something for them.
        string here = Array.TrueForAll(WorkersAt(campaign, place), worker => by.Includes(worker.Does)) ? " here" : string.Empty;
        string change = offer.Refusal switch
        {
            // With both of them the price comes first, and in small letters what it is for.
            null when offer is { ForSmiths: > 0, ForEnchanter: > 0 } => $"{offer.Price} gold\n{Both(forged, enchanted)}",
            null => $"{(offer.ForSmiths > 0 ? forged : enchanted)}: {offer.Price} gold",
            "refusal.nothing-better" => has.Length > 0 ? $"{has.Aggregate(Both)}, the best here" : $"nothing better for them{here}",
            "refusal.not-for-them" => $"nothing for them{here}",
            "refusal.has-new-set" => "gets a new set today",
            "refusal.damaged" => "not at a damaged place",
            _ => "tired until next turn",
        };
        string way = offer.IsDrawn && unit.GripFor(campaign.State.Players[place.Owner].Faction, squad.Kit) is { } usual
            ? $"\n{KitText.NameOf(grip ?? usual).ToLowerInvariant()}{(WeaponsOf(campaign.Content, unit).Length > 1 ? ", weapon by lot" : string.Empty)}" : string.Empty;
        return $"{campaign.TitleOf(squad, place.Owner)}, level {squad.Level}\n{change}{way}";
    }

    /// <summary>The same with everything that it changes, while the mouse rests on it, and with what keeps the Enchanter from more for this squad.</summary>
    /// <param name="by">Whom the player has asked.</param>
    public static string Explain(PlayerView campaign, Site place, KitOffer offer, Grip? grip, EquipBy by)
    {
        (GameContent content, FactionDef faction) = (campaign.Content, campaign.State.Players[place.Owner].Faction);
        (Squad squad, UnitDef unit) = (offer.Squad, content.Units[offer.Squad.Unit]);
        string now = $"{UnitText.WithKind(campaign.TitleOf(squad, place.Owner), unit)}, level {squad.Level}\nNow: {KitText.ThingsOf(content, unit, faction, squad.Kit)}";
        string limits = !by.Enchants || campaign.EnchantedAt(place) == GearKinds.None ? string.Empty
            : string.Concat(EnchantText.LimitsAt(campaign, place, campaign.EnchanterAt(place), Kit.Kinds.Where(kind => GameContent.Uses(unit, kind)).Together()).Select(limit => $"\nEnchanter: {char.ToLowerInvariant(limit[0])}{limit[1..]}."));
        if (offer.Refusal is not null)
        {
            return now + limits;
        }

        string change = KitText.Changes(content, unit, faction, squad.Kit, offer.Then);
        WeaponShape[] weapons = WeaponsOf(content, unit);
        return $"{now}\nChange: {(change.Length > 0 ? change : "as strong as before")}"
            + (offer.IsDrawn && weapons.Length > 1 ? $"\nWhich weapons they get is drawn by lot, from {EffectText.Listed([.. weapons.Select(KitText.Several)])}. All are equally good." : string.Empty) + limits;
    }

    /// <summary>What a squad looks like in the window: with what it carries, but in the way to fight that the player has chosen for the infantry.</summary>
    public static Kit? KitFor(GameContent content, KitOffer offer, Grip? grip) =>
        grip is not null && offer.IsDrawn ? (offer.Squad.Kit ?? new Kit(0)) with { Grip = grip } : offer.Squad.Kit;

    /// <summary>
    /// The same with the armour that they make for it, because a pack can show better armour with other pictures. The figures that the
    /// game draws itself only show how good the best things are that somebody has now.
    /// </summary>
    public static Kit? KitThen(GameContent content, KitOffer offer, Grip? grip) =>
        offer.Then is { } then ? (KitFor(content, offer, grip) ?? new Kit(0)).With(GearKind.Armour, then.StepsOf(GearKind.Armour)) : KitFor(content, offer, grip);

    /// <summary>What the workshops have made and what the Enchanter has done, for the line at the top.</summary>
    /// <param name="forged">What the workshops have done, for each squad that they have equipped.</param>
    /// <param name="enchanted">The same for the Enchanter. Many squads are in both.</param>
    public static string Tell(PlayerView campaign, IReadOnlyDictionary<Squad, KitImproved> forged, IReadOnlyDictionary<Squad, KitEnchanted> enchanted)
    {
        (GameContent content, FactionDef faction) = (campaign.Content, campaign.State.Players[campaign.Viewer].Faction);
        if (forged.Keys.Union(enchanted.Keys).ToArray() is [{ } only])
        {
            (UnitDef unit, Kit kit) = (content.Units[only.Unit], enchanted.GetValueOrDefault(only)?.Kit ?? forged[only].Kit);
            string things = KitText.NameOf(content, unit, faction, kit);
            return $"{campaign.TitleOf(only, campaign.Viewer)}: {KitText.ThingsOf(things, unit, kit)}.";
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

        if (enchanted.Count > 0)
        {
            int[] steps = [.. enchanted.SelectMany(entry => GameContent.EnchantmentsOf(content.Units[entry.Key.Unit], entry.Value.Kit)).Select(number => number.Steps).Distinct()];
            news.Add($"{(enchanted.Count == 1 ? "1 squad is" : $"{enchanted.Count} squads are")} {(steps.Length > 1 ? $"enchanted up to +{steps.Max()}" : EnchantText.NameOf(steps[0]))} now.");
        }

        return string.Join(' ', news);
    }

    /// <summary>What squads could get there, for the list at the left, like "get better weapons and armour".</summary>
    public static string Promise(GameContent content, IReadOnlyList<KitOffer> offers)
    {
        GearKinds kinds = Kit.Kinds.Where(kind => offers.Any(offer => offer.ForSmiths > 0 && KindsBetter(content.Units[offer.Squad.Unit], offer.Squad.Kit, offer.Then).Include(kind))).Together();
        GearKinds enchanted = Kit.Kinds.Where(kind => offers.Any(offer => offer.ForEnchanter > 0 && GameContent.Uses(content.Units[offer.Squad.Unit], kind)
            && offer.Then?.EnchantmentOf(kind) > (offer.Squad.Kit?.EnchantmentOf(kind) ?? 0))).Together();
        return kinds == GearKinds.None ? $"have their {NamesOf(enchanted)} enchanted" : $"get better {NamesOf(kinds)}";
    }

    /// <summary>
    /// For the owner of a game that is older than the workshops or the Enchanter: what its smiths and its temples have become, where, and
    /// what that costs. Empty if they had none.
    /// </summary>
    public static string TellMoved(PlayerView campaign, IEnumerable<Moved> moved)
    {
        GameContent content = campaign.Content;
        Moved[] ours = [.. moved.Where(entry => entry.Owner == campaign.Viewer)];
        if (ours.Length == 0)
        {
            return string.Empty;
        }

        // An Enchanter brings the tower that it needs, and one workshop where there is none, so it comes with all of them in one sentence.
        // Whoever gets more workshops than that has a game from before both.
        bool isEnchanted = ours.Any(Enchants);
        bool isMadeBetter = ours.GroupBy(entry => entry.Site).Any(entries => entries.Count(entry => content.Buildings[entry.Building].Crafts is not null) > (entries.Any(Enchants) ? 1 : 0));
        string what = isEnchanted && isMadeBetter ? "Your smiths make better weapons and armour in the guilds now, and the mages enchant them instead of a temple"
            : isEnchanted ? "The guild of the mages enchants weapons and armour now, and no longer a temple"
            : "Your smiths make better weapons and armour in the guilds now";

        // Every step says so for itself, but only the best one of each workshop is worth a word.
        IEnumerable<string> towns = ours.GroupBy(entry => entry.Site).Select(entries =>
        {
            string[] ids = [.. entries.Select(entry => entry.Building)];
            string names = EffectText.Listed([.. ids.Where(id => !Array.Exists(ids, other => content.Buildings[other].After == id)).Select(id => content.Buildings[id].Name)]);
            return $"{names} in {campaign.State.Sites.Single(site => site.Id == entries.Key).Name}";
        });
        return $"{what}: {string.Join(", ", towns)}. They need {EffectText.Amounts(0, Goods.Sum(ours.Select(entry => content.Buildings[entry.Building].Needs)))} per turn.";

        bool Enchants(Moved entry) => content.Buildings[entry.Building].Enchants > 0;
    }

    /// <summary>Whom a player pays for who has not enough gold for everybody, like "2 Light Infantry and Archer".</summary>
    public static string NamesOf(PlayerView campaign, IReadOnlyList<KitOffer> paid) =>
        EffectText.Listed([.. paid.GroupBy(offer => campaign.TitleOf(offer.Squad, campaign.Viewer)).Select(squads => $"{(squads.Count() > 1 ? $"{squads.Count()} " : string.Empty)}{squads.Key}")]);

    /// <summary>
    /// Everybody who works at a place for an army: the workshops in the order of what they make, and then the Enchanter. Whoever makes better
    /// things of several kinds is there only once.
    /// </summary>
    public static EquipWorker[] WorkersAt(PlayerView campaign, Site place) =>
    [
        .. Kit.Kinds.Where(kind => campaign.CraftAt(place, kind) > 0).GroupBy(kind => NameOfFirst(campaign, place, building => building.Crafts?.Of(kind) > 0))
            .Select(kinds => new EquipWorker(kinds.Key, new EquipBy(kinds.Together()), kinds.Max(kind => campaign.CraftAt(place, kind)))),
        .. campaign.EnchantedAt(place) != GearKinds.None
            ? [new EquipWorker(NameOfFirst(campaign, place, building => building.Enchants > 0), EquipBy.Enchanter, Kit.Kinds.Max(kind => campaign.EnchantmentAt(place, kind)))] : Array.Empty<EquipWorker>(),
    ];

    /// <summary>What somebody at a place is called who does something: like the first building of the branch that does, whatever has been built since.</summary>
    private static string NameOfFirst(PlayerView campaign, Site place, Predicate<BuildingDef> does)
    {
        GameContent content = campaign.Content;
        return content.WayTo(place.Buildings.Select(id => content.Buildings[id]).First(building => does(building))).First(step => does(step)).Name;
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
        int[] steps = [.. GameContent.NumbersOf(unit, kit).Select(number => number.Steps).Distinct()];
        return each.Length == 0 ? string.Empty
            : steps is [{ } all] ? $"everything +{all}"
            : InLines(each);
    }

    /// <summary>Two of several kinds of things in every line of a card.</summary>
    private static string InLines(string each) => string.Join(",\n", each.Split(", ").Chunk(2).Select(line => string.Join(", ", line)));

    /// <summary>How well made it is and how it is enchanted, in one line of a card if that is short enough.</summary>
    private static string Both(string made, string enchanted) =>
        $"{made.Split('\n')[^1]}, {enchanted.Split('\n')[0]}".Length > LettersOnCard ? $"{made},\n{enchanted}" : $"{made}, {enchanted}";

    /// <summary>All weapons that the workshops can draw for a squad. None if it keeps the kind that it has.</summary>
    private static WeaponShape[] WeaponsOf(GameContent content, UnitDef unit) => [.. content.FamiliesOf(unit).SelectMany(family => family)];
}
