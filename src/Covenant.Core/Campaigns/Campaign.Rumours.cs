using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>What travellers see on the way to a tavern and tell there, and what the spies of a town know about the places around it.</summary>
public sealed partial class Campaign
{
    /// <summary>
    /// A traveller sees as far as an army, and overlooks everybody whom an army would overlook. They remember the places and the armies of
    /// players other than the one whom they are going to tell of them, each as they last saw it.
    /// </summary>
    /// <param name="host">Who has the tavern.</param>
    /// <param name="lookout">What that player sees themselves. Nobody has to tell them of an army that they see at the same time.</param>
    private void Notice(Traveller traveller, int host, Lookout lookout)
    {
        int sight = Content.Rules.Sight.Army;
        foreach (Site site in State.Sites.Where(site => site.Owner != host && Map.Grid.Distance(traveller.Position, site.Position) <= sight))
        {
            traveller.SeenPlaces.RemoveAll(seen => seen.Site.Id == site.Id);
            traveller.SeenPlaces.Add(new SeenSite(State.Turn, site.AsSeen()));
        }

        foreach (Army army in State.Armies.Where(army => army.Owner != host && army.Owner != Player.Nobody
            && Map.Grid.Distance(traveller.Position, army.Position) <= Math.Min(sight, VisibilityOf(army.Squads))))
        {
            traveller.SeenArmies.RemoveAll(seen => seen.Army.Id == army.Id);
            if (!lookout.Sees(army))
            {
                traveller.SeenArmies.Add(new SeenArmy(State.Turn, army.AsSeen()));
            }
        }
    }

    /// <summary>Nothing of what a traveller has seen is left, because they have told of it, or go where nobody asks.</summary>
    private static void Forget(Traveller traveller)
    {
        traveller.SeenPlaces.Clear();
        traveller.SeenArmies.Clear();
    }

    /// <summary>
    /// A traveller tells the owner of a tavern what they have seen on the way. The player remembers all places of which they know nothing
    /// newer, like others out of their sight. Of an army that was on the march they only hear, because nobody knows where it is now. What
    /// changes nothing in what they know is not worth a word.
    /// </summary>
    private void Tell(Traveller traveller, Site tavern)
    {
        int host = tavern.Owner;
        Knowledge knowledge = State.Players[host].Knowledge;
        Lookout lookout = new(this, host);
        SeenArmy[] armies = [.. traveller.SeenArmies.Where(seen => seen.Army.Owner != host && !IsKnown(seen))];
        List<Rumour> rumours = [.. armies.Select(seen => new Rumour(seen.Turn, seen.Army.Position, PlaceOf(seen)?.Site, seen.Army))];
        foreach (SeenSite seen in traveller.SeenPlaces.FindAll(seen => IsNew(seen) && State.Sites.Exists(site => site.Id == seen.Site.Id && site.Owner != host)))
        {
            Site? known = knowledge.Sites.Find(place => place.Site.Id == seen.Site.Id)?.Site;
            Army? there = Array.Find(armies, army => PlaceOf(army) == seen)?.Army;
            Hear(host, seen, there);
            if (there is null && known?.Owner != seen.Site.Owner)
            {
                rumours.Add(new Rumour(seen.Turn, seen.Site.Position, seen.Site, null));
            }
        }

        if (rumours.Count > 0)
        {
            _events.Add(new RumoursHeard(
                host, tavern.Id, traveller.Kind, [.. rumours.OrderByDescending(rumour => rumour.Army is { } army ? StrengthOf(army.Squads) : 0).ThenByDescending(rumour => rumour.Turn)]));
        }

        // Whoever looked there themselves in the same turn did so later in it.
        bool IsNew(SeenSite seen) => seen.Turn > knowledge.SeenOn(Map.Grid.IndexOf(seen.Site.Position)) && !lookout.Sees(seen.Site.Position);

        // Somebody has seen the same army later, or sees it now.
        bool IsKnown(SeenArmy seen) => (FindArmy(seen.Army.Id) is { } now && lookout.Sees(now))
            || knowledge.Armies.Exists(army => army.Id == seen.Army.Id && knowledge.SeenOn(Map.Grid.IndexOf(army.Position)) >= seen.Turn);

        // The place of its owner in which an army stood when they saw both.
        SeenSite? PlaceOf(SeenArmy seen) => traveller.SeenPlaces.Find(place => place.Turn == seen.Turn && place.Site.Position == seen.Army.Position && place.Site.Owner == seen.Army.Owner);
    }

    /// <summary>The spies of a player tell what stands in the places that they know, and who, but for whoever hides there.</summary>
    /// <returns>Whether there is something among it that can open a way, or close one.</returns>
    private bool AskSpies(int player, Lookout lookout)
    {
        bool isNew = false;
        foreach (Site site in SpiedPlaces(player))
        {
            Army? there = ArmyAt(site.Position) is { } army && !Hides(army.Squads) ? army : null;
            if (!lookout.Sees(site.Position) || (there is not null && !lookout.Sees(there)))
            {
                isNew |= Hear(player, new SeenSite(State.Turn, site), there);
            }
        }

        return isNew;
    }

    /// <summary>A player learns from somebody else what a place was like, and who stood there. If somebody hides there now, nobody has noticed.</summary>
    /// <param name="there">The army of its owner that stood there, or null.</param>
    /// <returns>Whether that can open a way, or close one.</returns>
    internal bool Hear(int player, SeenSite seen, Army? there)
    {
        Knowledge knowledge = State.Players[player].Knowledge;
        knowledge.See(seen.Turn, Map.Grid.IndexOf(seen.Site.Position));
        knowledge.Armies.RemoveAll(army => army.Id == there?.Id || (army.Position == seen.Site.Position && !Hides(army.Squads)));
        if (there is not null)
        {
            knowledge.Armies.Add(there.AsSeen());
        }

        return knowledge.Remember(seen.Turn, seen.Site);
    }
}
