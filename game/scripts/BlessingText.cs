using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Game;

/// <summary>Says in words what it means that weapons and armour are consecrated. The same word stands everywhere, so that one learns it once.</summary>
internal static class BlessingText
{
    /// <summary>Like "consecrated +2".</summary>
    public static string NameOf(int steps) => $"consecrated +{steps}";

    /// <summary>What it gives to a squad, like "+4% damage of Order, +4% of Life, -10% harm from spells". Empty for nothing.</summary>
    /// <param name="owner">Whom the squad fights for. Nobody else has a faith.</param>
    public static string Describe(GameContent content, FactionDef? owner, int steps)
    {
        if (steps <= 0 || content.Rules.Equipment.Blessing is not { } blessing)
        {
            return string.Empty;
        }

        IEnumerable<string> damage = Damage(content, owner, steps).Select((of, number) => $"+{of.Percent}% {(number == 0 ? "damage " : string.Empty)}of {of.Element}");
        return string.Join(", ", [.. damage, $"-{steps * blessing.Resistance / 100}% harm from spells"]);
    }

    /// <summary>The same for one step in a sentence, like "do 2% more damage of Order and 2% of Life, and spells hurt them 5% less".</summary>
    public static string Does(GameContent content, FactionDef owner)
    {
        IEnumerable<string> damage = Damage(content, owner, 1).Select((of, number) => $"{of.Percent}% {(number == 0 ? "more damage " : string.Empty)}of {of.Element}");
        return $"do {string.Join(" and ", damage)}, and spells hurt them {(content.Rules.Equipment.Blessing?.Resistance ?? 0) / 100}% less";
    }

    /// <summary>How often weapons and armour are consecrated with a building, together with everything that has to stand before it.</summary>
    public static int StepsWith(PlayerView campaign, BuildingDef building) =>
        Math.Min(campaign.Content.Rules.Equipment.Best, campaign.Content.WayTo(building).Sum(part => part.Blessing));

    /// <summary>For the explanation of a building that consecrates.</summary>
    public static string About(PlayerView campaign, FactionDef owner, BuildingDef building) =>
        $"Consecrates weapons and armour of squads that stand here, up to +{StepsWith(campaign, building)}. Every + is {Describe(campaign.Content, owner, 1)}";

    private static IEnumerable<(int Percent, string Element)> Damage(GameContent content, FactionDef? owner, int steps) =>
        (content.MagicOf(owner, new Kit(0, Blessing: steps)) ?? new Dictionary<string, int>()).Select(element => (element.Value / 100, content.Elements[element.Key].Name));
}
