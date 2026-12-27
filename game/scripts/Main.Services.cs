using Covenant.Core.Campaigns;
using Covenant.Core.World;

namespace Covenant.Game;

// What travellers tell in a tavern of the player, and of whom the spies warn. The view of the player knows both.
public partial class Main
{
    /// <summary>How many of all rumours that somebody tells get a line of their own. The most important ones come first.</summary>
    private const int MostRumours = 2;

    /// <summary>
    /// Armies that the player does not see, and of which their spies warn. They share the room with those in sight, but there is always one
    /// line for them. If an army could reach several towns, it is the one where it would be first.
    /// </summary>
    /// <param name="inSight">How many armies the list names already.</param>
    private IEnumerable<TurnRow> Warnings(int inSight)
    {
        PlayerView view = _session.View;
        SpyWarning[] unseen = [.. view.WarningsFor(_session.HumanPlayer).Where(warning => view.ArmyAt(warning.Position) is null).DistinctBy(warning => warning.Position)];
        foreach (SpyWarning warning in unseen.Take(Math.Max(1, MostDangers - inSight)))
        {
            Site town = view.State.Sites.Single(site => site.Id == warning.Town);
            yield return new TurnRow(
                TurnRowKind.Danger,
                $"Spies: army of {_session.NameOf(warning.Owner)}",
                $"Your spies at {town.Name} warn you. This army could be there {(warning.Turns == 1 ? "in its next turn" : $"within {warning.Turns} of its turns")}."
                    + $"{(warning.Strength is null ? " They cannot tell how strong it is." : string.Empty)}\nYou do not see it yourself. A click shows where it is.",
                () => ShowTile(warning.Position))
            {
                Detail = ServiceText.Away(warning, town),
            };
        }
    }

    private void TellOfRumours(RumoursHeard heard)
    {
        string tavern = _session.View.State.Sites.Find(site => site.Id == heard.Site)?.Name ?? "your tavern";
        string who = heard.Kind == TravellerKind.Mercenaries ? "Mercenaries" : "A merchant";
        int left = heard.Rumours.Count - MostRumours;
        foreach ((int number, Rumour rumour) in heard.Rumours.Take(MostRumours).Index())
        {
            string name = ServiceText.Name(_session, rumour);
            _news.Add(new News(name, rumour.Position, ServiceText.Detail(_session, rumour))
            {
                // The line at the top only names the first one, or it would be long and take the room of the list.
                Sentence = number == 0 ? $"{name}." : string.Empty,
                Explanation = $"{who} at {tavern} saw it on the way. Much can have changed since then. A click shows where it was."
                    + (left > 0 ? $"\nThey have seen {left} more {(left == 1 ? "place or army" : "places and armies")} that you did not know of. Your map shows the places." : string.Empty),
                Open = () => ShowTile(rumour.Position),
            });
        }
    }

    /// <summary>Looks at a tile where there may be nothing to see, so a ring marks it until the player has found it.</summary>
    private void ShowTile(GridPoint tile)
    {
        _world.Pointed = tile;
        _world.Show(tile);
    }
}
