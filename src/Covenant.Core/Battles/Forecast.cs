using Covenant.Core.Numerics;

namespace Covenant.Core.Battles;

/// <summary>How one battle ended for one side.</summary>
/// <param name="Result">1 for a victory, -1 for a defeat, 0 without a decision.</param>
/// <param name="Squads">How many squads the side had.</param>
/// <param name="Left">How many of them are left.</param>
/// <param name="Strength">What is left of the strength of the side, in basis points.</param>
/// <param name="HasLordFallen">Whether the lord of the side is not among those who are left.</param>
public sealed record Ending(int Result, int Squads, int Left, int Strength, bool HasLordFallen);

/// <summary>What a side can expect of a battle.</summary>
public enum Outlook
{
    Victory,
    LikelyVictory,
    Open,
    LikelyDefeat,
    Defeat,
}

/// <summary>From the worst to the best of several battles.</summary>
public readonly record struct Span(int Worst, int Best);

/// <summary>What captains expect of a battle, because they have played it ahead a few times.</summary>
/// <param name="Battles">How many times that was.</param>
/// <param name="Won">How many of these battles their side won.</param>
/// <param name="Lost">How many it lost. The others ended without a decision.</param>
/// <param name="Squads">How many squads the side has.</param>
/// <param name="Left">How many of them are left when the battle ends in the most common way, in hundredths and on average.</param>
/// <param name="Strength">What is left of the strength of the side then, in basis points and on average.</param>
/// <param name="LordFalls">In how many of all these battles the lord of the side falls.</param>
/// <param name="SquadsLeft">How many squads are left at least and at most when the battle ends in the most common way.</param>
/// <param name="StrengthLeft">What is left of the strength of the side then, in basis points.</param>
public sealed record Forecast(int Battles, int Won, int Lost, int Squads, int Left, int Strength, int LordFalls, Span SquadsLeft, Span StrengthLeft)
{
    /// <summary>Only what happens every time is certain, as far as anybody can tell. One in three has to be reckoned with.</summary>
    public Outlook Outlook => Won == Battles ? Outlook.Victory
        : Lost == Battles ? Outlook.Defeat
        : Won * 3 > Battles * 2 ? Outlook.LikelyVictory
        : Lost * 3 > Battles * 2 ? Outlook.LikelyDefeat
        : Outlook.Open;

    /// <summary>
    /// How many times captains play a battle ahead. That is an odd number, so that a side has won more often. A battle between large
    /// armies takes a computer longer, and chance decides less in it, so fewer of them say as much.
    /// </summary>
    /// <param name="squads">Of both sides together.</param>
    public static int BattlesFor(int squads) => squads switch
    {
        <= 60 => Encounter.UsualForecast,
        <= 120 => 5,
        _ => 3,
    };

    /// <summary>Sums up battles between the same two sides.</summary>
    public static Forecast Of(IReadOnlyList<Ending> endings)
    {
        int won = endings.Count(ending => ending.Result > 0);
        int lost = endings.Count(ending => ending.Result < 0);
        int undecided = endings.Count - won - lost;
        int usual = won >= Math.Max(lost, undecided) ? 1 : lost >= undecided ? -1 : 0;
        Ending[] most = [.. endings.Where(ending => ending.Result == usual)];
        return new Forecast(
            endings.Count, won, lost, endings[0].Squads,
            FixedMath.MulDiv(most.Sum(ending => ending.Left), 100, most.Length),
            FixedMath.MulDiv(most.Sum(ending => ending.Strength), 1, most.Length),
            endings.Count(ending => ending.HasLordFallen),
            new Span(most.Min(ending => ending.Left), most.Max(ending => ending.Left)),
            new Span(most.Min(ending => ending.Strength), most.Max(ending => ending.Strength)));
    }
}
