using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>Says in words what a tavern, the spies and the magic of a town do for its owner, and what they tell.</summary>
internal static class ServiceText
{
    /// <summary>The button for a look at a spot through magic: only where a town can do that, and locked while it cannot do so now.</summary>
    /// <param name="isOurs">Whether the place belongs to the player.</param>
    public static void Dress(Button button, PlayerView campaign, Site site, bool isOurs)
    {
        ScryOffer? offer = isOurs ? campaign.ScryingAt(site) : null;
        button.Visible = offer is not null;
        if (offer is not null)
        {
            button.Disabled = offer.Refusal is not null;
            button.TooltipText = offer.Refusal is null ? $"{WhatToScry(campaign.Content)} {Capital(Often(offer.Every))}."
                : offer.Wait > 0 ? $"This town can show you the next spot in {ConstructionText.Turns(offer.Wait)}."
                : DeedText.Damaged;
        }
    }

    public static string WhatToScry(GameContent content) => $"See any spot up to {EffectText.Distance(content.Rules.Scrying.Reach)} away until your turn ends.";

    /// <summary>The short lines about a building from which its owner sees a spot far away.</summary>
    public static string Scries(GameContent content, BuildingDef building) => $"Shows a spot up to {EffectText.Distance(content.Rules.Scrying.Reach)} away\n{Capital(Often(building.Scries))}";

    /// <summary>The same with all details.</summary>
    public static string AboutScrying(GameContent content, BuildingDef building)
    {
        ScryRules rules = content.Rules.Scrying;
        return $"{Capital(Often(building.Scries))} you can choose a spot up to {EffectText.Distance(rules.Reach)} from this town, also where nobody has been yet. It costs nothing more.\n"
            + $"Until your turn ends you see everything up to {EffectText.Distance(rules.Sight)} around it: the land, the places and the armies. Nobody notices.\n"
            + "Whoever hides, like rogues and rangers, stays hidden from it";
    }

    /// <summary>What there is around the spot that the player has just chosen, for the line at the top, without what is their own.</summary>
    public static string Scried(PlayerView view, GridPoint spot)
    {
        int places = view.State.Sites.Count(site => site.Owner != view.Viewer && IsThere(site.Position));
        int armies = view.State.Armies.Count(army => army.Owner != view.Viewer && IsThere(army.Position));
        string[] found = [Count(places, "place"), armies == 0 ? "no army" : armies == 1 ? "1 army" : $"{armies} armies"];
        return $"You see this land until your turn ends: {EffectText.Listed(found)} of others.";

        bool IsThere(GridPoint tile) => view.Map.Grid.Distance(spot, tile) <= view.Content.Rules.Scrying.Sight;

        static string Count(int number, string what) => number == 0 ? $"no {what}" : number == 1 ? $"1 {what}" : $"{number} {what}s";
    }

    /// <summary>Like "once every 3 turns".</summary>
    private static string Often(int turns) => turns == 1 ? "once every turn" : $"once every {ConstructionText.Turns(turns)}";

    private static string Capital(string text) => char.ToUpperInvariant(text[0]) + text[1..];

    /// <summary>The short lines about a tavern. A later step only says what it adds.</summary>
    public static string Hosts(HostDef hosts)
    {
        string[] lines =
        [
            hosts.Turns > 0 ? $"Travellers stay {ConstructionText.Turns(hosts.Turns)} longer" : string.Empty,
            hosts.Squads > 0 ? $"Bands bring {hosts.Squads} more {(hosts.Squads == 1 ? "squad" : "squads")} to hire" : string.Empty,
        ];
        return hosts == new HostDef() ? "Draws travellers who visit you\nThey tell what they saw on the way" : string.Join('\n', lines.Where(line => line.Length > 0));
    }

    /// <summary>The same with all details.</summary>
    public static string AboutHosts(HostDef hosts)
    {
        string[] sentences =
        [
            "Mercenaries and merchants who visit you come to this town, if they can walk here, and tell what they saw on the way. No more of them come because of it.",
            hosts.Turns > 0 ? $"They stay here {ConstructionText.Turns(hosts.Turns)} longer." : string.Empty,
            hosts.Squads > 0 ? $"When a band arrives here, {(hosts.Squads == 1 ? "another squad joins" : $"{hosts.Squads} more squads join")} it for you to hire." : string.Empty,
            "Of several taverns they choose the one with the most steps, and then the one where the most people live",
        ];
        return string.Join('\n', sentences.Where(sentence => sentence.Length > 0));
    }

