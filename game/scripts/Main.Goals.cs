using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Game;

// How the game is won, who is in the way, and what is worth doing until then. All of it is what the player can know.
public partial class Main
{
    private const string HowToWin = "You win when no rival is left. Whoever has neither an army nor a town whose people join them is out of the game.";

    /// <summary>How many places the list names that the army is strong enough to take. The closest ones come first.</summary>
    private const int MostPrey = 2;

    /// <summary>How many armies of rivals the list names. The closest ones come first.</summary>
    private const int MostDangers = 2;

    /// <summary>Armies of rivals that the player sees right now.</summary>
    private IEnumerable<TurnRow> Dangers()
    {
        PlayerView view = _session.View;
        GridPoint[] own = [.. _session.HumanArmies.Select(army => army.Position), .. _session.HumanPlaces.Select(site => site.Position)];
        foreach (Army army in view.State.Armies.Where(army => army.Owner != _session.HumanPlayer && army.Owner != Player.Nobody)
            .OrderBy(army => own.Select(position => view.Map.Grid.Distance(position, army.Position)).DefaultIfEmpty().Min()).Take(MostDangers))
        {
            // Nobody in its way is known to the player, so this is the most that it could do.
            TravelField costs = view.TravelCosts(army, view.FullMovement(army.Squads));
            string[] targets = [.. _session.HumanPlaces.Where(site => view.Map.Grid.AreAdjacent(army.Position, site.Position) || costs.CostOf(site.Position) < Pathfinder.Unreachable).Select(site => site.Name)];
            yield return new TurnRow(
                TurnRowKind.Danger,
                $"Army of {_session.NameOf(army.Owner)} in sight",
                targets.Length > 0 ? $"It could attack {EffectText.Listed(targets)} in its next turn." : "It is too far away to attack a place of yours in its next turn.",
                () => _world.Show(army.Position))
            {
                Detail = Against(view.StrengthOf(army.Squads)),
            };
        }
    }

    /// <summary>
    /// What is worth doing in the next turns, as far as the player can know. How to win always comes first. The first steps go
    /// away once they are done.
    /// </summary>
    private IEnumerable<TurnRow> Goals()
    {
        PlayerView view = _session.View;
        GridPoint home = Selected?.Position ?? _session.HumanStart;
        Site[] others = [.. view.State.Sites.Where(site => site.Owner != _session.HumanPlayer).OrderBy(site => view.Map.Grid.Distance(home, site.Position))];
        Site? capital = NextToTake(others);
        HashSet<string> named = capital is null ? [] : [capital.Id];
        if (HowToGoOnWinning(capital) is { } victory)
        {
            yield return victory;
        }

        foreach ((PlaceKind kind, string take, string? find, string hint) in ((PlaceKind, string, string?, string)[])
        [
            (PlaceKind.Temple, "Free a temple", "Look for a temple", "Magical creatures join you at a temple of your own."),
            (PlaceKind.Village, "Take a village", "Look for a village", "New followers come to your villages. They become recruits, workers and guards."),

            // Not every world has them, so nobody has to look for one.
            (PlaceKind.Hamlet, "Take a hamlet", null, "Fields, vineyards and mines supply your settlements, which make food and other goods out of it."),
        ])
        {
            if (_session.HumanPlaces.Any(site => view.PlaceOf(site).Kind == kind))
            {
                continue;
            }

            if (Array.Find(others, site => view.PlaceOf(site).Kind == kind) is { } closest)
            {
                named.Add(closest.Id);
                yield return new TurnRow(TurnRowKind.Goal, $"{take}: {closest.Name}", $"{hint}\nThis is the closest one that you know. {StrengthsAt(closest)}", () => ShowPlace(closest));
            }
            else if (find is not null)
            {
                yield return new TurnRow(TurnRowKind.Goal, find, $"{hint}\nYou have not seen one that you could take. A click shows where there is land that you do not know.", () => ShowWhereToLook(home));
            }
        }

        Site[] prey = [.. others.Where(site => _world.DangerAt(site.Position) == Danger.Weaker)];
        foreach (Site site in prey.Where(site => !named.Contains(site.Id)).Take(MostPrey))
        {
            yield return new TurnRow(TurnRowKind.Goal, $"Weaker than you: {site.Name}", $"As far as you know, your army is stronger than whoever is there. {StrengthsAt(site)}", () => ShowPlace(site));
        }

        if (prey.Length == 0 && Array.Find(others, site => !named.Contains(site.Id) && _world.DangerAt(site.Position) != Danger.None) is { } strong)
        {
            yield return new TurnRow(
                TurnRowKind.Goal,
                $"Grow strong for: {strong.Name}",
                "You know of no place whose guards are weaker than your army, and this is the closest one. Recruit in your town, and let armies join each other.",
                () => ShowPlace(strong))
            {
                Detail = Against(view.StrengthOf(view.DefendersAt(strong.Position))),
            };
        }
    }

