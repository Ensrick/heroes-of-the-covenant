using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Game;

/// <summary>What the player reads about a castle whose lord lives in peace. The rules are in docs/design/world.md, "Castles".</summary>
internal static class CastleText
{
    /// <summary>For the panel: that nobody can attack it, and what its lord still wants. Empty for all other places.</summary>
    /// <param name="isShort">Where there is little room. The name of the place says already that its lord lives in peace.</param>
    public static string About(PlayerView campaign, Site site, bool isShort = false)
    {
        if (!campaign.IsAtPeace(site))
        {
            return string.Empty;
        }

        IReadOnlyList<Wish> wishes = campaign.WishesOf(site, campaign.Viewer);
        return wishes.Count == 0 ? "Its lord lives in peace and asks for nothing."
            : $"{(isShort ? "Joins you" : "Its lord lives in peace, and joins you with the whole castle")} once the land around it is safe. {Done(wishes)}\n{Left(campaign, wishes)}";
    }

    /// <summary>
    /// For the panel: what the lord still owes the player, and where they get it. One who serves the player also says for what else there is a reward.
    /// Empty when that is nothing.
    /// </summary>
    /// <param name="isShort">Where there is little room.</param>
    public static string Rewards(PlayerView campaign, Site site, bool isShort = false)
    {
        string[] done = [.. campaign.RewardsFor(campaign.Viewer).Where(reward => reward.Castle.Id == site.Id).Select(reward => reward.Lair.Name)];
        string[] open = site.Owner != campaign.Viewer || campaign.Content.Rules.Rewards is null ? []
            : [.. campaign.LandOf(site).Where(lair => campaign.PlaceOf(lair).Kind == PlaceKind.Lair && lair.Guards.Count > 0).Select(lair => lair.Name).Distinct()];
        string[] lines =
        [
            done.Length == 0 ? string.Empty : isShort ? "Its lord has a reward for you." : $"Its lord has a reward for you, because you have beaten those in {string.Join(", ", done)}. An army of yours has to come here for it.",
            open.Length == 0 ? string.Empty : $"Its lord has a reward for whoever beats those in {string.Join(", ", open)}.",
        ];
        return string.Join('\n', lines.Where(line => line.Length > 0));
    }

    /// <summary>What the lord says when they give it: "For beating those in Wolf den you get 300 gold."</summary>
    public static string Thanks(PlayerView campaign, LordRewarded reward) =>
        $"For beating those in {NameOf(campaign, reward.Lair)} you get {(reward.Gold > 0 ? $"{EffectText.Gold(reward.Gold)} gold" : "weapons and armour for a whole squad")} from the lord of {NameOf(campaign, reward.Castle)}.";

    /// <summary>What a larger castle brings, for the question whether to pay for it.</summary>
    public static string Improvement(PlayerView campaign, Site site)
    {
        (PlaceDef now, GrowthDef growth) = (campaign.PlaceOf(site), campaign.GrowthOf(site)!);
        PlaceDef next = campaign.Content.Places[growth.Into];
        string[] changes =
        [
            Change(now.Home?.Count ?? 0, next.Home?.Count ?? 0, "defend it"),
            Change(now.Riders?.Count ?? 0, next.Riders?.Count ?? 0, "ride out to protect the land around it"),
            Change(now.Slots, next.Slots, "of each side fight at once"),
        ];
        return $"It becomes a {next.Name.ToLowerInvariant()} in {ConstructionText.Turns(growth.Turns)}.\n{string.Join('\n', changes.Where(change => change.Length > 0))}\n"
            + "The new squads come one after the other, and cost nothing.";

        static string Change(int before, int after, string what) => before == after ? string.Empty : $"{after} squads {what}, not {before}.";
    }

    private static string NameOf(PlayerView campaign, string id) => campaign.State.Sites.Find(site => site.Id == id)?.Name ?? "a place";

