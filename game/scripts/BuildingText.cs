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
        string[] troops = NamesOf(unlocked.Where(unit => unit.District is null));
        string[] heroes = NamesOf(unlocked.Where(unit => unit.District is not null));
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
            (spells.Length > 0 && isNews, Capital($"{fresh}spells: {Few(spells)}")),
            (building.Pays, Pay(campaign, town, building, isBuilt)),
            (building.Training > 0 && (isNews || !isForVillages), $"+{Levels(building.Training)} for {(isForVillages ? "recruits" : "these recruits")}{where}"),
            (building.Craft > 0, $"Equips armies, up to +{CraftWith(campaign, building)}"),
            (building.Blessing > 0, $"Consecrates weapons, up to +{BlessingText.StepsWith(campaign, building)}"),
            (building.Healing > 0, HealerText.Heals(building)),
            (building.BringsBack, FallenText.Returns),
            (building.Room > 0, $"Room for {building.Room}{(isBuilt ? string.Empty : " more")} squads of guards"),
            (building.Mana > 0 && isNews, $"+{building.Mana} mana for all your casters"),
            (nobody.Length > 0 && isNews, nobody),
            (!isNews, $"You {(campaign.StandsElsewhere(town, building) ? "have" : "get")} its {known} already"),
            (building.Needs != default, $"Costs {EffectText.Amounts(0, building.Needs)} per turn"),
        ];
        string[] lines = [.. effects.Where(effect => effect.IsPresent).Select(effect => effect.Text)];
        if (Array.Exists(effects[1..], effect => effect.IsPresent))
        {
            return lines;
        }

        string[] here = [.. campaign.BuildingsFor(town).Where(WaitsForIt).Select(other => other.Name)];
        return [.. lines, here.Length > 0 ? $"Needed for {Few(here)}"
            : $"Needed in larger towns, for {Few([.. campaign.Content.Buildings.Values.Where(WaitsForIt).Select(other => other.Name).Order(NameOrder.Instance)])}"];

        bool WaitsForIt(BuildingDef other) => campaign.Content.LacksOf(other, []).Any(options => options.Contains(building));
    }

    /// <summary>Whether a building can begin as soon as nothing at its place is damaged any more, so that only gold can be missing.</summary>
    public static bool IsNext(PlayerView campaign, Site town, BuildingDef building) => campaign.WhyNot(town, building).All(lack => lack.Kind == LackKind.Damaged);

    /// <summary>
    /// What is new since these buildings stand in a town, for the news: who can join, who can come back because no other temple of the
    /// player takes them, and what can begin now. One short line each, or nothing.
    /// </summary>
    public static string OpenedBy(PlayerView campaign, Site town, IReadOnlyCollection<BuildingDef> finished)
    {
        bool isForVillages = campaign.IsForVillages(town);
        string[] joining = NamesOf(finished.Where(building => !isForVillages || !campaign.StandsElsewhere(town, building)).SelectMany(building => campaign.UnlockedBy(town, building)));
        string[] returning = NamesOf(finished.Any(building => building.BringsBack)
            ? campaign.State.Players[town.Owner].Fallen.Where(fallen => campaign.TemplesFor(town.Owner, fallen.Hero, town.Position) is [{ } only] && only == town).Select(fallen => campaign.Content.Units[fallen.Hero.Unit]) : []);
        string[] before = [.. town.Buildings.Except(finished.Select(building => building.Id))];
        string[] opened = [.. campaign.OffersAt(town).Where(offer => campaign.Content.LacksOf(offer, before).Count > 0).Select(offer => offer.Name)];
        (string About, string[] Names)[] news = [(isForVillages ? "In your villages" : "Can join now", joining), ("Can come back", returning), ("Opens", opened)];
        return string.Join('\n', news.Where(entry => entry.Names.Length > 0).Select(entry => InShort(entry.About, entry.Names)));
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
        string[] troops = NamesOf(campaign.UnlockedBy(town, building));
        SpellDef[] spells = SpellsOf(campaign, town, building);
        string known = KnownOf(campaign, town, building);
        string nobody = NobodyCasts(campaign, town, building);
        (bool IsPresent, string Text)[] effects =
        [
            (troops.Length > 0, $"Recruits{where}: {string.Join(", ", troops)}"),
            (spells.Length > 0, $"Spells for all your casters:\n{string.Join('\n', spells.Select(spell => $"{spell.Name}, {spell.Mana} mana: {EffectText.Describe(spell, strength => strength)}"))}"),
            (building.Pays, $"+{EffectText.Amounts(building.IncomePerWorker, building.YieldsPerWorker)} per turn from everyone who works in this district"),
            (building.Pays && IsFirst(campaign, town, building), $"Work for up to {campaign.PlaceOf(town).Workplaces} followers"),
            (building.Training > 0, $"Recruits of this district start {Levels(building.Training)} higher{where}"),
            (building.Craft > 0, $"Its smiths equip squads that stand here, up to +{CraftWith(campaign, building)}{(campaign.Content.Rules.Equipment.Step is { } step ? $". Every + is {EffectText.Describe(step)}" : string.Empty)}"),
            (building.Blessing > 0, BlessingText.About(campaign, campaign.State.Players[town.Owner].Faction, building)),
            (building.Healing > 0, HealerText.About(campaign.Content, building)),
            (building.BringsBack, FallenText.About(campaign.Content)),
            (building.Room > 0, $"Room for {building.Room} more squads of guards beside its home defence, each of them a follower"),
            (building.Mana > 0, $"+{building.Mana} mana for all your casters"),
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
    /// That spells and mana are of no use yet to a player none of whose champions casts, and who does. Empty for every other player and
    /// every other building.
    /// </summary>
    private static string NobodyCasts(PlayerView campaign, Site town, BuildingDef building)
    {
        if ((building.Mana == 0 && SpellsOf(campaign, town, building).Length == 0) || campaign.HasCaster(town.Owner))
        {
            return string.Empty;
        }

        UnitDef? caster = campaign.State.Sites.Where(site => site.Owner == town.Owner).SelectMany(campaign.RecruitsAt).Where(unit => unit.Mana > 0).MinBy(unit => unit.Price);
        return "Nobody of yours casts spells yet." + (caster is null ? string.Empty : $" {EffectText.One(caster)} does.");
    }

    /// <summary>What another building of the same kind does for the whole realm, or will do once it stands, like "spells and mana". Empty when all of it would be new.</summary>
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
            (SpellsOf(campaign, town, building).Length > 0, "spells"),
            (building.Mana > 0, "mana"),
        ];
        return EffectText.Listed([.. all.Where(entry => entry.IsPresent).Select(entry => entry.Name)]);
    }

    /// <summary>How good weapons and armour are made with it, together with everything that has to stand before it.</summary>
    private static int CraftWith(PlayerView campaign, BuildingDef building) => Math.Min(campaign.Content.Rules.Equipment.Best, campaign.Content.NeededFor(building, []).Sum(part => part.Craft));

    private static bool IsFirst(PlayerView campaign, Site town, BuildingDef building) =>
        campaign.Content.BeginsDistrict(building, town.Buildings);

    private static SpellDef[] SpellsOf(PlayerView campaign, Site town, BuildingDef building) =>
        [.. campaign.Content.SpellsOf(campaign.State.Players[town.Owner].Faction.Faith).Where(spell => spell.Building == building.Id)];

    private static string[] NamesOf(IEnumerable<UnitDef> units) => [.. units.Select(unit => unit.Name).Distinct()];

    private static string Few(string[] names) => names.Length <= MostNames ? string.Join(", ", names) : $"{string.Join(", ", names[..(MostNames - 1)])} and {names.Length - MostNames + 1} more";

    private static string Levels(int levels) => levels == 1 ? "1 level" : $"{levels} levels";

    private static string Capital(string text) => char.ToUpperInvariant(text[0]) + text[1..];
}
