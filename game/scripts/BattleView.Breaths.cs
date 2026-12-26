using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <content>Creatures that breathe at everybody in front of them: where it burns, and what it has done, in words.</content>
public partial class BattleView
{
    /// <summary>How far the places are from each other on which a breath is drawn, in tiles, unless there would be too many of them.</summary>
    private const float BetweenPlaces = 0.75f;
    private const int MostPlaces = 24;

    /// <summary>Breaths that hurt somebody at the moment.</summary>
    private readonly List<Burning> _burning = [];

    /// <summary>Whether somebody draws breath or breathes. When the battle is over no time passes any more, and nobody is hurt.</summary>
    private bool Breathes(BattleFigure figure) => Battle.IsBreathing(figure) && !figure.IsInterrupted && !Battle.IsOver;

    /// <summary>
    /// What is seen of a breath in this moment. It is drawn only where it hurts somebody who stands there, so not behind rocks either.
    /// </summary>
    private SpellPainter.Breathing BreathOf(BattleActor actor)
    {
        BattleFigure figure = actor.Figure;
        BreathDef def = actor.Squad.Unit.Breath!;
        BattleBreath breath = figure.Breath!;
        (Vector2[] places, float apart) = breath.IsDrawing ? ([], BetweenPlaces) : PlacesOf(figure, actor.Squad.Unit.Radius, def);

        // Between two ticks some time has passed already.
        float since = (float)Math.Clamp(_pendingTicks, 0, 1) * Battle.TickMs;
        float drawn = breath.IsDrawing ? Math.Min(1 - ((breath.WindUpMs - since) / def.WindUpMs), 0.99f) : 1;
        float passed = breath.IsDrawing ? 0 : Math.Min(def.LastsMs - breath.LastsMs + since, def.LastsMs) / 1000f;

        // Pictures say where the mouth is only while they are shown, and not all of them do.
        Vector2 mouth = actor.Sprite is { Shown: not null, Mouth: { } shown } ? Ground.ToView(actor.At.X, actor.At.Y) + shown : Ground.ToView(_model.MouthOf(actor.Look, actor.Pose, actor.At));
        return new SpellPainter.Breathing(Session.Content.Elements[def.Element], mouth, places, apart, figure.Id * 31, drawn, passed, def.LastsMs / 1000f);
    }

    /// <summary>Points on the ground all over the strip in front of a creature, without those that its breath does not reach.</summary>
    private (Vector2[] Places, float Apart) PlacesOf(BattleFigure figure, int radius, BreathDef def)
    {
        Vector2 from = _turn.TileOf(figure.Position);
        Vector2 ahead = _turn.WayOf(figure.Heading).Normalized();
        (float own, float range, float width) = ((float)radius / BattlePoint.Tile, (float)def.Range / BattlePoint.Tile, (float)def.Width / BattlePoint.Tile);
        float apart = BetweenPlaces;
        while (Along() * Across() > MostPlaces)
        {
            apart += 0.05f;
        }

        List<Vector2> places = [];
        for (int number = 0; number < Along() * Across(); number++)
        {
            Vector2 place = from + (ahead * (own + (range * ((number / Across()) + 0.5f) / Along()))) + (ahead.Orthogonal() * width * ((((number % Across()) + 0.5f) / Across()) - 0.5f));
            if (Battle.IsInBreath(figure, _turn.PointAt(place), radius: 0))
            {
                places.Add(place);
            }
        }

        return ([.. places], apart);

        int Along() => Math.Max(1, Mathf.CeilToInt(range / apart));

        int Across() => Math.Max(1, Mathf.CeilToInt(width / apart));
    }

    /// <summary>Remembers whom every breath hurts, and says it when it is over, like after a spell.</summary>
    /// <param name="events">Everything that has just happened.</param>
    private void FollowBreaths(IReadOnlyList<BattleEvent> events)
    {
        foreach ((int number, BattleEvent happened) in events.Index())
        {
            if (happened is BreathBegun begun)
            {
                _burning.Add(new Burning(_actors[begun.Figure], []));
                Sound(SoundCue.Spell, begun.Figure);
            }
            else if (happened is FigureHit { Kind: HitKind.Breath } hit)
            {
                // Whoever falls does so right after the hit.
                bool falls = number + 1 < events.Count && events[number + 1] is FigureDied died && died.Figure == hit.Figure;
                _burning.Find(one => one.By.Figure.Id == hit.ByFigure).Hurt?.Add((_actors[hit.Figure].Squad, falls));
            }
        }

        foreach (Burning over in _burning.Where(one => !Breathes(one.By.Figure)))
        {
            TellWhomItBurnt(over.By, over.Hurt);
        }

        _burning.RemoveAll(one => !Breathes(one.By.Figure));
    }

    /// <summary>
    /// Says above those of whom it has hurt the most what a breath has done. If nobody is left of anybody whom it has hurt, it stands
    /// above the creature, because where they stood it says that they are dead.
    /// </summary>
    private void TellWhomItBurnt(BattleActor by, List<(BattleSquad Squad, bool Falls)> hurt)
    {
        BattleSquad where = hurt.GroupBy(one => one.Squad).Where(squad => squad.Key.IsActive).OrderByDescending(squad => squad.Count()).ThenBy(squad => squad.Key.Index)
            .Select(squad => squad.Key).FirstOrDefault(by.Squad);
        if (!where.IsActive)
        {
            return;
        }

        BreathDef def = by.Squad.Unit.Breath!;
        int fallen = hurt.Count(one => one.Falls);
        string text = EffectText.Burnt(def, fallen, hurt.Count - fallen, friends: hurt.Count(one => one.Squad.Side == by.Squad.Side), isOurs: by.Squad.Side == Side);
        _effects.Tell(where, _turn.TileOf(where.Centre), text, SpellPainter.GlowOf(Session.Content.Elements[def.Element]).Lightened(0.35f));
    }

    /// <summary>A breath that is not over yet, and everybody whom it has hurt so far.</summary>
    /// <param name="Falls">Whether that was the end of them.</param>
    private readonly record struct Burning(BattleActor By, List<(BattleSquad Squad, bool Falls)> Hurt);
}