    /// <summary>
    /// The town of a rival that would bring the player closest to victory: of the rival who is closest, the one with the most fame.
    /// A town whose people do not join them does not keep them in the game. Null as long as the player knows of none.
    /// </summary>
    /// <param name="others">All places of others that the player knows, the closest first.</param>
    private Site? NextToTake(IEnumerable<Site> others)
    {
        PlayerView view = _session.View;
        return others.Where(site => site.Owner != Player.Nobody && view.PlaceOf(site).Kind == PlaceKind.Town && view.AttitudeAt(site, site.Owner) != Attitude.Hostile)
            .GroupBy(site => site.Owner).FirstOrDefault()?.MaxBy(site => view.PlaceOf(site).Fame);
    }

    /// <summary>The next step on the way to victory: to find a rival, or to take the town that keeps one in the game. Null when nobody has to be beaten.</summary>
    /// <param name="capital">See <see cref="NextToTake"/>.</param>
    private TurnRow? HowToGoOnWinning(Site? capital)
    {
        PlayerView view = _session.View;
        int[] all = [.. Enumerable.Range(0, view.State.Players.Count).Where(player => player != _session.HumanPlayer)];
        int[] left = [.. all.Where(player => !view.State.Players[player].IsDefeated)];
        if (left.Length == 0)
        {
            return null;
        }

        string howMany = left.Length == all.Length ? $"{left.Length} rivals left" : $"{left.Length} of {all.Length} rivals left";
        if (capital is not null)
        {
            string where = $"{capital.Name} of {_session.NameOf(capital.Owner)}";
            int theirs = view.StrengthOf(view.DefendersAt(capital.Position));
            return new TurnRow(
                TurnRowKind.Victory,
                $"Win: take {(capital.Name == view.PlaceOf(capital).Name ? "the " : string.Empty)}{where}",
                $"{HowToWin}\n{(view.SeenOn(capital) is var turn && turn < view.State.Turn ? $"You have seen who guards it on turn {turn}. Others may have come since then." : "You see who guards it right now.")}",
                () => ShowPlace(capital))
            {
                Detail = all.Length == 1 ? Against(theirs) : $"{theirs}, {(_world.StrengthOfAttack is { } ours ? $"yours {ours}" : "you have no army")}. {howMany}",
            };
        }

        // A place or an army of theirs shows roughly where they live.
        Site? trace = view.State.Sites.Find(site => left.Contains(site.Owner));
        string name = all.Length > 1 ? "a rival" : _session.NameOf(left[0]);
        GridPoint from = trace?.Position ?? Selected?.Position ?? _session.HumanStart;
        return new TurnRow(
            TurnRowKind.Victory,
            trace is null ? $"Win: find {(all.Length > 1 ? "your rivals" : name)}" : $"Win: find the town of {_session.NameOf(trace.Owner)}",
            $"{HowToWin}\n{(trace is null ? $"You have not seen a place of {name} yet." : $"{trace.Name} belongs to {_session.NameOf(trace.Owner)}, so their town cannot be far.")} A click shows where there is land that you do not know.",
            () => ShowWhereToLook(from))
        {
            Detail = all.Length == 1 ? "A click shows where to look" : $"A click shows where to look. {howMany}",
        };
    }

    /// <summary>Shows land that the player does not know, and the path to it for an army of theirs.</summary>
    private void ShowWhereToLook(GridPoint from)
    {
        PlayerView view = _session.View;
        if (view.WhereToLook(from) is not { } tile)
        {
            Say("You know all the land that anybody could walk to.");
            return;
        }

        if ((Selected ?? _session.HumanArmies.MaxBy(army => view.StrengthOf(army.Squads))) is { } army)
        {
            if (Selected != army)
            {
                Select(army);
                RefreshStatus();
            }

            ShowPath(army, tile);
            Say("There is land that you do not know. Another right-click on the marked tile sends your army there.");
        }

        _world.Show(tile);
    }

    /// <summary>The strength of somebody against that of the army that would attack.</summary>
    private string Against(int theirs) => _world.StrengthOfAttack is { } ours ? $"Strength {theirs}, your army {ours}" : $"Strength {theirs}, and you have no army";

    private string StrengthsAt(Site site) => _world.DangerAt(site.Position) == Danger.None ? "Nobody guards it." : $"{Against(_session.View.StrengthOf(_session.View.DefendersAt(site.Position)))}.";
}
