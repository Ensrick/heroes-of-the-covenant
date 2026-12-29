using Covenant.Content;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Game;

/// <summary>What a building does for its owner, in words. All of it comes from the content and from the town as it is now.</summary>
internal static class BuildingText
{
    /// <summary>More names than this would hide what they have in common.</summary>
    private const int MostNames = 3;

    /// <summary>For the card of a building: one short line, or one for each thing that it does. The most important comes first.</summary>
    public static IReadOnlyList<string> Of(PlayerView campaign, Site town, BuildingDef building)
    {
        bool isBuilt = town.Buildings.Contains(building.Id);
        bool isUnderWay = town.UnderWay.Exists(work => work.Building == building.Id);
        string fresh = isBuilt ? string.Empty : "New ";
        bool isForVillages = campaign.IsForVillages(town);
        string where = isForVillages ? " in your villages" : string.Empty;
        IReadOnlyList<UnitDef> unlocked = campaign.UnlockedBy(town, building);
        string[] troops = NamesOf(campaign, town, unlocked.Where(unit => unit.District is null));
        string[] heroes = NamesOf(campaign, town, unlocked.Where(unit => unit.District is not null));
        string[] spells = [.. SpellsOf(campaign, town, building).Select(spell => spell.Name)];
        string known = KnownOf(campaign, town, building);
        string nobody = NobodyCasts(campaign, town, building);
        bool isNews = known.Length == 0;
        (bool IsPresent, string Text)[] effects =
        [
            // The first line of every other card says it already. Whoever plans what comes later needs it as well.
            (!isBuilt && !isUnderWay && !IsNext(campaign, town, building), ConstructionText.CostOf(building.Price, building.Turns)),
            (troops.Length > 0 && (isNews || !isForVillages), Capital($"{fresh}recruits{where}: {Few(troops)}")),
            (heroes.Length > 0, Capital($"{fresh}champion{where}: {Few(heroes)}")),
            (spells.Length > 0, Capital($"{fresh}spells: {Few(spells)}")),
            (building.Pays, Pay(campaign, town, building, isBuilt)),
            (building.Training > 0 && (isNews || !isForVillages), $"+{Levels(building.Training)} for {(isForVillages ? "recruits" : "these recruits")}{where}"),
            (building.Crafts is not null, string.Join('\n', MadeWith(campaign, building).Select(made => $"Better {made.What} here, up to +{made.Steps}"))),
            (building.Enchants > 0, $"Enchants weapons and armour, up to +{EnchantText.StepsWith(campaign, building)}"),
            (building.Enchants > 0 && Limits(campaign, town, building).Length > 0, string.Join('\n', Limits(campaign, town, building))),
            (building.Healing > 0, HealerText.Heals(building)),
            (building.IsSchool, StudyText.Teaches(campaign.Content, building)),
            (building.Paths is not null, PathText.Teaches(campaign.Content, building)),
            (building.Hosts is not null, building.Hosts is { } hosts ? ServiceText.Hosts(hosts) : string.Empty),
            (building.Spies is not null, building.Spies is { } spies ? ServiceText.Spies(campaign.Content, spies) : string.Empty),
            (building.Scries > 0, ServiceText.Scries(campaign.Content, building)),
            (building.BringsBack, FallenText.Returns),
            (building.Room > 0, $"Room for {building.Room}{(isBuilt ? string.Empty : " more")} squads of guards"),
            (building.Mana > 0, $"+{building.Mana} mana for casters from here"),
            (building.Fame > 0 && isNews, $"{building.Fame} more fame"),
            (nobody.Length > 0, nobody),
            (!isNews, $"You {(campaign.StandsElsewhere(town, building) ? "have" : "get")} its {known} already"),

            // What it stands on costs as much as before, so a later step costs this on top.
            (building.Needs != default, $"Costs {EffectText.Amounts(0, building.Needs)}{(building.Rebuilds ? " more" : string.Empty)} per turn"),
        ];
        string[] lines = [.. effects.Where(effect => effect.IsPresent).SelectMany(effect => effect.Text.Split('\n'))];
        if (Array.Exists(effects[1..], effect => effect.IsPresent) && building.Fame == 0)
        {
            return lines;
        }

        // Fame alone is no reason to build a larger hall, so its card also says what it opens. What two guilds have together comes first,
        // because it waits for both, and nobody could tell that from one of them.
        BuildingDef[] shared = [.. campaign.BuildingsFor(town).Where(other => campaign.Content.IsMain(other) && other.District != building.District && !town.Buildings.Contains(other.Id) && WaitsForIt(other))];
        lines = [.. lines, .. shared.Select(main => Opens(campaign, building, main))];
        BuildingDef[] waiting = [.. campaign.Content.Buildings.Values.Where(WaitsForIt).Except(shared)];
        if (waiting.Length == 0)
        {
            return lines;
        }

        string[] here = [.. campaign.BuildingsFor(town).Where(waiting.Contains).Select(other => other.Name)];
        return [.. lines, here.Length > 0 ? $"Needed for {Few(here)}" : $"Needed in larger towns, for {Few([.. waiting.Select(other => other.Name).Order(NameOrder.Instance)])}"];

        bool WaitsForIt(BuildingDef other) => campaign.Content.LacksOf(other, []).Any(options => options.Contains(building));
    }

