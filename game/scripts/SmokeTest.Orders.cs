using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>Leading a battle by hand: what a click on the ground means, whom squads fight first, and champions who cast alone.</summary>
internal sealed partial class SmokeTest
{
    private async Task LeadByHand()
    {
        GameSession session = await WalkIntoBattle("by-hand-world");
        CampaignState state = session.Truth.State;
        List<Squad> army = session.HumanArmies.Single().Squads;
        List<Squad> guards = session.Truth.SiteAt(state.Pending!.Target)!.Guards;
        Arrange(session, () =>
        {
            // Nobody on this side shoots, so nobody comes to meet them. Rangers cost enough for a spell to be worth its mana.
            army.RemoveRange(1, army.Count - 1);
            Add(army, level: 3, "base:mage", "base:light-infantry", "base:light-cavalry", "base:light-infantry", "base:light-infantry");
            guards.Clear();
            Add(guards, level: 1, "base:light-infantry", "base:ranger", "base:light-infantry", "base:light-infantry", "base:archer");
        });
        await Choose("Fight");
        BattleView view = main.CurrentBattle!;
        BattleSquad[] ours = [.. view.Battle.Squads.Where(squad => squad.Side == view.Side)];
        BattleSquad[] theirs = [.. view.Battle.Squads.Where(squad => squad.Side != view.Side)];
        await Press(Key.A);
        BattleSquad[] casters = [.. ours.Where(squad => squad.Spells.Count > 0)];
        await SwitchCasting(view, [.. ours.Where(squad => squad.Spells.Count + squad.Abilities.Count > 0)]);
        await LetThemCome(view, ours, theirs);
        await ChooseTheWay(view, ours);

        // On the way their champions cast without a word from the player, and go on with them. At full speed such a moment is over
        // before a slow computer has stopped the battle.
        await RunUntil(view, () => Array.Exists(casters, squad => theirs.Any(enemy => enemy.IsActive && FixedDistance(squad, enemy) < 13 * BattlePoint.Tile)));
        Settings.BattleSpeed = 1;
        await RunUntil(view, () => FindCasting() is not null || view.Battle.IsOver);
        Check(FindCasting() is { Told.Kind: OrderKind.Advance }, $"a champion chooses a spell on an advance, and has not forgotten the advance, not {string.Join(", ", casters.Select(squad => $"{squad.Order.Kind} instead of {squad.Told.Kind} with {squad.Mana} mana"))}");
        await Photograph("casts-alone");
        await RunUntil(view, () => Array.Exists(ours, squad => squad.Order.Kind == OrderKind.Advance && Fights(squad)) || view.Battle.IsOver);
        BattleSquad first = ours.First(squad => squad.Order.Kind == OrderKind.Advance && Fights(squad));
        Check(view.Lit.Contains(view.Battle.Squads[first.Quarry]), "whom they fight on an advance is marked");
        await RunUntil(view, () => ours.Count(squad => squad.IsActive && squad.Figures.Any(figure => figure.IsAlive && figure.Victim >= 0)) >= 2 || view.Battle.IsOver);
        await Photograph("advance-fights");

        // Everybody is sent to the one who is farthest away, and nobody runs past those who strike at them.
        await Press(Key.A);
        BattleSquad target = theirs.Where(squad => squad.IsActive).MaxBy(squad => ours.Where(own => own.IsActive).Sum(own => FixedDistance(own, squad)))!;
        await Click(SpotOn(view, target), MouseButton.Right);
        Check(ours.Where(squad => squad.IsActive).All(squad => squad.Order == SquadOrder.AttackSquad(target.Index)), "a right-click on an enemy sends the whole army there");
        await RunUntil(view, () => FindBusy() is not null || !target.IsActive || view.Battle.IsOver);
        Check(FindBusy() is { } busy && view.Lit.Contains(view.Battle.Squads[busy.Quarry]) && view.Lit.Contains(target), $"whoever is struck on the way fights that one first, and both are marked, not {string.Join(", ", view.Lit.Select(squad => squad.Unit.Name))} on the way to {target.Unit.Name} in tick {view.Battle.Tick}, {string.Join(", ", ours.Select(squad => $"{squad.Order.Kind} {squad.Order.TargetSquad} against {squad.Quarry}"))}");
        await Photograph("first-the-closest");
        Settings.BattleSpeed = Settings.FastestSpeed;
        await Choose("Automatic");
        await RunUntil(view, () => view.Battle.IsOver);
        await WaitUntil(() => main.CurrentBattle is null);
        await Choose("Continue");

        BattleSquad? FindBusy() => Array.Find(ours, squad => squad.Order == SquadOrder.AttackSquad(target.Index) && squad.Quarry != target.Index && Fights(squad));

        // Whoever has just killed the last one of a squad looks for somebody else only in the next tick.
        bool Fights(BattleSquad squad) => squad is { IsActive: true, Quarry: >= 0 } && view.Battle.Squads[squad.Quarry].IsActive;

        BattleSquad? FindCasting() => Array.Find(casters, squad => squad is { IsActive: true, IsOwnChoice: true, CastingMs: > 0 });

        static long FixedDistance(BattleSquad one, BattleSquad other) => (long)Math.Sqrt(one.Centre.SquaredDistanceTo(other.Centre));

        void Add(List<Squad> squads, int level, params string[] units) =>
            squads.AddRange(units.Where(session.Content.Units.ContainsKey).Select(unit => Squad.Fresh(session.Content, state.TakeId(), unit, level)));
    }

