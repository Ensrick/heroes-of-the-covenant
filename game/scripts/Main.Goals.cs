using Covenant.Core.Battles;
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

    /// <summary>Armies of rivals that the player sees right now, and then those of whom their spies warn.</summary>
    private IEnumerable<TurnRow> Dangers()
    {
        PlayerView view = _session.View;
        Site[] places = [.. _session.HumanPlaces];

        // Whoever stands in a place is attacked together with it.
        Army[] outside = [.. _session.HumanArmies.Where(army => !Array.Exists(places, site => site.Position == army.Position))];
        GridPoint[] own = [.. _session.HumanArmies.Select(army => army.Position), .. _session.HumanPlaces.Select(site => site.Position)];
        Army[] rivals = [.. view.State.Armies.Where(army => army.Owner != _session.HumanPlayer && army.Owner != Player.Nobody)
            .OrderBy(army => own.Select(position => view.Map.Grid.Distance(position, army.Position)).DefaultIfEmpty().Min()).Take(MostDangers)];
        foreach (Army army in rivals)
        {
            // Nobody in its way is known to the player, so this is the most that it could do.
            TravelField costs = view.TravelCosts(army, view.FullMovement(army.Squads));
            bool IsInReach(GridPoint at) => view.Map.Grid.AreAdjacent(army.Position, at) || costs.CostOf(at) < Pathfinder.Unreachable;
            string[] targets =
            [
                .. outside.Where(ours => IsInReach(ours.Position)).OrderByDescending(IsOfLord).Select(ours => IsOfLord(ours) ? NameOf(ours) : $"your army ({NameOf(ours)})"),
                .. places.Where(site => IsInReach(site.Position)).Select(site => site.Name),
            ];

            // They may have buildings that give more mana, and that the player has not seen.
            (int now, int then) = (view.StrengthOf(army.Squads), view.StrengthWhenRested(army));
            yield return new TurnRow(
                TurnRowKind.Danger,
                $"Army of {_session.NameOf(army.Owner)} in sight",
                targets.Length == 0 ? "It is too far away to attack you in its next turn."
                    : $"It could attack {EffectText.Listed(targets)} in its next turn." + (then > now ? $" It will have its mana back by then, and a strength of at least {then}." : string.Empty),
                () => _world.Show(army.Position))
            {
                Detail = Against(now),
            };
        }

        foreach (TurnRow warning in Warnings(rivals.Length))
        {
            yield return warning;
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
        Site[] others = [.. view.State.Sites.Where(site => site.Owner != _session.HumanPlayer).Where(site => !view.IsAtPeace(site)).OrderBy(site => view.Map.Grid.Distance(home, site.Position))];
        Site? capital = NextToTake(others);
        HashSet<string> named = capital is null ? [] : [capital.Id];
        if (HowToGoOnWinning(capital, others) is { } victory)
        {
            yield return victory;
        }

        if (FindALordLater() is { } leader)
        {
            yield return leader;
        }

        // With the gold for it, it is among what there is to do in this turn.
        if (WayToGoal() is { Kind: TurnRowKind.Goal } way)
        {
            yield return way;
        }

        Site[] prey = [.. EasyPrey(others, out bool isCertain)];
        Site? village = VillageToTake(others);
        bool isVillageTooStrong = village is not null && _world.ForecastAt(village.Position) is { Outlook: not Outlook.Victory };
        if (isCertain && prey.Length == 0
            && (isVillageTooStrong ? village : Array.Find(others, site => site != capital && _world.DangerAt(site.Position) != Danger.None)) is { } strong)
        {
            named.Add(strong.Id);
            yield return GrowStrongFor(strong, "Your captains know of no place that this army could take at little cost"
                + (isVillageTooStrong ? ". You need a village most, and of those that you know, this one has the weakest defenders." : ", and this is the closest one."));
        }

        foreach ((PlaceKind kind, string take, string? find, string hint) in ((PlaceKind, string, string?, string)[])
        [
            (PlaceKind.Temple, "Free a temple", "Look for a temple", WhoJoinsAtTemples()),

            // Not every world has them, so nobody has to look for one. They have fewer defenders than villages, so they come first.
            (PlaceKind.Hamlet, "Take a hamlet", null, "Hamlets bring gold at once, and more once your settlements have the buildings to make food and other goods of what comes from there."),
            (PlaceKind.Village, "Take a village", "Look for a village", "New followers come to your villages. They become recruits, workers and guards."),
        ])
        {
            if (_session.HumanPlaces.Any(site => view.PlaceOf(site).Kind == kind))
            {
                // A temple alone calls nobody.
                if (kind == PlaceKind.Temple && CallCreatures() is { } building)
                {
                    yield return building;
                }

                continue;
            }

            if ((kind == PlaceKind.Village ? village : Array.Find(others, site => view.PlaceOf(site).Kind == kind)) is { } next)
            {
                if (named.Add(next.Id))
                {
                    yield return kind == PlaceKind.Village && isVillageTooStrong ? GrowStrongFor(next, $"{hint} Of those that you know, this one has the weakest defenders.")
                        : new TurnRow(TurnRowKind.Goal, $"{take}: {next.Name}", $"{hint}\n{Pays(next)}\n{(kind == PlaceKind.Village ? "Of those that you know, this one has the weakest defenders." : "This is the closest one that you know.")} {ExpectedAt(next)}", () => ShowPlace(next));
                }
            }
            else if (find is not null)
            {
                yield return new TurnRow(TurnRowKind.Goal, find, $"{hint}\nYou have not seen one that you could take. A click shows where there is land that you do not know.", () => ShowWhereToLook(home));
            }
        }

        foreach (TurnRow reward in RewardsWaiting())
        {
            yield return reward;
        }

        if (CastleToWin(home) is { } castle)
        {
            yield return castle;
        }

        foreach (Site site in prey.Where(site => !named.Contains(site.Id) && site.Siege?.Player != _session.HumanPlayer).Take(MostPrey))
        {
            bool isShut = view.IsShutTo(_session.HumanPlayer, site);
            yield return new TurnRow(TurnRowKind.Goal, $"{(isShut ? "Worth a siege" : "Easy to take")}: {site.Name}", isShut ? $"{ExpectedAt(site)}\n{CastleText.Siege(view, site)}" : ExpectedAt(site), () => ShowPlace(site));
        }
    }

    /// <summary>The castle at peace whose lord wants the least more, and among those the closest. A click shows the closest place where there is something to do.</summary>
    private TurnRow? CastleToWin(GridPoint home)
    {
        PlayerView view = _session.View;
        (Site Castle, IReadOnlyList<Wish> Wishes)[] castles =
        [
            .. view.State.Sites.Where(view.IsAtPeace).Select(castle => (Castle: castle, Wishes: view.WishesOf(castle, _session.HumanPlayer)))
                .Where(castle => castle.Wishes.Any(wish => !wish.IsDone))
                .OrderBy(castle => castle.Wishes.Count(wish => !wish.IsDone)).ThenBy(castle => view.Map.Grid.Distance(home, castle.Castle.Position)),
        ];
        if (castles.Length == 0)
        {
            return null;
        }

        (Site castle, IReadOnlyList<Wish> wishes) = castles[0];
        Site next = wishes.Where(wish => !wish.IsDone).MinBy(wish => view.Map.Grid.Distance(home, wish.Place.Position))!.Place;
        return new TurnRow(
            TurnRowKind.Goal, $"Win a lord over: {castle.Name}",
            $"The lord of this castle joins you once the land around it is safe. {CastleText.Done(wishes)}\n{CastleText.Left(view, wishes)}\nA click shows the closest place where there is something to do.",
            () => ShowPlace(next));
    }

    /// <summary>A place that is worth taking later, when the army is a match for whoever holds it.</summary>
    /// <param name="why">Why this one.</param>
    private TurnRow GrowStrongFor(Site site, string why) => new(
        TurnRowKind.Goal,
        $"Grow strong for: {site.Name}",
        $"{why} Recruit in your town, and let armies join each other.\n{ExpectedAt(site)}"
            + (_session.View.PlaceOf(site).Kind is PlaceKind.Temple or PlaceKind.Village or PlaceKind.Hamlet ? $"\n{Pays(site)}" : string.Empty),
        () => ShowPlace(site))
    {
        Detail = Against(_session.View.StrengthOf(_session.View.DefendersAt(site.Position))),
    };

    /// <summary>The village that a player without any can take most easily, as far as they know. Null for whoever has one, or knows of none.</summary>
    /// <param name="others">All places of others that the player knows, the closest first.</param>
    private Site? VillageToTake(IEnumerable<Site> others)
    {
        PlayerView view = _session.View;
        return _session.HumanPlaces.Any(site => view.PlaceOf(site).Kind == PlaceKind.Village) ? null
            : others.Where(site => view.PlaceOf(site).Kind == PlaceKind.Village).MinBy(site => view.StrengthOf(view.DefendersAt(site.Position)));
    }

    /// <summary>What a place gives to its owner by itself, and what becomes of the raw goods of a hamlet on top of that.</summary>
    private string Pays(Site site)
    {
        PlaceDef place = _session.View.PlaceOf(site);
        string pays = EffectText.Amounts(place.Income, place.Yields);
        return (pays.Length > 0 ? $"It pays {pays} per turn." : "It pays nothing by itself.")
            + (place.Raw is null ? string.Empty : $" {HamletText.Describe(_session.View, site)}");
    }

    /// <summary>The magical creatures among the people of the player, those who need the lowest building first. They are the only ones who join at a temple.</summary>
    private UnitDef[] Creatures() =>
        [.. _session.Content.RecruitsOf(_session.View.State.Players[_session.HumanPlayer].Faction).Where(unit => !unit.TakesFollower && unit.Building is not null)];

    private string WhoJoinsAtTemples()
    {
        UnitDef[] creatures = Creatures();
        return creatures.Length == 0 ? "Nobody joins you at a temple, because your people have no magical creatures."
            : Array.Exists(creatures, unit => StillToBuild(unit).Count == 0) ? "Magical creatures join you at a Great Temple that you hold."
            : $"Magical creatures join you at a Great Temple that you hold once the {_session.Content.Buildings[creatures[0].Building!].Name} stands in one of your towns.";
    }

    /// <summary>What a creature waits for in the towns of the player: its building and everything that has to stand before it, the first one first.</summary>
    /// <param name="town">Null when it does not matter in which town something stands.</param>
    private IReadOnlyList<BuildingDef> StillToBuild(UnitDef unit, Site? town = null)
    {
        IReadOnlyList<Site> towns = town is not null ? [town] : [.. _session.HumanPlaces];
        return _session.Content.NeededFor(BuildingFor(unit, towns)!, towns.SelectMany(site => site.Buildings));
    }

    /// <summary>The next building on the way to the first magical creatures. Null when some can join already, or when nobody ever will.</summary>
    private TurnRow? CallCreatures()
    {
        PlayerView view = _session.View;
        UnitDef[] creatures = Creatures();
        if (creatures.Length == 0 || Array.Exists(creatures, unit => StillToBuild(unit).Count == 0))
        {
            return null;
        }

        UnitDef first = creatures[0];
        BuildingDef goal = _session.Content.Buildings[first.Building!];
        if (TownFor(first, goal, _session.HumanPlaces) is not { } town)
        {
            return null;
        }

        IReadOnlyList<BuildingDef> way = StillToBuild(first, town);
        BuildingDef next = WayText.Next(view, town, goal);
        if (IsNextForGoal(town, next))
        {
            return null;
        }

        string? left = ConstructionText.LeftOf(view, town, next);
        string district = _session.Content.Districts[goal.District].Name;
        return new TurnRow(
            TurnRowKind.Goal,
            "Call magical creatures",
            $"A temple alone calls nobody. The {_session.Content.TitleOf(first, _session.FactionOf(_session.HumanPlayer))} joins you there once the {goal.Name} stands in a town of yours."
                + (next == goal ? string.Empty : $" The {next.Name} has to stand first.")
                + (left is null ? $" It costs {EffectText.Gold(next.Price)} gold and takes {ConstructionText.Turns(next.Turns)}." : $" It is being built, {left}.") + $"\nA click opens the {district} of {town.Name}.",
            () =>
            {
                OpenPlace(town);
                EnterTown();
                _townScreen.PointAt(next);
            })
        {
            Detail = next == goal ? left is null ? $"Build: {goal.Name}" : $"{goal.Name}: {left}"
                : $"{next.Name}{(left is null ? string.Empty : $" ({left})")}, {(way.Count == 2 ? "then" : "later")} {goal.Name}",
        };
    }

    /// <summary>What a recruit waits for at a place of the player. Few come to a temple, so there is room to say where that has to stand.</summary>
    private string MissingFor(Site place, UnitDef unit)
    {
        // Another town can have it only for creatures, who come to a temple.
        Site[] towns = _session.View.PlaceOf(place).HasGuilds ? [place] : [.. _session.HumanPlaces];
        BuildingDef? building = BuildingFor(unit, towns);
        string district = _session.Content.Districts[building?.District ?? unit.District!].Name;
        bool isAtTemple = _session.View.PlaceOf(place).Kind == PlaceKind.Temple;
        if (building is not null && towns.SelectMany(town => town.UnderWay).Where(work => work.Building == building.Id).MinBy(work => work.Stands) is { } work)
        {
            return $"can join in {ConstructionText.Turns(_session.View.TurnsLeft(work))}{(isAtTemple ? $"\nonce the {building.Name} stands" : string.Empty)}";
        }

        return $"needs {building?.Name ?? $"the {district}"}"
            + (!isAtTemple ? string.Empty : building is null ? "\nin a town of yours" : $"\nin a town of yours ({district})");
    }

    /// <summary>Who comes to a temple, and what the first of them waits for.</summary>
    private string WhoComesHere(Site temple)
    {
        IReadOnlyList<UnitDef> creatures = _session.View.RecruitsAt(temple);
        string[] missing = creatures.Count == 0 || _session.View.RecruitableTroops(temple).Count > 0 || creatures[0].Building is null ? []
            : [.. StillToBuild(creatures[0]).Select(building => $"the {building.Name}")];
        return "Only magical creatures come here." + (missing.Length == 0 ? string.Empty
            : $" The {TitleOf(temple, creatures[0])} comes once {EffectText.Listed(missing)} {(missing.Length == 1 ? "stands" : "stand")} in a town of yours.");
    }

    /// <summary>
    /// The town of a rival that would bring the player closest to victory: of the rival who is closest, the one with the most fame.
    /// A town whose people do not join them does not keep them in the game, and nobody has to beat whoever is out of it already.
    /// Null as long as the player knows of none.
    /// </summary>
    /// <param name="others">All places of others that the player knows, the closest first.</param>
    private Site? NextToTake(IEnumerable<Site> others)
    {
        PlayerView view = _session.View;
        return others.Where(site => site.Owner != Player.Nobody && !view.State.Players[site.Owner].IsDefeated
                && view.PlaceOf(site).Kind == PlaceKind.Town && view.AttitudeAt(site, site.Owner) != Attitude.Hostile)
            .GroupBy(site => site.Owner).FirstOrDefault()?.MaxBy(site => view.PlaceOf(site).Fame);
    }

    /// <summary>The next step on the way to victory: to find a rival, or to take the town that keeps one in the game. Null when nobody has to be beaten.</summary>
    /// <param name="capital">See <see cref="NextToTake"/>.</param>
    /// <param name="others">All places of others that the player knows, the closest first.</param>
    private TurnRow? HowToGoOnWinning(Site? capital, Site[] others)
    {
        PlayerView view = _session.View;
        int[] all = [.. Enumerable.Range(0, view.State.Players.Count).Where(player => player != _session.HumanPlayer)];
        int[] left = [.. all.Where(player => !view.State.Players[player].IsDefeated)];
        if (left.Length == 0)
        {
            return null;
        }

        string howMany = left.Length == 1 ? "1 rival left" : $"{left.Length} rivals left";
        if (capital is not null)
        {
            string where = $"{capital.Name} of {_session.NameOf(capital.Owner)}";
            int theirs = view.StrengthOf(view.DefendersAt(capital.Position));
            return new TurnRow(
                TurnRowKind.Victory,
                $"Win: take {(capital.Name == view.PlaceOf(capital).Name ? "the " : string.Empty)}{where}",
                $"{HowToWin}\n{(view.IsInSight(capital.Position) ? "You see who guards it right now." : $"You saw who guards it on turn {view.SeenOn(capital)}. Others may have come since then.")}",
                () => ShowPlace(capital))
            {
                Detail = all.Length == 1 ? Against(theirs) : $"Strength {theirs}, yours {_world.StrengthOfAttack ?? 0}. {howMany}",
            };
        }

        // Whoever has lost their first town to the player may have nothing left but an army.
        if (view.State.Armies.Where(army => left.Contains(army.Owner) && HoldsFirstTownOf(army.Owner))
            .MinBy(army => view.Map.Grid.Distance(Selected?.Position ?? _session.HumanStart, army.Position)) is { } last)
        {
            string owner = _session.NameOf(last.Owner);
            return new TurnRow(
                TurnRowKind.Victory,
                $"Win: beat the army of {owner}",
                $"{HowToWin}\nTheir first town is yours, so only this army keeps {owner} in the game, or a town that you do not know.",
                () => _world.Show(last.Position))
            {
                Detail = all.Length == 1 ? Against(view.StrengthOf(last.Squads)) : $"Strength {view.StrengthOf(last.Squads)}, yours {_world.StrengthOfAttack ?? 0}. {howMany}",
            };
        }

        // A place of theirs shows roughly where they live, unless the player has taken the town where they began.
        Site? trace = Array.Find(others, site => left.Contains(site.Owner));
        int? rival = trace?.Owner ?? (left.Length == 1 ? left[0] : null);
        string name = rival is { } number ? _session.NameOf(number) : "your rivals";
        (string what, string why) = rival is { } beaten && HoldsFirstTownOf(beaten)
            ? ($"beat the last of {name}", $"Their first town is yours, but {name} still has an army, or a town that you do not know.")
            : trace is null ? ($"find {name}", $"You do not know any place of {name}.")
            : ($"find the town of {name}", $"{trace.Name} belongs to {name}, so their town may be close to it.");
        GridPoint from = trace?.Position ?? Selected?.Position ?? _session.HumanStart;
        return new TurnRow(TurnRowKind.Victory, $"Win: {what}", $"{HowToWin}\n{why} A click shows where there is land that you do not know.", () => ShowWhereToLook(from))
        {
            Detail = all.Length == 1 ? "A click shows where to look" : $"A click shows where to look. {howMany}",
        };
    }

    /// <summary>Whether the player holds the town where somebody began. If it is somebody else's, the player cannot know whose it was.</summary>
    private bool HoldsFirstTownOf(int player) => _session.Map.Starts[player] is { } start
        && _session.HumanPlaces.Any(site => _session.View.PlaceOf(site).Kind == PlaceKind.Town && site.Position == new GridPoint(start.X, start.Y));

    /// <summary>Shows land that the player does not know, and the path to it for an army of theirs.</summary>
    private void ShowWhereToLook(GridPoint from)
    {
        PlayerView view = _session.View;
        Army? army = Selected ?? _session.HumanArmies.MaxBy(army => view.StrengthOf(army.Squads));
        GridPoint? lookout = view.WhereToLook(from);
        if (army is not null && lookout is { } beyond && view.PlanTravel(army, beyond) is null)
        {
            // Somebody holds the only way to it, so the army looks around where it can go.
            lookout = view.WhereToLook(army.Position);
        }

        if (lookout is not { } tile)
        {
            Say("You know all the land that anybody could walk to.");
            return;
        }

        if (army is not null)
        {
            if (Selected != army)
            {
                Select(army);
                RefreshStatus();
            }

            ShowPath(army, tile);
            if (_world.Plan is not null)
            {
                Say("There is land that you do not know. Another right-click on the marked tile sends your army there.");
            }
        }

        _world.Show(tile);
    }

    /// <summary>The strength of somebody against that of the army that would attack.</summary>
    private string Against(int theirs) => _world.StrengthOfAttack is { } ours ? $"Strength {theirs}, your army {ours}" : $"Strength {theirs}, and you have no army";

    /// <summary>What an attack on a place would lead to, as far as the player can know.</summary>
    private string ExpectedAt(Site site) => _world.DangerAt(site.Position) == Danger.None ? "Nobody guards it."
        : _world.StrengthOfAttack is null ? $"{Against(_session.View.StrengthOf(_session.View.DefendersAt(site.Position)))}."
        : $"{ForecastText.Describe(_world.ForecastAt(site.Position))}.";
}