    /// <summary>That a building opens a district of several guilds, and together with what of the others, like "Opens Warriors and mages, with Mages' tower II".</summary>
    /// <param name="main">The main building of that district.</param>
    private static string Opens(PlayerView campaign, BuildingDef building, BuildingDef main)
    {
        string[] others = [.. campaign.Content.LacksOf(main, []).Where(options => !options.Contains(building)).Select(options => EffectText.OneOf([.. options.Select(option => option.Name)]))];
        string district = campaign.Content.Districts[main.District].Name;
        return others.Length == 0 ? $"Opens {district}" : $"Opens {district}, with {EffectText.Listed(others)}";
    }

    /// <summary>Whether a building can begin as soon as nothing at its place is damaged any more, so that only gold can be missing.</summary>
    public static bool IsNext(PlayerView campaign, Site town, BuildingDef building) => campaign.WhyNot(town, building).All(lack => lack.Kind == LackKind.Damaged);

    /// <summary>
    /// What is new since these buildings stand in a town, for the news: who can join, who can come back because no other temple of the
    /// player takes them, what workshops make better now and what the Enchanter can do, and what can begin now. One short line each, or nothing.
    /// </summary>
    public static string OpenedBy(PlayerView campaign, Site town, IReadOnlyCollection<BuildingDef> finished)
    {
        bool isForVillages = campaign.IsForVillages(town);
        string[] joining = NamesOf(campaign, town, finished.Where(building => !isForVillages || !campaign.StandsElsewhere(town, building)).SelectMany(building => campaign.UnlockedBy(town, building)));
        string[] returning = !finished.Any(building => building.BringsBack) ? []
            : [.. campaign.State.Players[town.Owner].Fallen.Where(fallen => campaign.TemplesFor(town.Owner, fallen.Hero, town.Position) is [{ } only] && only == town).Select(fallen => FallenText.NameOf(campaign, town.Owner, fallen.Hero)).Distinct()];
        string[] before = [.. town.Buildings.Except(finished.Select(building => building.Id))];
        string[] opened = [.. campaign.OffersAt(town).Where(offer => campaign.Content.LacksOf(offer, before).Count > 0).Select(offer => offer.Name)];
        string[] made = [.. Kit.Kinds.Where(kind => finished.Any(building => building.Crafts?.Of(kind) > 0)).Select(kind => $"Better {WhatOf(kind)} here, up to +{campaign.CraftAt(town, kind)}")];

        // A larger workshop also lets an Enchanter go further who has waited for it.
        string[] enchanted =
        [
            .. Kit.Kinds.Where(kind => campaign.EnchantmentAt(town, kind) > 0 && finished.Any(building => building.Enchants > 0 || building.Crafts?.Of(kind) > 0))
                .GroupBy(kind => campaign.EnchantmentAt(town, kind)).Select(kinds => $"Enchants {EffectText.Listed([.. kinds.Select(KitText.NameOf)])}, up to +{kinds.Key}"),
        ];
        string[] taught = [.. finished.Where(building => building.IsSchool).SelectMany(building => StudyText.Teaches(campaign.Content, building).Split('\n'))];
        (string About, string[] Names)[] news = [(isForVillages ? "In your villages" : "Can join now", joining), ("Can come back", returning)];
        string[] paths = [.. finished.Where(building => building.Paths is not null).SelectMany(building => PathText.Teaches(campaign.Content, building).Split('\n'))];
        return string.Join('\n', [.. news.Where(entry => entry.Names.Length > 0).Select(entry => InShort(entry.About, entry.Names)), .. made, .. enchanted, .. taught, .. paths, .. opened.Length > 0 ? [InShort("Opens", opened)] : Array.Empty<string>()]);
    }