    /// <summary>
    /// What it takes to attack a castle that others hold, or how far a siege has come. Also for the owner of one that somebody besieges. Empty for all
    /// other places.
    /// </summary>
    public static string Siege(PlayerView campaign, Site site)
    {
        if (campaign.Content.Rules.Sieges is not { } rules)
        {
            return string.Empty;
        }

        if (site.Siege is not { } siege)
        {
            return campaign.IsShutTo(campaign.Viewer, site)
                ? $"Its gate is shut. Nobody can attack it without siege equipment, which takes an army beside it {EffectText.Gold(rules.Price)} gold and {ConstructionText.Turns(rules.Turns)}." : string.Empty;
        }

        int left = Math.Max(0, siege.Ready - campaign.State.Turn);
        return siege.Player != campaign.Viewer
            ? $"{campaign.State.Players[siege.Player].Faction.Name} besieges it, and can attack {(left == 0 ? "now" : $"in {ConstructionText.Turns(left)}")}. Nobody comes back to it meanwhile."
            : left == 0 ? "You besiege it, and the siege equipment is ready. An army of yours beside it can attack."
            : $"You besiege it. The siege equipment is ready in {ConstructionText.Turns(left)}, as long as an army of yours stays beside it.";
    }

    /// <summary>The same in few words, for the note at the mouse. Empty where there is nothing to say.</summary>
    public static string SiegeInShort(PlayerView campaign, GridPoint tile) => !campaign.IsShutTo(campaign.Viewer, tile) ? string.Empty
        : campaign.SiteAt(tile)!.Siege is { } siege && siege.Player == campaign.Viewer ? $"Siege equipment in {ConstructionText.Turns(Math.Max(0, siege.Ready - campaign.State.Turn))}"
        : "Has to be besieged";

    /// <summary>What stops an army at the gate of a castle.</summary>
    public static string AtGate(PlayerView campaign, Site site) => campaign.IsAtPeace(site) ? "Its lord lives in peace, so your army stops beside it." : Siege(campaign, site);

    /// <summary>For the note at the mouse.</summary>
    public static string Brief(PlayerView campaign, Site site) => Done(campaign.WishesOf(site, campaign.Viewer));

    /// <summary>What there is to do, in one sentence: "Still to do: beat those in Wolf den, and take Village."</summary>
    public static string Left(PlayerView campaign, IReadOnlyList<Wish> wishes)
    {
        string[] parts = [.. new[] { ("beat those in", Names(isLair: true)), ("take", Names(isLair: false)) }.Where(part => part.Item2.Length > 0).Select(part => $"{part.Item1} {part.Item2}")];
        return parts.Length == 0 ? string.Empty : $"Still to do: {string.Join(", and ", parts)}.";

        string Names(bool isLair) => string.Join(", ", wishes
            .Where(wish => !wish.IsDone && campaign.PlaceOf(wish.Place).Kind == PlaceKind.Lair == isLair)
            .GroupBy(wish => wish.Place.Name).Select(same => same.Count() == 1 ? same.Key : $"{same.Key} ({same.Count()})"));
    }

    /// <summary>For the panel of a castle of the player: who rides out, and where they are. Empty for all other places.</summary>
    public static string Riders(PlayerView campaign, Site site)
    {
        int all = campaign.RidersOf(site).Count;
        if (site.Owner != campaign.Viewer || all == 0)
        {
            return string.Empty;
        }

        int outside = campaign.RidersOutside(site)?.Squads.Count ?? 0;
        int missing = all - outside - site.Riders.Count;
        return $"{EffectText.Rooms(all)} of riders protect the land around it by themselves{(outside > 0 ? $", {outside} of them are outside now" : string.Empty)}."
            + (missing > 0 ? $" {missing} will come later." : string.Empty);
    }

    /// <summary>For the top line and the note at the mouse, when the player points at riders of their own.</summary>
    public static string OfRiders(PlayerView campaign, Army riders) =>
        $"Riders from {campaign.State.Sites.Find(site => site.Id == riders.Castle)?.Name ?? "a castle"}. They protect the land around it by themselves, and cost nothing.";

    /// <summary>"2 of 5 done."</summary>
    public static string Done(IReadOnlyList<Wish> wishes) => $"{wishes.Count(wish => wish.IsDone)} of {wishes.Count} done.";
}
