using Covenant.Core.Definitions;

namespace Covenant.Core.Campaigns;

/// <summary>
/// How champions take a path. Who can take which says <see cref="CampaignView.PathAt"/>. They stay with the army at the place like somebody who
/// studies, and whatever ends a lesson ends this as well, see <see cref="Study"/>. Once they are on a path they never leave it, and nobody
/// forgets a step of it, whatever becomes of the academy.
/// </summary>
public sealed partial class Campaign
{
    private string? Begin(TakePath order)
    {
        if (OwnPlace(order.Site) is not { } site)
        {
            return "refusal.not-your-place";
        }

        if (ArmyFor(site) is not { } army || army.Squads.Find(squad => squad.Id == order.Squad) is not { } champion)
        {
            return "refusal.not-at-school";
        }

        if (!Content.Paths.TryGetValue(order.Path, out PathDef? path))
        {
            return "refusal.path-not-taught";
        }

        PathOffer offer = PathAt(site, champion, path);
        if (offer.Refusal is not null)
        {
            return offer.Refusal;
        }

        if (!Pay(site.Owner, offer.Price, at: site, by: army))
        {
            return "refusal.no-gold";
        }

        champion.Study = new Study(site.Id, null, State.Turn + offer.Turns, offer.Price, path.Id);
        _events.Add(new PathBegan(site.Owner, site.Id, champion.Id, path.Id, champion.Study.Until));
        return null;
    }

    /// <summary>Somebody is on a path from now on, with every step that their side teaches already.</summary>
    private void SetOut(int player, Squad champion, Study study, string path)
    {
        champion.Path = path;
        champion.PathStep = StepsTaught(player, path);
        _events.Add(new PathTaken(player, study.Site, champion.Id, path));
    }

    /// <summary>
    /// When a player's turn begins, what an academy of theirs teaches is known to all who are on its path, wherever they are, before their mana
    /// comes back.
    /// </summary>
    private void TeachSteps(int player)
    {
        foreach (Squad champion in State.Armies.Where(army => army.Owner == player).SelectMany(army => army.Squads))
        {
            if (champion.Path is { } path && StepsTaught(player, path) is var steps && steps > champion.PathStep)
            {
                champion.PathStep = steps;
                _events.Add(new PathGrew(player, champion.Id, path, steps));
            }
        }
    }
}
