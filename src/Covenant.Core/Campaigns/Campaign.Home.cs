using Covenant.Core.Definitions;

namespace Covenant.Core.Campaigns;

/// <content>
/// How the people of a place come to defend it, and come back when some have fallen. <see cref="Site.HomeBack"/> says when, and
/// changes in the same command in which somebody falls. Otherwise a save made after that would bring them all back at once.
/// </content>
public sealed partial class Campaign
{
    /// <summary>
    /// Where nobody has ever been called up, everybody stands up at once: at the beginning of a game, and in a save from before
    /// there was any home defence. Where a battle waits, they come one after the other, so that nobody has to fight others than
    /// those whom they went to attack.
    /// </summary>
    public void CallUpHomes()
    {
        foreach (Site site in State.Sites.Where(site => site.HomeBack is null))
        {
            if (State.Pending?.Target != site.Position)
            {
                foreach (string unit in MissingAt(site))
                {
                    StandUp(site, unit);
                }
            }

            site.HomeBack = 0;
        }

        foreach (Site castle in State.Sites.Where(site => site.RidersBack is null && PlaceOf(site).Riders is not null))
        {
            CallUpRiders(castle);
        }
    }

    private void StandUp(Site site, string unit)
    {
        Squad squad = Newcomer(unit, LevelOfHome(site, Content.Units[unit]), site.Owner, site.People);
        Adopt(squad, site.Owner, site);
        site.Home.Add(squad);
        site.HomeFor = site.Owner;

        // Whoever held it for nobody before is gone, so the people speak for themselves.
        if (site.Owner == Player.Nobody && site.Defenders().Count == 1)
        {
            site.Folk = Themes.Draw(Content, State, site);
        }
    }

    /// <summary>
    /// When the turn of an owner begins, the home defence of their places rises to its level, as guards do, and where some are missing
    /// and it is time for it, one squad stands up. Nobody hears of it, because it happens everywhere all the time.
    /// </summary>
    private void ReturnHome(int owner)
    {
        // Nobody gets into a castle that somebody besieges.
        foreach (Site site in State.Sites.Where(site => site.Owner == owner && site.Siege is null))
        {
            foreach (Squad squad in site.Home)
            {
                Strengthen(squad, LevelOfHome(site, Content.Units[squad.Unit]));
            }

            // A place that has just grown has more people who defend it than before, and they come like all others.
            if (MissingAt(site) is not [string next, ..])
            {
                site.HomeBack = 0;
            }
            else if (State.Turn >= (site.HomeBack ?? 0))
            {
                StandUp(site, next);
                site.HomeBack = State.Turn + Content.Rules.Garrisons.HomeTurns;
            }

            if (site.RidersBack is not null)
            {
                ReturnRiders(site);
            }
        }
    }

    /// <summary>After a battle: whoever has fallen comes back in some turns. If others were on their way back already, they still come first.</summary>
    /// <param name="before">How many squads of home defence stood there when it began.</param>
    private void MissHome(Site site, int before)
    {
        if (site.Home.Count < before && site.HomeBack is null or 0)
        {
            site.HomeBack = State.Turn + Content.Rules.Garrisons.HomeTurns;
        }
    }

    /// <summary>
    /// Nobody defends a new owner at once. It takes less time until the first stands up again for whoever they defended last, so
    /// a place can be taken back.
    /// </summary>
    private void LoseHome(Site site) =>
        site.HomeBack = State.Turn + (site.Owner == site.HomeFor ? Content.Rules.Garrisons.HomeTurns : Content.Rules.Garrisons.HomeNewOwner);
}