    /// <summary>As many names as fit in one line of the list at the left, at least one, and how many more there are.</summary>
    private static string InShort(string about, string[] names)
    {
        string[] lines = [.. Enumerable.Range(0, names.Length).Select(left => $"{about}: {string.Join(", ", names[..^left])}{(left > 0 ? $" and {left} more" : string.Empty)}")];
        return Array.Find(lines, line => line.Length <= ConstructionText.LongestLine) ?? lines[^1];
    }

    /// <summary>The same with all details, for its explanation. One line each.</summary>
    public static string Explain(PlayerView campaign, Site town, BuildingDef building)
    {
        // What stands already is part of the income, and what waits for another building would bring something else once that stands.
        bool isOffered = campaign.OffersAt(town).Contains(building);
        bool isWaiting = campaign.WhyNot(town, building).Any(lack => lack.Kind == LackKind.Building);
        int change = isOffered ? campaign.GainOf(town, building).Net : 0;
        bool isForVillages = campaign.IsForVillages(town);
        string where = isForVillages ? " in your villages" : string.Empty;
        string[] troops = NamesOf(campaign, town, campaign.UnlockedBy(town, building));
        SpellDef[] spells = SpellsOf(campaign, town, building);
        string known = KnownOf(campaign, town, building);
        string nobody = NobodyCasts(campaign, town, building);
        (bool IsPresent, string Text)[] effects =
        [
            (troops.Length > 0, $"Recruits{where}: {string.Join(", ", troops)}"),
            (spells.Length > 0, $"Spells for casters from {town.Name}:\n{string.Join('\n', spells.Select(spell => $"{spell.Name}, {spell.Mana} mana: {EffectText.Describe(spell, strength => strength)}"))}"),
            (building.Pays, $"+{EffectText.Amounts(building.IncomePerWorker, building.YieldsPerWorker)} per turn from everyone who works in this district"),
            (building.Pays && IsFirst(campaign, town, building), $"Work for up to {campaign.PlaceOf(town).Workplaces} followers"),
            (building.Training > 0, $"Recruits of this district start {Levels(building.Training)} higher{where}"),
            (building.Crafts is not null, string.Join('\n', Kit.Kinds.Where(kind => StepsWith(campaign, building, kind) > 0).Select(kind => AboutCraft(campaign, building, kind)))),
            (building.Enchants > 0, EnchantText.About(campaign, town, building)),
            (building.Healing > 0, HealerText.About(campaign.Content, building)),
            (building.IsSchool, StudyText.About(campaign.Content, building)),
            (building.Paths is not null, PathText.About(campaign.Content, building)),
            (building.Hosts is not null, building.Hosts is { } hosts ? ServiceText.AboutHosts(hosts) : string.Empty),
            (building.Spies is not null, building.Spies is { } spies ? ServiceText.AboutSpies(campaign.Content, spies) : string.Empty),
            (building.Scries > 0, ServiceText.AboutScrying(campaign.Content, building)),
            (building.BringsBack, FallenText.About(campaign.Content)),
            (building.Room > 0, $"Room for {building.Room} more squads of guards beside its home defence, each of them a follower"),
            (building.Mana > 0, $"+{building.Mana} mana for casters from {town.Name}"),
            (building.Fame > 0, $"{building.Fame} more fame. Every {campaign.Content.Rules.Followers.Fame} points bring you a new follower each turn"),
            (nobody.Length > 0, nobody),
            (known.Length > 0, campaign.StandsElsewhere(town, building) ? $"You have its {known} already, because another town of yours has one" : $"You get its {known} already, because another town of yours is building one"),
            (building.Needs != default && !isWaiting, $"-{EffectText.Amounts(0, building.Needs)} per turn"),
            (change != 0, $"If it stood already, you would have {Math.Abs(change)} gold {(change > 0 ? "more" : "less")} per turn"),
            (isOffered, $"It costs {EffectText.Gold(building.Price)} gold now, and stands in {ConstructionText.Turns(building.Turns)}"),
            (isWaiting, isWaiting ? WayText.Explain(campaign, town, building) : string.Empty),
            (town.IsResting && !town.Buildings.Contains(building.Id) && !town.UnderWay.Exists(work => work.Building == building.Id), DeedText.Damaged),
        ];
        return string.Join('\n', effects.Where(effect => effect.IsPresent).Select(effect => effect.Text));
    }

