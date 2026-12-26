using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <content>What the field says of those who have gone down: who is dead, and who only lives if their side wins.</content>
public partial class BattleView
{
    /// <summary>How long the line at the top speaks of a champion who has gone down, in seconds of the player. While the battle is paused it stays.</summary>
    private const float FateSeconds = 5;
    private const int FateSize = 13;

    /// <summary>The colours of somebody who is nearly dead, and of somebody who is hurt.</summary>
    private static readonly Color DeadColor = SquadCard.ColorOf(0).Lightened(0.35f);
    private static readonly Color InjuredColor = SquadCard.ColorOf(0.5f).Lightened(0.35f);

    /// <summary>Every squad that has gone down, and where the last of it did, in tiles.</summary>
    private readonly List<(BattleSquad Squad, Vector2 At)> _down = [];

    /// <summary>What the line at the top still has to say of champions, the oldest first.</summary>
    private readonly Queue<string> _fates = [];
    private float _sinceFate;

    /// <summary>Whoever goes down with others in the same moment has to be read as well, so they share the time.</summary>
    private float FateTime => _fates.Count > 2 ? FateSeconds / 2 : FateSeconds;

    private void AgeFates(float seconds)
    {
        // On a slow computer too, there are enough pictures to read it.
        _sinceFate += IsPaused ? 0 : Math.Min(seconds, 0.1f);
        if (_fates.Count > 0 && _sinceFate >= FateTime)
        {
            _fates.Dequeue();
            _sinceFate = 0;
        }
    }

    /// <summary>Says who is dead or injured, where they went down. For a champion it also stands at the top, where nobody can miss it.</summary>
    /// <param name="centres">Where each squad was before, or null for those who had left the battle already.</param>
    private void TellOfTheFallen(IEnumerable<BattleEvent> events, Vector2?[] centres)
    {
        foreach (SquadFell fell in events.OfType<SquadFell>())
        {
            BattleSquad squad = Battle.Squads[fell.Squad];
            bool isOurs = squad.Side == Side;
            Vector2 at = centres[fell.Squad] ?? _turn.TileOf(squad.Figures[^1].Position);
            _down.Add((squad, at));
            _effects.Tell(squad, at, FallenText.Fate(fell.IsInjured, isOurs), ColorOfFate(squad));
            if (squad.Unit.Role != UnitRole.Champion)
            {
                continue;
            }

            string who = $"{(isOurs ? "Your" : "Their")} {(RankOf(squad) == SquadRank.Lord ? "lord" : squad.Unit.Name)}";
            if (_fates.Count == 0)
            {
                _sinceFate = 0;
            }

            _fates.Enqueue(FallenText.Fate(who, fell.IsInjured, isOurs));
        }
    }

    /// <summary>
    /// Where somebody lies who can still live, a word says so until the end, and for a champion also that they are dead. Of all the
    /// other dead their cards tell, because so many words would hide the field.
    /// </summary>
    /// <returns>Null while there is nothing to write, because it was just said or lies outside of the screen.</returns>
    private Words? FateOf(BattleSquad squad, Vector2 at)
    {
        if ((!squad.IsInjured && squad.Unit.Role != UnitRole.Champion) || _effects.Tellings.Any(telling => telling.Squad == squad))
        {
            return null;
        }

        return Stage().HasPoint(PlaceOfFate(at)) ? ShortFateOf(squad, at) : null;
    }

    private Words ShortFateOf(BattleSquad squad, Vector2 at)
    {
        string word = ShortFateOf(squad);
        float half = WidthOf(word, FateSize) / 2;
        Vector2 left = KeepInside(PlaceOfFate(at), half) - new Vector2(half, 0);
        return new Words(squad, word, WordRank.Fate, Captions.PlateOf(left, 2 * half, FateSize), away => Write(word, left + away, FateSize, ColorOfFate(squad), 0.9f));
    }

    private static string ShortFateOf(BattleSquad squad) => squad.IsInjured ? FallenText.Injured : FallenText.Dead;

    private Vector2 PlaceOfFate(Vector2 at) => ToScreen(at) + new Vector2(0, 16);

    private static Color ColorOfFate(BattleSquad squad) => squad.IsInjured ? InjuredColor : DeadColor;
}
