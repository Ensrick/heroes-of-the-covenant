namespace Covenant.Game;

/// <summary>Whom the player can recruit at a place. The panel of the place asks for it, and the town shows it at once.</summary>
/// <param name="Text">How many of them can still join in this turn, or why nobody does.</param>
/// <param name="Rules">How recruiting works, for whoever wants to know. It is an explanation, so it only shows under the mouse.</param>
/// <param name="Troops">One race of the place, in a group for each way to fight.</param>
/// <param name="Heroes">Come last, whatever race is on show.</param>
/// <param name="Races">All races of the place, one of them on show. Empty when nobody joins.</param>
/// <param name="Elites">Elite squads are on show by themselves, so that nobody has to scroll for the others. Null where only one of both can join.</param>
public sealed record RecruitChoices(
    string Text, string Rules, IReadOnlyList<IReadOnlyList<RecruitOffer>> Troops, IReadOnlyList<RecruitOffer> Heroes, IReadOnlyList<(string Name, bool IsShown, Action Show)> Races,
    (bool AreShown, Action Flip)? Elites = null)
{
    /// <summary>Whoever can join right now comes first, and whoever waits for a building last.</summary>
    public IEnumerable<RecruitOffer> All => Troops.Append(Heroes).SelectMany(group => group).OrderBy(offer => offer.Card.State);

    public const string EliteSquads = "Elite squads";

    public const string AllOthers = "Ordinary troops";
}

/// <summary>What the player can do with the followers and guards of a place, for its panel and for the town.</summary>
/// <param name="Text">How many there are, and what they do by themselves.</param>
/// <param name="Rules">What guards are and do, for whoever wants to know. It only shows under the mouse.</param>
/// <param name="CanSend">Whether anybody lives here and goes where the player wants.</param>
/// <param name="Guards">Each of them can join the army.</param>
/// <param name="GoByThemselves">Whether followers go to work and on guard without being sent, which is the same for all places.</param>
/// <param name="Flip">Changes that.</param>
public sealed record FollowerChoices(string Text, string Rules, bool CanSend, IReadOnlyList<Choice> Guards, bool GoByThemselves, Action Flip);