    /// <summary>The switch beside the spells works with its key and with a click, also while the battle is paused, and says what it does.</summary>
    private async Task SwitchCasting(BattleView view, BattleSquad[] champions)
    {
        ActionButton alone = ActionNamed(ActionBar.ActAlone) ?? throw new InvalidOperationException("Expected a switch for champions.");
        Check(champions.Length == 2 && alone.IsOn && Says("The selected champions act alone"), $"champions act alone from the start, and the switch says so, not \"{alone.TooltipText}\"");
        await Press(Key.C);
        Check(!alone.IsOn && Says("The selected champions only use spells and abilities when you tell them to.") && !Settings.ChampionsActAlone && Array.TrueForAll(champions, squad => !squad.CastsAlone), $"C turns it off for all of them, not \"{alone.TooltipText}\"");
        await RestMouseOn(alone);
        await Photograph("cast-alone-off");
        await Click(SpotOn(view, champions[1]));
        await Click(alone.GetGlobalRect().GetCenter());
        Check(alone.IsOn && Says("This champion acts alone") && !champions[0].CastsAlone && champions[1].CastsAlone, $"a click turns it on for the one who is selected, not \"{alone.TooltipText}\"");
        await Press(Key.A);
        Check(!alone.IsOn && Says("Some of the selected champions act alone"), $"some do and some do not, not \"{alone.TooltipText}\"");
        await Press(Key.C);
        Check(alone.IsOn && Settings.ChampionsActAlone && Array.TrueForAll(champions, squad => squad.CastsAlone), "and then the key turns it on for everybody");
        await Photograph("cast-alone");

        bool Says(string words) => alone.TooltipText.StartsWith($"(C) {ActionBar.ActAlone}\n{words}", StringComparison.Ordinal);
    }

    /// <summary>Whoever defends a place and shoots more lets the others come.</summary>
    private async Task LetThemCome(BattleView view, BattleSquad[] ours, BattleSquad[] theirs)
    {
        await Press(Key.H);
        BattlePoint[] places = [.. theirs.Select(squad => squad.Centre)];
        await RunUntil(view, () => view.Battle.Tick >= 4 * Battle.TicksPerSecond);
        Check(Array.TrueForAll(ours, squad => squad.Order == SquadOrder.Hold), $"nobody leaves their place for a spell, not {string.Join(", ", ours.Select(squad => squad.Order.Kind))}");
        Check(theirs.Select(squad => squad.Centre).SequenceEqual(places), $"defenders stay together where they are while nobody comes, not {string.Join(", ", theirs.Select(squad => squad.Order.Kind))}");
        await Photograph("defenders-wait");
    }

