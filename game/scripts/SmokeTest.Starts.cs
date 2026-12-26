using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>Where both armies stand when a battle begins, and how much of them one sees.</summary>
internal sealed partial class SmokeTest
{
    /// <summary>
    /// Whoever plays starts at the lower end of the field: at the lowest corner when the enemy was straight above or below them on
    /// the map, and otherwise along the lower side that is farther from the enemy.
    /// </summary>
    private async Task StartAtTheLowerEnd()
    {
        CheckEveryTurn();

        // An army before the temple would hide it from the mouse, so none of them comes from there. One behind it hides its roof.
        await AttackFrom("start-enemy-right", new GridPoint(1, -1), squads: 8);
        await AttackFrom("start-enemy-left", new GridPoint(-1, 1), squads: 8);
        await AttackFrom("start-enemy-straight-ahead", new GridPoint(1, 1), squads: 8);
        await AttackFrom("start-two-squads", new GridPoint(0, 1), squads: 2);
        await MeetInTheOpen("start-forty-squads", new GridPoint(1, -1), squads: 40);
        await MeetInTheOpen("start-forty-squads-straight-ahead", new GridPoint(1, 1), squads: 40);
        await DefendTheCapital();
    }

    /// <summary>What the player sees and clicks on is what the battle means, however the field is turned.</summary>
    private static void CheckEveryTurn()
    {
        foreach ((FieldLayout layout, int side, bool isRight) in ((FieldLayout, int, bool)[])
            [(FieldLayout.Sides, 0, false), (FieldLayout.Sides, 0, true), (FieldLayout.Sides, 1, false), (FieldLayout.Sides, 1, true), (FieldLayout.Corners, 0, true), (FieldLayout.Corners, 1, false)])
        {
            Arena arena = new(23, layout == FieldLayout.Corners ? 23 : 13, layout: layout);
            FieldTurn turn = new(arena, side, isRight);
            string name = $"{layout}, {side}, {isRight}";
            foreach (BattlePoint point in (BattlePoint[])[new(1, 2), new(3700, 11_250), new(22_999, 40)])
            {
                Vector2 tile = turn.TileOf(point);
                Check(new Rect2(Vector2.Zero, turn.Size).HasPoint(tile) && turn.PointAt(tile) == point, $"what is shown at {tile} is {point}, not {turn.PointAt(tile)}, {name}");
            }

            (Vector2 ours, Vector2 theirs) = (MiddleOfEdge(side), MiddleOfEdge(1 - side));
            Check(ours.Y > theirs.Y, $"the own edge is the lower one, {name}");
            Check(layout == FieldLayout.Corners ? Mathf.IsEqualApprox(ours.X, theirs.X, 0.01f) : theirs.X > ours.X == isRight, $"the enemy is where the map showed them, {name}");
            foreach (int one in (int[])[Battle.Attacker, Battle.Defender])
            {
                Vector2 end = MiddleOfEdge(one) - Ground.ToView(turn.Size.X / 2, turn.Size.Y / 2);
                Vector2 way = Ground.ToView(turn.EndOf(one).X, turn.EndOf(one).Y);
                Check(end.Normalized().Dot(way.Normalized()) > 0.99f, $"side {one} comes from {turn.EndOf(one)}, {name}");
            }

            Vector2 MiddleOfEdge(int one)
            {
                Vector2[] cells = [.. arena.EdgeOf(one).Select(cell => turn.TileOf(BattlePoint.CentreOf(cell)))];
                Vector2 middle = cells.Aggregate((sum, cell) => sum + cell) / cells.Length;
                return Ground.ToView(middle.X, middle.Y);
            }
        }
    }