    /// <summary>The short lines about spies.</summary>
    public static string Spies(GameContent content, SpyDef spies)
    {
        string[] lines =
        [
            spies.Armies ? $"Warns of rivals up to {ConstructionText.Turns(content.Rules.Spies.Turns)} away" : string.Empty,
            spies.Strength ? "Guesses how strong they are" : string.Empty,
            spies.Places ? "Shows what stands in places near by" : string.Empty,
        ];
        return string.Join('\n', lines.Where(line => line.Length > 0));
    }

    /// <summary>The same with all details.</summary>
    public static string AboutSpies(GameContent content, SpyDef spies)
    {
        SpyRules rules = content.Rules.Spies;
        string reach = $"up to {rules.Reach / Torus.StraightStep} tiles from this town";
        string[] sentences =
        [
            spies.Armies ? $"Its spies warn you of armies of rivals {reach} that could be here within {ConstructionText.Turns(rules.Turns)}, and of where they are." : string.Empty,
            spies.Strength ? $"They also guess how strong those armies are, to the nearest {rules.Guess}." : string.Empty,
            spies.Places ? $"They know who holds every place {reach}, what stands there and which army is in it." : string.Empty,
            "Whoever hides, like rogues and rangers, stays hidden from them",
        ];
        return string.Join('\n', sentences.Where(sentence => sentence.Length > 0));
    }

    /// <summary>Of whom the spies of a player warn, without those whom the player sees. The game says more about them than spies could.</summary>
    public static IEnumerable<SpyWarning> OfUnseen(PlayerView view) => view.WarningsFor(view.Viewer).Where(warning => view.ArmyAt(warning.Position) is null);

    /// <summary>Of whom the spies of a place of the player warn, for its panel. Empty if there is nobody.</summary>
    public static string AtPlace(GameSession session, Site site)
    {
        SpyWarning[] here = [.. OfUnseen(session.View).Where(warning => warning.Town == site.Id)];
        if (here.Length == 0)
        {
            return string.Empty;
        }

        string others = here.Length == 1 ? string.Empty : $", and {here.Length - 1} more";
        return $"Spies: army of {session.NameOf(here[0].Owner)} {Away(here[0])}{others}.";
    }

    /// <summary>How far away an army is and how strong, as far as the spies can tell, like "2 turns away, strength about 600".</summary>
    private static string Away(SpyWarning warning) => $"{ConstructionText.Turns(warning.Turns)} away{(warning.Strength is { } strength ? $", strength about {strength}" : string.Empty)}";

    /// <summary>The same in short lines, for the list, which also says how far it is from where.</summary>
    /// <param name="town">The town that the army could reach.</param>
    public static string Away(SpyWarning warning, Site town) => $"{ConstructionText.Turns(warning.Turns)} from {town.Name}{(warning.Strength is { } strength ? $"\nStrength about {strength}" : string.Empty)}";

    /// <summary>What a rumour is about, for the line in the list, like "Rumour: army of Reds".</summary>
    public static string Name(GameSession session, Rumour rumour) =>
        rumour.Army is { } army ? $"Rumour: army of {session.NameOf(army.Owner)}" : $"Rumour: {rumour.Place!.Name}";

    /// <summary>Where and when that was, and how many they were, for the line below it.</summary>
    public static string Detail(GameSession session, Rumour rumour)
    {
        string when = $"on turn {rumour.Turn}";
        return rumour switch
        {
            { Army: { } army, Place: { } place } => $"{when} at {place.Name}, {Size(army)}",
            { Army: { } army } => $"{when} on the march, {Size(army)}",
            { Place.Owner: Player.Nobody } => $"{when} it belonged to nobody",
            _ => $"{when} it belonged to {session.NameOf(rumour.Place!.Owner)}",
        };

        static string Size(Army army) => army.Squads.Count == 1 ? "1 squad" : $"{army.Squads.Count} squads";
    }
}