    /// <summary>The sign beside the mouse says before the click what it will mean, and Ctrl changes that.</summary>
    private async Task ChooseTheWay(BattleView view, BattleSquad[] ours)
    {
        // The line that says that the battle is paused lies over the field, and a right-click beside it is an order like any other.
        Vector2 top = view.FreeArea().Position + new Vector2(12, 6);
        await MoveMouse(top, Vector2.One, 0);
        OrderKind? shown = view.Offer;
        await Click(top, MouseButton.Right);
        Check(shown is not null && Array.TrueForAll(ours, squad => squad.Order.Kind == shown), $"at the upper edge of the field the sign says what a right-click means too, not \"{shown}\" for {ours[0].Order.Kind}");

        (Vector2 ahead, Vector2 back) = (SpotFor(isTowards: true), SpotFor(isTowards: false));
        await MoveMouse(back, Vector2.One, 0);
        Check(view.Offer == OrderKind.Move, $"away from everybody the sign beside the mouse says that they walk, not {view.Offer}");
        await Click(back, MouseButton.Right);
        Check(Array.TrueForAll(ours, squad => squad.Order.Kind == OrderKind.Move), "and a right-click there tells them to walk");
        await MoveMouse(ahead, Vector2.One, 0);
        Check(view.Offer == OrderKind.Advance, $"towards an enemy it says that they advance, not {view.Offer}");
        await Hold(Key.Ctrl, isDown: true);
        Check(view.Offer == OrderKind.Move, $"with Ctrl it says that they walk, not {view.Offer}");
        await Click(ahead, MouseButton.Right, withCtrl: true);
        Check(Array.TrueForAll(ours, squad => squad.Order.Kind == OrderKind.Move), "and with Ctrl they do");
        await Photograph("walk");
        await Hold(Key.Ctrl, isDown: false);
        await Click(ahead, MouseButton.Right);
        Check(Array.TrueForAll(ours, squad => squad.Order.Kind == OrderKind.Advance && squad.Pace == ours.Min(other => other.Speed)), "without it they advance, all as fast as the slowest");
        await Photograph("advance");

        // Where nobody stands close by.
        Vector2 SpotFor(bool isTowards)
        {
            Arena arena = view.Battle.Arena;
            Rect2 inside = view.FreeArea().Grow(-30);
            return view.ToScreen(Enumerable.Range(0, arena.Width * arena.Height).Select(index => BattlePoint.CentreOf(arena.CellAt(index)))
                .Where(point => inside.HasPoint(view.ToScreen(point)) && GroupOrder.IsTowardsEnemy(view.Battle, ours, point) == isTowards)
                .Where(point => view.Battle.Figures.All(figure => figure.Position.SquaredDistanceTo(point) > 9L * BattlePoint.Tile * BattlePoint.Tile))
                .MinBy(point => view.Battle.Squads.Where(squad => squad.Side != view.Side).Min(squad => squad.Centre.SquaredDistanceTo(point)) * (isTowards ? 1 : -1)));
        }
    }

    /// <summary>Defenders let others come. Whoever attacks and then only waits reads what comes of that, before the end and after it.</summary>
    private async Task WaitForNobody()
    {
        GameSession session = await WalkIntoBattle("waiting-world");
        CampaignState state = session.Truth.State;
        List<Squad> guards = session.Truth.SiteAt(state.Pending!.Target)!.Guards;
        Arrange(session, () =>
        {
            // Nobody shoots, so nobody has a reason to leave their place.
            session.HumanArmies.Single().Squads.RemoveAll(squad => session.Content.Units[squad.Unit].Ranged is not null);
            guards.Clear();
            guards.Add(Squad.Fresh(session.Content, state.TakeId(), "base:light-infantry", level: 1));
        });
        int before = session.HumanArmies.Single().Squads.Count;
        await Choose("Fight");
        BattleView view = main.CurrentBattle!;
        await Press(Key.H);
        await Press(Key.Space);
        await WaitUntil(() => view.Battle.QuietTicks > Battle.StalemateTicks / 3);
        Check(view.Notice is null && !view.IsPaused, $"nobody is hurried while there is time, not \"{view.Notice}\"");
        await WaitUntil(() => view.Notice is not null || view.Battle.IsOver);
        Check(view.Notice == "Nobody fights. Attack, or you withdraw soon.", $"whoever only waits is warned, not \"{view.Notice}\"");
        Settings.BattleSpeed = 1;
        await Photograph("nobody-fights");
        Settings.BattleSpeed = Settings.FastestSpeed;
        await WaitUntil(() => main.CurrentBattle is null);
        Check(SaidInDialog("Nobody was hurt for a minute, so your army withdrew. It can go on in the next turn."), $"the window says why nobody has won, not \"{string.Join(" | ", WordsInDialog())}\"");
        await Photograph("no-decision");
        await Choose("Continue");
        Check(session.HumanArmies.Single().Squads.Count == before && guards.Count == 1, "and nobody is lost");
    }

    private async Task Hold(Key key, bool isDown)
    {
        main.GetTree().Root.Push(new InputEventKey { Keycode = key, PhysicalKeycode = key, CtrlPressed = isDown && key == Key.Ctrl, Pressed = isDown });
        await NextFrames();
    }
}
