using Covenant.Content;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Game;

/// <summary>What large creatures do to those who crowd around them.</summary>
internal sealed partial class SmokeTest
{
    /// <summary>
    /// Three squads surround a giant. One swing of it hits several of them, who fly from it, and once it has had enough of them it
    /// leans into the crowd and runs through it.
    /// </summary>
    private async Task SurroundAGiant()
    {
        GameSession session = await WalkIntoBattle("giant-world");
        ReadAboutABreath(session.Content);
        CampaignState state = session.Truth.State;
        List<Squad> army = session.HumanArmies.Single().Squads;
        List<Squad> guards = session.Truth.SiteAt(state.Pending!.Target)!.Guards;

        // A people that a pack brings can be large themselves. Then a young giant falls before they hem it in.
        int level = state.Players[session.HumanPlayer].Faction.LeadingRace == "base:human" ? 1 : 4;
        Arrange(session, () =>
        {
            army.RemoveRange(1, army.Count - 1);
            army.AddRange(Enumerable.Range(0, 3).Select(_ => Squad.Fresh(session.Content, state.TakeId(), "base:light-infantry", level: 1)));
            guards.Clear();
            guards.Add(Squad.Fresh(session.Content, state.TakeId(), "base:giant", level));
        });
        await Choose("Fight");
        await Choose("Automatic");
        BattleView view = main.CurrentBattle!;
        Battle battle = view.Battle;
        BattleFigure giant = battle.Squads.Single(squad => squad.Side != view.Side).Figures[0];
        await RunUntil(view, () => battle.IsOver || Around() >= 5);
        Check(!battle.IsOver, "three squads get to the giant");
        double before = Settings.BattleSpeed;
        Settings.BattleSpeed = 0.5;

        // The swing takes only a moment, so the test looks at every picture of it.
        await RunUntil(view, () => battle.IsOver || (Around() >= 5 && giant is { Victim: >= 0, Cooldown: < 150, Crash.Left: 0 }));
        await Photograph("giant-before-the-swing");
        int[] health = [.. battle.Figures.Select(figure => figure.Health)];
        await RunUntil(view, () => battle.IsOver || Hurt() >= 3);
        (int hurt, int swung) = (Hurt(), battle.Tick);
        Check(hurt >= 3, $"one swing of a giant hits several at once, and this one {hurt}");
        await RunUntil(view, () => battle.IsOver || battle.Tick >= swung + 3);
        await Photograph("giant-swing");
        await RunUntil(view, () => battle.IsOver || battle.Tick >= swung + 14);
        await Photograph("giant-after-the-swing");
        await RunUntil(view, () => battle.IsOver || giant.Crash is { IsLeaning: true, LeanMs: < 150 });
        Check(!battle.IsOver && giant.Crash is { Left: > 0 }, "a giant who is hemmed in breaks out");
        await Photograph("giant-leans-into-it");
        int left = giant.Crash!.Left;
        await RunUntil(view, () => battle.IsOver || giant.Crash.Left < left * 3 / 10);
        await Photograph("giant-crashes-through");
        Settings.BattleSpeed = before;
        await RunUntil(view, () => battle.IsOver);
        await WaitUntil(() => main.CurrentBattle is null);
        await Choose("Continue");

        int Around()
        {
            UnitDef unit = battle.SquadOf(giant.Id).Unit;
            return battle.Squads.Where(squad => squad.Side == view.Side).Sum(squad => squad.Figures.Count(figure =>
            {
                long reach = unit.Radius + squad.Unit.Radius + squad.Unit.Melee.Reach;
                return figure.IsAlive && figure.Position.SquaredDistanceTo(giant.Position) <= reach * reach;
            }));
        }

        int Hurt() => battle.Figures.Count(figure => battle.SquadOf(figure.Id).Side == view.Side && (figure.IsInterrupted || !figure.IsAlive) && figure.Health < health[figure.Id]);
    }

    /// <summary>Nobody in the open set breathes on others or has more than one blow, so here a giant does.</summary>
    private static void ReadAboutABreath(GameContent content)
    {
        UnitDef giant = content.Units["base:giant"];
        UnitDef steaming = giant with
        {
            WorstStagger = Stagger.Heavy,
            Melee = giant.Melee with { Blows = [new BlowDef("right-foot"), new BlowDef("bite", Sweeps: false)] },
            Breath = new BreathDef("Hot steam", "base:fire", Damage: 800, Range: 4500, Width: 1500, WindUpMs: 600, LastsMs: 1200, PauseMs: 40_000, Enemies: 3),
        };
        string[] usual = EffectText.Describe(content, giant, level: 1, default).Split('\n');
        string[] more = [.. EffectText.Describe(content, steaming, level: 1, default).Split('\n').Except(usual)];
        string[] expected =
        [
            "Giant: hot steam, hits several, breaks out",
            "Strike in turn: right foot, bite",
            "Hot steam when 3 enemies stand in front, at most every 40 s: 800 damage to everyone in a strip 4.5 tiles long and 1.5 wide, friends too",
            "To avoid it: spread out, step aside in the 0.6 s before it, or stay behind rocks. A very heavy blow stops it. A ward and resistance to Fire help, armour does not",
            "Nothing throws them back or down",
        ];
        Check(more.SequenceEqual(expected), $"a card tells about a breath and about blows in turn, not \"{string.Join('\n', more)}\"");
    }
}
