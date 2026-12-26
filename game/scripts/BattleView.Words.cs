using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <content>
/// The words above squads. In a crowd there is no room for all of them. So all of them are put together first, and then those that matter
/// most take their places before the others.
/// </content>
public partial class BattleView
{
    private const int NoteSize = 14;

    /// <summary>What a word is about. The first of them get their places first.</summary>
    private enum WordRank
    {
        /// <summary>The squad under the mouse, whose name the player waits for. It stands right there, however much else there is to say.</summary>
        Pointed,

        /// <summary>Somebody is dead or injured. That is always written.</summary>
        Fate,
        Selected,
        Champion,

        /// <summary>What has just been done to somebody, or that somebody breathes at others. It is gone in a moment.</summary>
        JustDone,
        Other,
    }

    /// <summary>Whoever went down where there was no room to say more than "Dead" or "Injured". That stays so, or their words would change with every picture.</summary>
    private readonly HashSet<int> _saidShortly = [];

    /// <summary>For the test: where one can read that something was just done, in the last picture.</summary>
    internal IReadOnlyList<Rect2> WordsOfDeeds { get; private set; } = [];

    /// <summary>For the test: where the damage of critical hits stood in the last picture.</summary>
    internal IReadOnlyList<Rect2> Numbers { get; private set; } = [];

    /// <summary>For the test: where one can read a word about a squad, above it or above another one beside it. Null if there was no room.</summary>
    internal Rect2? ReadAt(BattleSquad squad, string word) =>
        _captions.ReadAt(squad.Index, word) ?? (_saidShortly.Contains(squad.Index) ? _captions.ReadAt(squad.Index, ShortFateOf(squad)) : null);

    /// <summary>For the test: all that there is to say above squads, whether there is room for it or not.</summary>
    internal IEnumerable<(BattleSquad Squad, string Text)> Sayings => AllWords(Shown).Select(words => (words.Squad, words.Text));

    /// <summary>For the test: parts of the screen where no word may stand, so that there is as little room as it wants.</summary>
    internal IReadOnlyList<Rect2> Taken { get; set; } = [];

    private BattleSquad[] Shown => Battle.IsOver ? [] : [.. Battle.Squads.Where(squad => squad.IsActive && IsInSight(squad))];

    /// <summary>
    /// Writes all words above squads, and the damage of critical hits. What was just done stands there longer than that damage, so every
    /// number makes room that it would cover on its way up. All other words move with their squads, so a number makes room when they get to it.
    /// </summary>
    private void DrawWords(BattleSquad[] shown)
    {
        List<(Words Words, Vector2 Away)> written = [];
        List<Rect2> told = [];
        foreach (Rect2 room in Taken)
        {
            _captions.Keep(room);
        }

        // Whoever has been down for longer keeps their place when somebody else goes down.
        foreach (Words words in AllWords(shown).OrderBy(words => words.Rank).ThenBy(words => words.Rank == WordRank.Fate ? _down.FindIndex(down => down.Squad == words.Squad) : words.Squad.Index))
        {
            Words said = words.Shorter is { } known && _saidShortly.Contains(words.Squad.Index) ? known : words;
            Vector2? place = PlaceFor(said);
            if (place is null && said.Shorter is { } shorter && _captions.ReadAt(said.Squad.Index, said.Text) is null)
            {
                _saidShortly.Add(said.Squad.Index);
                (said, place) = (shorter, PlaceFor(shorter));
            }

            if (place is { } away)
            {
                written.Add((said, away));
                if (said.IsTold)
                {
                    told.Add(new Rect2(said.Plate.Position + away, said.Plate.Size));
                }
            }
        }

        WordsOfDeeds = told;
        _effects.MoveAside(spike => IsCovered(spike)
            ? FreePlaceFor(spike.At, spike.Damage, [.. _captions.Rooms, .. _effects.Spikes.Where(other => other != spike).Select(RoomOf)])
            : spike.Aside);
        Numbers = Battle.IsOver ? [] : [.. _effects.Spikes.Select(LettersOf)];
        if (!Battle.IsOver)
        {
            foreach (BattleEffects.Spike spike in _effects.Spikes)
            {
                DrawSpike(spike);
            }
        }

        foreach ((Words words, Vector2 away) in written)
        {
            words.Draw(away);
        }

        Vector2? PlaceFor(Words words)
        {
            bool isNeeded = words.Rank is WordRank.Pointed or WordRank.Fate;
            return _captions.Take(words.Plate, words.Squad.Index, words.Text, Stage(), Hidden, words.Rank == WordRank.Pointed ? null : words.Squad.Side, isNeeded);

            float Hidden(Rect2 room, bool isBelow) => _banners.CoveredBy(room, except: isBelow ? null : words.Squad.Index);
        }

        bool IsCovered(BattleEffects.Spike spike) => told.Exists(room => room.Intersects(RoomOf(spike))) || _captions.Rooms.Any(room => room.Intersects(LettersOf(spike)));
    }

