using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Game;

/// <summary>Says in words what champions become besides what they are, what each step of it gives, and where they learn it.</summary>
internal static class PathText
{
    /// <summary>What a champion is as well, to go on after their level, like ", warrior and mage". Empty for whoever is on no path.</summary>
    public static string Of(CampaignView campaign, Squad champion) => campaign.PathOf(champion) is { } path ? $", {Small(path.Name)}" : string.Empty;

    /// <summary>All about the path of a champion, for the panel about them: each step that they have taken, and what is still to come. Empty for whoever is on none.</summary>
    public static string About(CampaignView campaign, Squad champion) => campaign.PathOf(champion) is not { } path ? string.Empty
        : string.Join('\n', [$"Their path: {Small(path.Name)}", .. path.Steps.Select((step, number) =>
            $"{(path.Steps.Count == 1 ? string.Empty : $"Step {number + 1}{(number < champion.PathStep ? string.Empty : ", not taken yet")}: ")}{Gives(campaign.Content, step)}")]);

    /// <summary>What a place offers a champion, as it stands on a button: the path, what it gives at once, and the price or why not.</summary>
    public static string Offer(PlayerView campaign, Site site, Squad champion, PathOffer offer) =>
        champion.Study is { } study && study.Path == offer.Path.Id ? $"{offer.Path.Name}\nuntil turn {study.Until}"
            : $"{offer.Path.Name}\n{Capital(GivesUpTo(campaign.Content, offer.Path, campaign.StepsTaught(site.Owner, offer.Path.Id)))}"
                + (offer.Refusal is null ? $"\n{EffectText.Gold(offer.Price)} gold, {ConstructionText.Turns(offer.Turns)}" : string.Empty);

    /// <summary>The explanation of that button: every step, what of it their own academy does not teach yet, and that they take one path at most.</summary>
    /// <param name="isShort">With the largest text there is room for hardly more than names.</param>
    public static string Explain(PlayerView campaign, Site site, PathDef path, bool isShort)
    {
        GameContent content = campaign.Content;
        int taught = campaign.StepsTaught(site.Owner, path.Id);
        IEnumerable<string> steps = path.Steps.Select((step, number) => path.Steps.Count == 1 ? $"{Capital(Gives(content, step))}."
            : $"Step {number + 1}{(number < taught ? string.Empty : ", once an academy of yours teaches it")}: {Gives(content, step)}.");
        IEnumerable<string> details = isShort ? [] : path.Steps.Take(taught).SelectMany(step => step.Abilities ?? []).Select(id => content.Abilities[id])
            .Select(ability => $"{ability.Name}: {AbilityText.Describe(ability, content.Rules)}");
        string schools = path.Guild is { } guild ? $"They can also study at the schools of the {content.Districts[guild].Name}." : string.Empty;
        return string.Join('\n', ((string[])["Nobody ever leaves a path or takes a second one.", .. steps, .. details, schools]).Where(line => line.Length > 0));
    }

    /// <summary>Why a champion cannot take a path. Null for what others are refused for as well.</summary>
    public static string? WhyNot(string refusal, PathRules rules) => refusal == "refusal.level-for-path" ? $"They need level {rules.Level} for a path." : null;

    /// <summary>The short lines about a building that teaches paths, one for each of them, like "Mage and warrior: Stand Together".</summary>
    public static string Teaches(GameContent content, BuildingDef building) =>
        string.Join('\n', (building.Paths ?? []).Select(lesson => (Path: content.Paths[lesson.Path], lesson.Step)).Select(lesson => $"{lesson.Path.Name}: {Gives(content, lesson.Path.Steps[lesson.Step - 1])}"));

    /// <summary>The same with all details.</summary>
    public static string About(GameContent content, BuildingDef building)
    {
        PathRules rules = content.Rules.Paths;
        return building.BeginsPaths
            ? $"Champions from level {rules.Level} can take a path here, once and for good:\n{Teaches(content, building)}\nIt takes {ConstructionText.Turns(rules.Turns)} and {EffectText.Gold(rules.Price)} gold"
            : $"Champions who are on a path learn this, wherever they are, and it costs nothing more:\n{Teaches(content, building)}";
    }

    /// <summary>What one step of a path gives, like "Ward and 60 mana".</summary>
    public static string Gives(GameContent content, PathStepDef step) => EffectText.Listed(
    [
        .. (step.Abilities ?? []).Select(id => content.Abilities[id].Name),
        .. step.Better > 0 ? [$"{step.Better / 100}% more from what they can do"] : Array.Empty<string>(),
        .. step.Mana > 0 ? [$"{step.Mana} mana"] : Array.Empty<string>(),
    ]);

    private static string GivesUpTo(GameContent content, PathDef path, int steps) => Gives(content, new PathStepDef(
        [.. path.Steps.Take(steps).SelectMany(step => step.Abilities ?? [])], path.Steps.Take(steps).Sum(step => step.Mana), path.Steps.Take(steps).Sum(step => step.Better)));

    /// <summary>The name in the middle of a sentence.</summary>
    public static string Small(string name) => name.Length == 0 ? name : char.ToLowerInvariant(name[0]) + name[1..];

    private static string Capital(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];
}