    /// <summary>The sign for whatever a building does that is nobody to recruit. Null for one that only others need.</summary>
    public static SignShape? SignOf(PlayerView campaign, Site town, BuildingDef building) =>
        SpellsOf(campaign, town, building).Length > 0 ? SignShape.Spells
            : building.IncomePerWorker > 0 ? SignShape.Gold
            : building.YieldsPerWorker.Food > 0 ? SignShape.Food
            : building.YieldsPerWorker.Drink > 0 ? SignShape.Drink
            : building.YieldsPerWorker.Armaments > 0 ? SignShape.Armaments
            : building.YieldsPerWorker.Crystal > 0 ? SignShape.Crystal
            : building.Training > 0 ? SignShape.Training
            : building.Room > 0 ? SignShape.Guards
            : building.Mana > 0 ? SignShape.Mana : null;

    /// <summary>
    /// What followers make in a building: what would come of it at once, and what everyone adds who comes later. Nobody can work in
    /// one that is not offered now, so it only says what a worker would make there.
    /// </summary>
    private static string Pay(PlayerView campaign, Site town, BuildingDef building, bool isBuilt)
    {
        (int gold, Goods goods) = (building.IncomePerWorker, building.YieldsPerWorker);
        string each = EffectText.Amounts(gold, goods);
        if (isBuilt)
        {
            int workers = campaign.WorkAt(town).Where(industry => industry.District == building.District).Sum(industry => industry.Workers);
            return workers == 0 ? $"+{each} per turn for every worker"
                : $"+{EffectText.Amounts(gold * workers, goods.Each(amount => amount * workers))} per turn from {workers} {(workers == 1 ? "worker" : "workers")}";
        }

        if (!campaign.OffersAt(town).Contains(building))
        {
            return $"+{each} per turn for every worker";
        }

        // Of several things at once, only what they are worth together can be said in a few words.
        BuildingGain gain = campaign.GainOf(town, building);
        bool isMixed = each.Contains(", ", StringComparison.Ordinal);
        string now = isMixed || gold > 0 ? EffectText.Amounts(Math.Max(0, gain.Net), default) : EffectText.Amounts(0, MoreOf(gain.Yields, goods));
        string later = isMixed ? each : each.Split(' ')[0];
        return now.Length == 0 ? $"+{each} per turn for every new worker"
            : $"+{now} per turn" + (gain.FreePlaces > 0 ? $", +{later} for every new worker" : string.Empty);
    }

    /// <summary>What there is more of, as far as it is one of these goods.</summary>
    private static Goods MoreOf(Goods all, Goods these)
    {
        return new Goods(
            Drink: Only(all.Drink, these.Drink), Armaments: Only(all.Armaments, these.Armaments), Crystal: Only(all.Crystal, these.Crystal), Food: Only(all.Food, these.Food));

        static int Only(int more, int made) => made > 0 ? Math.Max(0, more) : 0;
    }

    /// <summary>
    /// That spells and mana are of no use yet to a player none of whose champions comes from this town and casts, and who could. Empty for
    /// every other player and every other building.
    /// </summary>
    private static string NobodyCasts(PlayerView campaign, Site town, BuildingDef building)
    {
        if ((building.Mana == 0 && SpellsOf(campaign, town, building).Length == 0) || campaign.CastersFrom(town) > 0)
        {
            return string.Empty;
        }

        UnitDef? caster = campaign.RecruitsAt(town).Where(unit => unit.Mana > 0).MinBy(unit => unit.Price);
        return "Nobody from here casts spells yet." + (caster is null ? string.Empty : $" {EffectText.One(campaign.TitleOf(caster, town))} does.");
    }

