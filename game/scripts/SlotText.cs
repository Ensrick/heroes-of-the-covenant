using Covenant.Core.Battles;
using Covenant.Core.Definitions;

namespace Covenant.Game;

/// <summary>What the player reads about places where only so many squads of each side fight at once.</summary>
internal static class SlotText
{
    /// <summary>An explanation lists no more of those who wait than this, or it would hide the field.</summary>
    private const int MostListed = 10;

    /// <summary>For the button that orders a retreat, while somebody waits.</summary>
    public const string WhenAllRetreat = "If everybody retreats, nobody else comes in.";

    /// <summary>What to know about a place before anybody marches there.</summary>
    public static string About(int slots) => $"{slots} squads of each side fight here at once.";

    /// <summary>The same with what it means, for a battle in which somebody has to wait.</summary>
    public static string Rule(int slots) => $"Only {slots} squads of each side fight here at once. When one has fallen or left, the next one comes in.";

    /// <summary>How much of an army can fight at once at its goal. Empty if all of it can.</summary>
    public static string Share(int? slots, int squads) => slots < squads ? $"{slots} of your {squads} squads fight at once" : string.Empty;

    /// <summary>How many of a side wait, and who comes in next.</summary>
    /// <param name="nameOf">What somebody is called who waits.</param>
    public static string Waiting(Battle battle, int side, Func<SquadSetup, string> nameOf) => battle.Waiting(side) is not { Count: > 0 } waiting ? "Nobody waits any more"
        : battle.IsCalledOff(side) ? $"All retreat: {waiting.Count} stay out"
        : $"{waiting.Count} wait, next: {nameOf(waiting[0])}";

    /// <summary>All of them in order, for whoever wants to know more.</summary>
    public static string Order(Battle battle, int side, Func<SquadSetup, string> nameOf)
    {
        IReadOnlyList<SquadSetup> waiting = battle.Waiting(side);
        return waiting.Count == 0 ? "Everybody has come in who was there."
            : battle.IsCalledOff(side) ? "Nobody else comes in while everybody on the field retreats."
            : $"When a squad has fallen or left, the next one comes in:\n{string.Join('\n', waiting.Take(MostListed).Select(squad => $"{nameOf(squad)}, level {squad.Level}"))}"
                + (waiting.Count > MostListed ? $"\nand {waiting.Count - MostListed} more" : string.Empty);
    }
}
