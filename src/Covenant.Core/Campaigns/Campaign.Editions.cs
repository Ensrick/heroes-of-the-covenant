using Covenant.Core.Definitions;

namespace Covenant.Core.Campaigns;

/// <summary>
/// What happens in a game that began before the content changed in a way that running games follow. Each of these steps belongs to
/// one <see cref="CampaignState.Edition"/> and happens once, when somebody opens such a game for the first time. After that it is
/// like any other, so whatever is wrong with it later is a mistake and not repaired in silence.
/// </summary>
public sealed partial class Campaign
{
    /// <summary>For games that were just read from a file. It must not trust anything in them, because nobody has checked them yet.</summary>
    public void CatchUp()
    {
        if (State.Edition is < 0 or >= CampaignState.NewestEdition)
        {
            return;
        }

        if (State.Edition < 1)
        {
            LetNeedsStand();
        }

        if (State.Edition < 2)
        {
            LetSmithsMove();
            LetNeedsStand();
        }

        if (State.Edition < 3)
        {
            LetEnchantersCome();
            LetNeedsStand();
        }

        if (State.Edition < 4)
        {
            LetTownsTeach();
        }

        State.Edition = CampaignState.NewestEdition;
    }

    /// <summary>
    /// Edition 1: guilds begin with a main building, and a building can need others from all over its town. What a later edition adds
    /// can need more of them, so this happens again after it. Everything stands now that a place would have had to build before what
    /// it has or what is under way there, and nobody pays for it. Players remember other places with it as well, because it was
    /// there all the time. Somebody hears of those that use up goods from now on.
    /// </summary>
    private void LetNeedsStand()
    {
        foreach (Site site in State.Sites.Concat(State.RememberedSites()))
        {
            foreach (string id in site.Buildings.Concat(site.UnderWay.Select(work => work.Building).OfType<string>()).Where(Content.Buildings.ContainsKey).ToArray())
            {
                IEnumerable<string> others = site.Buildings.Where(other => other != id && Content.Buildings.ContainsKey(other));
                foreach (BuildingDef needed in Content.NeededFor(Content.Buildings[id], others).SkipLast(1))
                {
                    // The list begins with the oldest, and this has to be older than what needs it.
                    int place = site.Buildings.IndexOf(id);
                    site.Buildings.Insert(place < 0 ? site.Buildings.Count : place, needed.Id);
                    site.UnderWay.RemoveAll(work => work.Building == needed.Id);
                    Tell(site, needed.Needs == default ? [] : [needed.Id]);
                    if (State.Sites.Contains(site))
                    {
                        EndGoal(site, needed.Id);
                    }
                }
            }
        }
    }
}