    /// <summary>Attacks a temple on the map from one of its sides.</summary>
    /// <param name="way">From the army to the temple.</param>
    /// <param name="squads">On either side.</param>
    private async Task AttackFrom(string picture, GridPoint way, int squads)
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        Campaign campaign = session.Truth;
        Army army = session.HumanArmies.Single();
        GridPoint back = new(-way.X, -way.Y);
        Site temple = campaign.State.Sites.Where(site => site.Owner == Player.Nobody && campaign.PlaceOf(site).Kind == PlaceKind.Temple && campaign.Map.CanStep(site.Position, back))
            .MinBy(site => campaign.Map.Grid.Distance(site.Position, army.Position))!;
        Arrange(session, () =>
        {
            army.Position = campaign.Map.Grid.Offset(temple.Position, back);
            Gather(session, army.Squads, squads);
            Gather(session, temple.Guards, squads);
        });
        await ClickOn(temple.Position, above: 4, MouseButton.Right);
        await ClickOn(temple.Position, above: 4, MouseButton.Right);
        Check(campaign.State.Pending?.Target == temple.Position, $"the army at {army.Position} attacks {temple.Name} at {temple.Position}, not \"{main.Message}\"");
        await WaitUntil(() => !main.IsArriving && main.Dialog.Visible);
        await Choose("Fight");
        await LookAtTheStart(picture, Battle.Attacker, way);
        await PointAtTheField();
    }

    /// <summary>Attacks an army that stands where everybody can fight at once.</summary>
    /// <param name="way">From one army to the other.</param>
    /// <param name="squads">On either side.</param>
    private async Task MeetInTheOpen(string picture, GridPoint way, int squads)
    {
        await AttackAnArmy(way, squads);
        await Choose("Fight");
        await LookAtTheStart(picture, Battle.Attacker, way);
        Check(main.CurrentBattle!.Battle.Squads.Count == 2 * squads && !main.Reserves.Ours.Visible, "in the open everybody fights at once");
    }

    /// <summary>The window before a battle in the open is there afterwards.</summary>
    private async Task AttackAnArmy(GridPoint way, int squads)
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        Campaign campaign = session.Truth;
        Army army = session.HumanArmies.Single();
        Army rival = RivalOf(session);
        Arrange(session, () =>
        {
            army.Position = campaign.Map.Grid.TilesWithin(army.Position, 12 * Torus.StraightStep).OrderBy(tile => campaign.Map.Grid.Distance(tile, army.Position))
                .First(tile => IsOpen(tile) && campaign.Map.CanStep(tile, way) && IsOpen(campaign.Map.Grid.Offset(tile, way)));
            rival.Position = campaign.Map.Grid.Offset(army.Position, way);
            Gather(session, army.Squads, squads);
            Gather(session, rival.Squads, squads);
        });
        await SendToArmy(rival.Position);
        Check(campaign.State.Pending?.Target == rival.Position, $"the army at {army.Position} attacks the one at {rival.Position}, not \"{main.Message}\"");
        await WaitUntil(() => !main.IsArriving && main.Dialog.Visible);

        bool IsOpen(GridPoint tile) => campaign.Map.TerrainAt(tile).IsPassable && campaign.SiteAt(tile) is null;
    }

    /// <summary>Whoever is attacked in a place stands at the lower end too, and the place is beside the field and hides nobody.</summary>
    private async Task DefendTheCapital()
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        Campaign campaign = session.Truth;
        Site capital = session.HumanPlaces.Single();
        Army army = session.HumanArmies.Single();
        Army rival = RivalOf(session);
        Arrange(session, () =>
        {
            army.Position = capital.Position;
            rival.Position = StepsFrom(campaign, capital.Position).First();
            while (rival.Squads.Count < session.Content.Rules.Opponent.FullArmy)
            {
                rival.Squads.Add(Squad.Fresh(session.Content, campaign.State.TakeId(), "base:heavy-cavalry", level: 5));
            }
        });
        GridPoint way = campaign.Map.Grid.Delta(capital.Position, rival.Position);
        await Press(Key.Enter);
        await WaitUntil(() => main.Dialog.Visible);
        await Choose("Fight");
        await LookAtTheStart("start-defence", Battle.Defender, way);
        await PointAtTheField();
    }

    /// <param name="way">To the enemy, on the map.</param>
    private async Task LookAtTheStart(string picture, int side, GridPoint way)
    {
        BattleView view = main.CurrentBattle!;
        Check(view.Side == side, $"the player is on side {side}");
        await NextFrames();
        await Photograph(picture);
        (Vector2 ours, Vector2 theirs) = (MiddleOf(side), MiddleOf(1 - side));
        Check(ours.Y > theirs.Y, $"the player starts at the lower end, at {ours}, and the enemy at {theirs}");
        Check(way.X == way.Y ? Math.Abs(ours.X - theirs.X) < 0.1f * Math.Abs(ours.Y - theirs.Y) : theirs.X > ours.X == way.X > way.Y, $"the enemy at {theirs} is on the same side of the player at {ours} as on the map");
        Check(view.Battle.Figures.All(figure => view.FreeArea().HasPoint(view.ToScreen(figure.Position))), "whoever begins a battle sees everybody");

        Vector2 MiddleOf(int side)
        {
            Vector2[] places = [.. view.Battle.Squads.Where(squad => squad.Side == side).Select(squad => view.ToScreen(squad.Centre))];
            return places.Aggregate((sum, place) => sum + place) / places.Length;
        }
    }

    /// <summary>Boxes and orders mean what the player points at, however the field is turned.</summary>
    private async Task PointAtTheField()
    {
        BattleView view = main.CurrentBattle!;
        BattleSquad[] ours = [.. view.Battle.Squads.Where(squad => squad.Side == view.Side)];
        BattleSquad enemy = view.Battle.Squads.Last(squad => squad.Side != view.Side);

        // A box over the left part of the field, from the top to the bottom.
        Rect2 inside = view.FreeArea().Grow(-5);
        Vector2 corner = new(ours.Average(squad => view.ToScreen(squad.Centre).X), inside.End.Y);
        await Click(inside.Position, release: false);
        await MoveMouse(corner, corner - inside.Position, MouseButtonMask.Left);
        main.GetTree().Root.Push(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = corner, GlobalPosition = corner }, inLocalCoords: true);
        await NextFrames();
        int[] inTheBox = [.. ours.Where(squad => squad.Figures.Any(figure => view.ToScreen(figure.Position).X < corner.X)).Select(squad => squad.Index)];
        Check(view.SelectedSquads.Order().SequenceEqual(inTheBox) && inTheBox.Length < ours.Length,
            $"a box selects {string.Join(", ", inTheBox)}, who stand in it, not {string.Join(", ", view.SelectedSquads)}");

        await Click(SpotOn(view, ours[^1]));
        Check(view.SelectedSquads.Single() == ours[^1].Index, "a click selects the squad under the mouse");
        Vector2 spot = EmptiestSpot(view);
        await Click(spot, MouseButton.Right, withCtrl: true);
        Check(ours[^1].Order.Kind == OrderKind.Move && view.ToScreen(ours[^1].Order.Destination).DistanceTo(spot) < 2, $"it walks to {spot}, not to {view.ToScreen(ours[^1].Order.Destination)}");
        await Click(SpotOn(view, enemy), MouseButton.Right);
        Check(ours[^1].Order == SquadOrder.AttackSquad(enemy.Index), $"and attacks the enemy who is clicked on, not {ours[^1].Order}");
    }

    /// <summary>Makes an army or its enemies as large as this. Whoever leads it stays.</summary>
    private static void Gather(GameSession session, List<Squad> squads, int wanted, int? level = null)
    {
        string[] units = ["base:light-infantry", "base:archer", "base:light-cavalry", "base:bandit"];
        string[] known = [.. units.Where(session.Content.Units.ContainsKey)];
        squads.RemoveRange(Math.Min(wanted, squads.Count), Math.Max(0, squads.Count - wanted));
        while (squads.Count < wanted)
        {
            squads.Add(Squad.Fresh(session.Content, session.Truth.State.TakeId(), known[squads.Count % known.Length], level: level ?? (1 + (squads.Count % 3))));
        }
    }
}
