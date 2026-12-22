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
        string fresh = isBuilt ? string.Empty : "New ";
        string[] troops = NamesOf(TroopsOf(campaign, town, building).Where(unit => unit.District is null));
        string[] heroes = NamesOf(TroopsOf(campaign, town, building).Where(unit => unit.District is not null));
        string[] spells = SpellsOf(campaign, town, building);
        (bool IsPresent, string Text)[] effects =
        [
            (troops.Length > 0, Capital($"{fresh}recruits: {Few(troops)}")),
            (heroes.Length > 0, Capital($"{fresh}hero: {Few(heroes)}")),
            (spells.Length > 0, Capital($"{fresh}spells: {Few(spells)}")),
            (building.Pays, Pay(campaign, town, building, isBuilt)),
            (building.Training > 0, $"Recruits from here start {Levels(building.Training)} higher"),
            (building.Room > 0, $"Room for {building.Room}{(isBuilt ? string.Empty : " more")} squads of guards"),
            (building.Mana > 0, $"+{building.Mana} mana for all your casters"),
            (building.Needs != default, $"Costs {EffectText.Amounts(0, building.Needs)} per turn"),
        ];
        string[] lines = [.. effects.Where(effect => effect.IsPresent).Select(effect => effect.Text)];
        return lines.Length > 0 ? lines
            : [$"Needed for {Few([.. campaign.BuildingsFor(town).Where(other => other.After == building.Id).Select(other => other.Name)])}"];
    }

    /// <summary>The same with all details, for its explanation. One line each.</summary>
    public static string Explain(PlayerView campaign, Site town, BuildingDef building)
    {
        // What stands already is part of the income, so a second one would not bring the same.
        int change = town.Buildings.Contains(building.Id) ? 0 : campaign.GainOf(town, building).Net;
        string now = change == 0 ? string.Empty : $"\nYou would have {Math.Abs(change)} gold {(change > 0 ? "more" : "less")} per turn right now";
        string[] troops = NamesOf(TroopsOf(campaign, town, building));
        string[] spells = SpellsOf(campaign, town, building);
        (bool IsPresent, string Text)[] effects =
        [
            (troops.Length > 0, $"Recruits: {string.Join(", ", troops)}"),
            (spells.Length > 0, $"Spells for all your casters: {string.Join(", ", spells)}"),
            (building.Pays, $"+{EffectText.Amounts(building.IncomePerWorker, building.YieldsPerWorker)} per turn from everyone who works in this district{now}"),
            (building.Pays && IsFirst(campaign, town, building), $"Work for up to {campaign.PlaceOf(town).Workplaces} followers"),
            (building.Training > 0, $"Recruits of this district start {Levels(building.Training)} higher"),
            (building.Room > 0, $"Room for {building.Room} more squads of guards, each of them a follower"),
            (building.Mana > 0, $"+{building.Mana} mana for all your casters"),
            (building.Needs != default, $"-{EffectText.Amounts(0, building.Needs)} per turn{now}"),
        ];
        return string.Join('\n', effects.Where(effect => effect.IsPresent).Select(effect => effect.Text));
    }

    /// <summary>Whom a building brings to a town. The first one of a guild also brings its hero.</summary>
    public static IEnumerable<UnitDef> TroopsOf(PlayerView campaign, Site town, BuildingDef building)
    {
        string leading = campaign.PeopleOf(town).LeadingRace;
        bool isFirst = IsFirst(campaign, town, building);
        return campaign.TroopsOf(town).Where(unit => (unit.Building == building.Id || (isFirst && unit.District == building.District)) && (unit.Race is null || unit.Race == leading))
            .OrderBy(unit => unit.District is not null);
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
    /// What followers make in a building: what comes of it now, and what everyone adds who comes later. Nobody can work in one
    /// that waits for another one, so it only says what a worker would make there.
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
            : $"+{now} per turn now" + (gain.FreePlaces > 0 ? $", +{later} for every new worker" : string.Empty);
    }

    /// <summary>What there is more of, as far as it is one of these goods.</summary>
    private static Goods MoreOf(Goods all, Goods these)
    {
        return new Goods(
            Drink: Only(all.Drink, these.Drink), Armaments: Only(all.Armaments, these.Armaments), Crystal: Only(all.Crystal, these.Crystal), Food: Only(all.Food, these.Food));

        static int Only(int more, int made) => made > 0 ? Math.Max(0, more) : 0;
    }

    private static bool IsFirst(PlayerView campaign, Site town, BuildingDef building) =>
        building.After is null && !town.Buildings.Exists(id => campaign.Content.Buildings[id].District == building.District);

    private static string[] SpellsOf(PlayerView campaign, Site town, BuildingDef building) =>
        [.. campaign.Content.SpellsOf(campaign.State.Players[town.Owner].Faction.Faith).Where(spell => spell.Building == building.Id).Select(spell => spell.Name)];

    private static string[] NamesOf(IEnumerable<UnitDef> units) => [.. units.Select(unit => unit.Name).Distinct()];

    private static string Few(string[] names) => names.Length <= MostNames ? string.Join(", ", names) : $"{string.Join(", ", names[..(MostNames - 1)])} and {names.Length - MostNames + 1} more";

    private static string Levels(int levels) => levels == 1 ? "1 level" : $"{levels} levels";

    private static string Capital(string text) => char.ToUpperInvariant(text[0]) + text[1..];
}