    private IEnumerable<Words> AllWords(BattleSquad[] shown)
    {
        foreach (BattleEffects.Telling telling in _effects.Tellings)
        {
            yield return WordsOf(telling);
        }

        if (Battle.IsOver)
        {
            yield break;
        }

        foreach ((BattleSquad squad, Vector2 at) in _down)
        {
            if (FateOf(squad, at) is { } fate)
            {
                yield return fate;
            }
        }

        foreach (BattleSquad squad in shown)
        {
            List<(string Text, Color Color)> notes = NotesOf(squad);
            if (squad == Pointed && _dragStart is null)
            {
                yield return LineAbove(squad, notes.Count, WordsAbout(squad, AimedSpell is { } aimed ? Champion!.Spells[aimed] : null), 15, Colors.White);
            }

            foreach ((int line, (string text, Color color)) in notes.Index())
            {
                yield return LineAbove(squad, line, text, NoteSize, color);
            }
        }
    }

    private WordRank RankOfWords(BattleSquad squad, bool isTold) =>
        squad == Pointed && _dragStart is null ? WordRank.Pointed
        : _down.Exists(down => down.Squad == squad) ? WordRank.Fate
        : _selected.Contains(squad.Index) ? WordRank.Selected
        : squad.Unit.Role == UnitRole.Champion ? WordRank.Champion
        : isTold || squad.Figures.Any(Breathes) ? WordRank.JustDone
        : WordRank.Other;

    /// <summary>A line of text right above or beside the banner of a squad, so that nobody takes it for that of another one. It never leaves the free area.</summary>
    /// <param name="line">How many other lines of words are below it.</param>
    private Words LineAbove(BattleSquad squad, int line, string text, int size, Color color)
    {
        float wide = WidthOf(text, size);
        Vector2 at = PlaceAbove(squad, Shields(squad) + line, wide / 2) - new Vector2(wide / 2, 0);
        return new Words(squad, text, RankOfWords(squad, isTold: false), Captions.PlateOf(at, wide, size), away => Write(text, at + away, size, color));
    }

    /// <summary>What a spell or an ability has done, above the squad that it was for. It rises a little.</summary>
    private Words WordsOf(BattleEffects.Telling telling)
    {
        (float rise, float strength) = BattleEffects.ShapeOf(telling);
        Vector2 at = PlaceOf(telling);

        // All of the way up is taken from the beginning, so that nothing has to give way while it rises.
        Rect2 plate = Captions.PlateOf(at, WidthOf(telling.Text, TellingSize), TellingSize).GrowSide(Godot.Side.Top, Rise);
        return new Words(telling.Squad, telling.Text, RankOfWords(telling.Squad, isTold: true), plate, Draw)
        {
            IsTold = true,
            Shorter = _down.Exists(down => down.Squad == telling.Squad) ? ShortFateOf(telling.Squad, telling.At) : null,
        };

        void Draw(Vector2 away)
        {
            Vector2 now = at + away;
            now.Y = Math.Max(now.Y - (Rise * rise), Stage().Position.Y + FirstLine);
            Write(telling.Text, now, TellingSize, telling.Color, strength);
        }
    }

    /// <summary>
    /// What everybody can see about a squad: the spells and abilities that change it, the order to fight hand to hand while it could shoot,
    /// and that a creature breathes at others or will in a moment. That one of the player hides is only a word above them, which stands in
    /// until somebody designs how it looks.
    /// </summary>
    private List<(string Text, Color Color)> NotesOf(BattleSquad squad)
    {
        List<(string Text, Color Color)> notes = [];

        // What has just been done stands above that squad already, like "Stand Together: 5 squads". The same words twice help nobody.
        string told = _effects.Tellings.FirstOrDefault(telling => telling.Squad == squad).Text ?? string.Empty;
        string[] names = [.. squad.Changes.Select(change => change.Spell.Name).Concat(squad.Voices.Select(voice => voice.Ability.Name)).Where(name => told != name && !told.StartsWith($"{name}: ", StringComparison.Ordinal))];
        if (names.Length > 0)
        {
            notes.Add((string.Join(", ", names), Colors.Gold));
        }

        if (squad.IsHidden)
        {
            notes.Add(($"Hidden, {(squad.HiddenMs + 999) / 1000} s", Colors.White));
        }

        if (squad.ChoosesBlows && squad.HasShotsLeft)
        {
            notes.Add(("Hand to hand", Colors.White));
        }

        if (squad.Unit.Breath is { } breath && squad.Figures.FirstOrDefault(Breathes) is { } figure)
        {
            notes.Add((figure.Breath!.IsDrawing ? $"{breath.Name} in a moment" : breath.Name, SpellPainter.GlowOf(Session.Content.Elements[breath.Element]).Lightened(0.35f)));
        }

        return notes;
    }

    /// <summary>A line of words about a squad.</summary>
    /// <param name="Plate">All the room that it would take where it belongs.</param>
    /// <param name="Draw">Writes it, so far away from there.</param>
    private sealed record Words(BattleSquad Squad, string Text, WordRank Rank, Rect2 Plate, Action<Vector2> Draw)
    {
        /// <summary>Whether it says what was just done.</summary>
        public bool IsTold { get; init; }

        /// <summary>What to write where there is no room for this. Null if there is nothing shorter, and then it waits.</summary>
        public Words? Shorter { get; init; }
    }
}