    /// <summary>What another building of the same kind does for the whole realm, or will do once it stands, like "training and fame". Empty when all of it would be new.</summary>
    private static string KnownOf(PlayerView campaign, Site town, BuildingDef building)
    {
        if (town.Buildings.Contains(building.Id) || (!campaign.StandsElsewhere(town, building) && !campaign.IsUnderWayElsewhere(town, building)))
        {
            return string.Empty;
        }

        bool isForVillages = campaign.IsForVillages(town);
        (bool IsPresent, string Name)[] all =
        [
            (isForVillages && campaign.UnlockedBy(town, building).Count > 0, "recruits"),
            (isForVillages && building.Training > 0, "training"),
            (building.Fame > 0, "fame"),
        ];
        return EffectText.Listed([.. all.Where(entry => entry.IsPresent).Select(entry => entry.Name)]);
    }

    /// <summary>
    /// What an Enchanter could do more often if the workshop here had more steps. Which workshops there are at all everybody sees, so the card
    /// says nothing about those that are missing.
    /// </summary>
    private static string[] Limits(PlayerView campaign, Site town, BuildingDef building) =>
        [.. EnchantText.LimitsAt(campaign, town, EnchantText.StepsWith(campaign, building), campaign.MadeAt(town))];

    /// <summary>How good things of one kind are made with a building that makes them, together with everything that has to stand before it. 0 if it makes none.</summary>
    private static int StepsWith(PlayerView campaign, BuildingDef building, GearKind kind) => building.Crafts is not { } crafts || crafts.Of(kind) == 0 ? 0
        : Math.Min(campaign.Content.Rules.Equipment.Best, campaign.Content.NeededFor(building, []).Sum(part => part.Crafts?.Of(kind) ?? 0));

    /// <summary>What a building makes better, and how good. Whatever is as good as something else stands beside it.</summary>
    private static IEnumerable<(string What, int Steps)> MadeWith(PlayerView campaign, BuildingDef building) => Kit.Kinds
        .Select(kind => (Kind: kind, Steps: StepsWith(campaign, building, kind))).Where(made => made.Steps > 0)
        .GroupBy(made => made.Steps).Select(made => (EffectText.Listed([.. made.Select(entry => WhatOf(entry.Kind))]), made.Key));

    private static string WhatOf(GearKind kind) => kind == GearKind.Bow ? "aim and range" : KitText.NameOf(kind);

    /// <summary>What a workshop does for whom, with what every step of it is good for.</summary>
    private static string AboutCraft(PlayerView campaign, BuildingDef building, GearKind kind)
    {
        string every = campaign.Content.Rules.Equipment.Steps?.Of(kind) is { } step ? $". Every + is {EffectText.Describe(step.Change)}" : string.Empty;
        string whom = kind switch
        {
            GearKind.Weapon => "For whoever fights hand to hand, archers with the weapon at their side too",
            GearKind.Armour => "For all your troops",
            _ => "For whoever shoots or throws",
        };
        return $"Squads that stand here get better {WhatOf(kind)}, up to +{StepsWith(campaign, building, kind)}{every}\n{whom}";
    }

    private static bool IsFirst(PlayerView campaign, Site town, BuildingDef building) =>
        campaign.Content.BeginsDistrict(building, town.Buildings);

    private static SpellDef[] SpellsOf(PlayerView campaign, Site town, BuildingDef building) =>
        [.. campaign.Content.SpellsOf(campaign.State.Players[town.Owner].Faction.Faith).Where(spell => spell.Building == building.Id)];

    /// <summary>What those are called who can join in a town.</summary>
    private static string[] NamesOf(PlayerView campaign, Site town, IEnumerable<UnitDef> units) => [.. units.Select(unit => campaign.TitleOf(unit, town)).Distinct()];

    private static string Few(string[] names) => names.Length <= MostNames ? string.Join(", ", names) : $"{string.Join(", ", names[..(MostNames - 1)])} and {names.Length - MostNames + 1} more";

    private static string Levels(int levels) => levels == 1 ? "1 level" : $"{levels} levels";

    private static string Capital(string text) => char.ToUpperInvariant(text[0]) + text[1..];
}
