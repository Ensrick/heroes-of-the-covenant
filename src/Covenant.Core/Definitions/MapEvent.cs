using Covenant.Core.World;

namespace Covenant.Core.Definitions;

/// <summary>
/// When this happens, do that: what the maker of a map has planned. It happens to a player in their own turn, as soon as
/// everything in <see cref="When"/> is true for them.
/// </summary>
/// <param name="Name">Headline of the message.</param>
/// <param name="X">Where it happens. Armies appear here, and those who come close can set it off.</param>
/// <param name="IsLesson">
/// Whether it only explains the game. Then it happens to people and never to the computer, holds no army up, and they can turn
/// all of them off. It tells something and does nothing else, so every game goes on as it would without it.
/// </param>
public sealed record MapEvent(string Id, string Name, int X, int Y, EventCause When, EventEffect Then, bool IsLesson = false)
{
    public GridPoint Position => new(X, Y);

    /// <summary>Whether it happens only once in a game. Everything else happens once to every player.</summary>
    public bool IsUnique => When.IsForFirst || When.Player is not null;
}

/// <summary>Everything that has to be true at the same time.</summary>
/// <param name="Player">Number of the only player to whom it can happen. Null when it can happen to everyone.</param>
/// <param name="IsForFirst">Whether nobody gets it any more after the first one to whom it happens.</param>
/// <param name="Turn">The first turn in which it can happen.</param>
/// <param name="Within">How many tiles away an army of the player has to be at most, where a diagonal step counts as one. Null when it does not matter.</param>
/// <param name="Holds">Id of a site that has to belong to the player.</param>
/// <param name="Fallen">Number of a player who has to be defeated.</param>
/// <param name="After">Id of another event that has to have happened before.</param>
/// <param name="HoldsAny">A kind of place of which at least one has to belong to the player, whichever it is.</param>
public sealed record EventCause(
    int? Player = null,
    bool IsForFirst = false,
    int Turn = 1,
    int? Within = null,
    string? Holds = null,
    int? Fallen = null,
    string? After = null,
    PlaceKind? HoldsAny = null);

/// <param name="Message">What the player reads. Without one, they are only told what they get.</param>
/// <param name="Gold">What the player gets, or loses if it is less than nothing.</param>
/// <param name="Troops">A new army for the player.</param>
/// <param name="Creatures">A band that belongs to nobody. Nobody is told about it.</param>
/// <param name="Reveals">How many tiles around it the player gets to know.</param>
public sealed record EventEffect(
    string Message = "",
    int Gold = 0,
    IReadOnlyList<SquadSpec>? Troops = null,
    IReadOnlyList<SquadSpec>? Creatures = null,
    int Reveals = 0,
    EventEnding Ending = EventEnding.None)
{
    /// <summary>Whether the player learns that something has happened. Nobody is told about creatures.</summary>
    public bool IsNoticed => Message.Length > 0 || Gold != 0 || Troops is { Count: > 0 } || Reveals > 0 || Ending != EventEnding.None;
}

/// <summary>What becomes of the player to whom an event happens.</summary>
public enum EventEnding
{
    /// <summary>The game goes on.</summary>
    None,

    /// <summary>They win the game.</summary>
    Victory,

    /// <summary>They have lost. Their rivals fight on, if there is more than one.</summary>
    Defeat,
}
