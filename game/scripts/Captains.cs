using Covenant.Core.Battles;
using Covenant.Core.Numerics;
using Godot;

namespace Covenant.Game;

/// <summary>What captains expect of a battle, as soon as they know.</summary>
internal sealed class Expectation
{
    /// <summary>Null while they are still weighing it up.</summary>
    public Forecast? Forecast { get; set; }
}

/// <summary>
/// The captains of the player play battles ahead, with other dice than the real ones. They do it in the background, because even
/// one battle can take longer than the game has for a frame. They remember all they have found out, so they only have to think
/// again about what has changed.
/// </summary>
internal sealed partial class Captains : Node
{
    /// <summary>They forget everything when they know this many battles. That is far more than anybody can ask about in a turn.</summary>
    private const int MostRemembered = 3000;

    /// <summary>New answers are told together, because they change the whole picture of the map.</summary>
    private const float TellSeconds = 0.2f;

    /// <summary>The rest of the computer is for the game itself, and for whatever else runs on it.</summary>
    private readonly int _atOnce = Math.Clamp(System.Environment.ProcessorCount / 2, 1, 4);
    private readonly Dictionary<ulong, Expectation> _known = [];
    private readonly List<Question> _waiting = [];
    private readonly List<(Question Question, Task<Forecast> Answer)> _thinking = [];
    private bool _hasNews;
    private float _untilTold;

    /// <param name="IsUrgent">Whether the player looks at it right now, so that it comes before all others.</param>
    private sealed record Question(ulong Key, Expectation About, Func<Forecast> Think, bool IsUrgent = false);

    /// <summary>They know more than before.</summary>
    public event Action? Told;

    /// <summary>Whether they have answered everything.</summary>
    public bool IsIdle => _waiting.Count == 0 && _thinking.Count == 0 && !_hasNews;

    /// <summary>What they expect for one side. The same battle always has the same answer.</summary>
    /// <param name="lord">Id of the squad that is the lord of that side, or null.</param>
    /// <param name="seed">That of what the player knows. It must not be that of the real battle.</param>
    public Expectation Ask(Encounter encounter, int side, int? lord, ulong seed)
    {
        StateHash hash = new();
        hash.Add(unchecked((long)encounter.Hash()));
        hash.Add(side);
        hash.Add(lord ?? -1);
        hash.Add(unchecked((long)seed));
        ulong key = hash.Value;
        if (!_known.TryGetValue(key, out Expectation? expectation))
        {
            _known[key] = expectation = new Expectation();
            int battles = Forecast.BattlesFor(encounter.Attackers.Count + encounter.Defenders.Count);
            _waiting.Add(new Question(key, expectation, () => encounter.Foresee(side, lord, seed, battles)));
        }

        return expectation;
    }

    /// <summary>The player looks at it right now, so it comes before all others.</summary>
    public void Hurry(Expectation expectation)
    {
        int place = expectation.Forecast is null ? _waiting.FindIndex(question => question.About == expectation) : -1;
        if (place >= 0)
        {
            _waiting[place] = _waiting[place] with { IsUrgent = true };
        }
    }

    /// <summary>
    /// The world has changed, so nobody needs the answers that they have not begun to think about. Whoever still does asks again.
    /// </summary>
    public void Reconsider()
    {
        foreach (Question question in _waiting.Where(question => !question.IsUrgent))
        {
            _known.Remove(question.Key);
        }

        _waiting.RemoveAll(question => !question.IsUrgent);
        if (_known.Count > MostRemembered)
        {
            foreach (ulong key in _known.Where(known => known.Value.Forecast is not null).Select(known => known.Key).ToArray())
            {
                _known.Remove(key);
            }
        }
    }

    public override void _Process(double delta)
    {
        for (int number = _thinking.Count - 1; number >= 0; number--)
        {
            (Question question, Task<Forecast> answer) = _thinking[number];
            if (answer.IsCompleted)
            {
                // A fault in a battle shows here, and not only once somebody fights it. But only once, and all others still get their answers.
                _thinking.RemoveAt(number);
                question.About.Forecast = answer.GetAwaiter().GetResult();
                _hasNews = true;
            }
        }

        while (_thinking.Count < _atOnce && _waiting.Count > 0)
        {
            Question next = _waiting.Find(question => question.IsUrgent) ?? _waiting[0];
            _waiting.Remove(next);
            _thinking.Add((next, Task.Run(() => ThinkQuietly(next.Think))));
        }

        _untilTold -= (float)delta;
        if (_hasNews && (_untilTold <= 0 || _thinking.Count == 0))
        {
            (_hasNews, _untilTold) = (false, TellSeconds);
            Told?.Invoke();
        }
    }

    /// <summary>Whatever draws the game or plays its sounds comes first.</summary>
    private static Forecast ThinkQuietly(Func<Forecast> think)
    {
        ThreadPriority before = Thread.CurrentThread.Priority;
        try
        {
            Thread.CurrentThread.Priority = ThreadPriority.BelowNormal;
            return think();
        }
        finally
        {
            Thread.CurrentThread.Priority = before;
        }
    }
}
