using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Game;

/// <summary>What a hamlet brings, now and with the right buildings. Its raw goods have a name, but nobody has to count them.</summary>
internal static class HamletText
{
    /// <summary>
    /// What becomes of what they make there, for the player who looks at it: "+5 gold for raw flour. With a Market in Capital: 24 food
    /// instead." For a hamlet of somebody else it is the same, with a word before it that says so.
    /// </summary>
    public static string Describe(PlayerView campaign, Site site)
    {
        if (campaign.PlaceOf(site).Raw is not { } raw)
        {
            return "What they make here needs no more work. It comes to its owner every turn.";
        }

        if (site.Ruins > 0)
        {
            return $"There is no {raw.Name} until it is repaired.";
        }

        bool isOurs = site.Owner == campaign.Viewer;
        RawGoods goods = campaign.RawGoodsOf(site, campaign.Viewer);
        if (goods.Market is { } market && (goods.Income, goods.Yields) == (raw.Income, raw.Yields))
        {
            string made = EffectText.Amounts(raw.Income, raw.Yields);
            return isOurs ? $"{market.Name} makes {made} of its {raw.Name}." : $"If it were yours, {market.Name} would make {made} of its {raw.Name}.";
        }

        return (isOurs ? string.Empty : "If it were yours: ") + $"+{goods.Sold} gold for raw {raw.Name}.{WithBuildings(campaign, raw, goods, isOurs)}";
    }

    /// <summary>Gold and goods that a hamlet brings the player who looks at it, or would bring them if it were theirs.</summary>
    public static (int Income, Goods Yields) Brings(PlayerView campaign, Site site)
    {
        PlaceDef place = campaign.PlaceOf(site);
        RawGoods goods = campaign.RawGoodsOf(site, campaign.Viewer);
        return (place.Income + goods.Income + goods.Sold, place.Yields + goods.Yields);
    }

    /// <summary>What it takes to get more for what is still sold raw, with a space before it. Empty when there is nothing to say.</summary>
    /// <param name="isOurs">Whoever does not hold the hamlet yet does not read about every single building. That would be too long.</param>
    private static string WithBuildings(PlayerView campaign, RawDef raw, RawGoods goods, bool isOurs)
    {
        if (goods.Market is not { } market)
        {
            return " You have no village or town that could make more of it.";
        }

        BuildingDef[] standing = [.. campaign.BuildingsAt(market)];
        (int Income, Goods Yields, Func<BuildingDef, int> PerWorker)[] parts =
        [
            (raw.Income, default, building => building.IncomePerWorker),
            (0, new Goods(Food: raw.Yields.Food), building => building.YieldsPerWorker.Food),
            (0, new Goods(Drink: raw.Yields.Drink), building => building.YieldsPerWorker.Drink),
            (0, new Goods(Armaments: raw.Yields.Armaments), building => building.YieldsPerWorker.Armaments),
            (0, new Goods(Crystal: raw.Yields.Crystal), building => building.YieldsPerWorker.Crystal),
        ];
        (string Name, string Amount)[] missing =
        [
            .. parts.Where(part => (part.Income, part.Yields) != default && !Array.Exists(standing, building => part.PerWorker(building) > 0))
                .Select(part => (Building: FirstOf(part.PerWorker), Amount: EffectText.Amounts(part.Income, part.Yields)))
                .Where(part => part.Building is not null)
                .Select(part => (part.Building!.Name + (ConstructionText.LeftOf(campaign, market, part.Building) is { } left ? $" ({left})" : string.Empty), part.Amount)),
        ];
        return missing switch
        {
            [] => market is { Rests: > 0 } or { Ruins: > 0 } ? $" {market.Name} is damaged and makes nothing but food of it." : string.Empty,
            [var (name, amount)] => $" With {EffectText.A(name)} in {market.Name}: {amount} instead.",
            _ => $" With buildings in {market.Name}: {EffectText.Listed([.. missing.Select(part => isOurs ? $"{part.Amount} ({part.Name})" : part.Amount)])} instead.",
        };

        BuildingDef? FirstOf(Func<BuildingDef, int> perWorker) => campaign.Content.Buildings.Values.Where(building => perWorker(building) > 0)
            .OrderBy(building => building.Tier).ThenBy(building => building.Id, StringComparer.Ordinal).FirstOrDefault();
    }
}
