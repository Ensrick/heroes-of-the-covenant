namespace Covenant.Game;

/// <summary>Whom the player can recruit at a place. The panel of the place asks for it, and the town shows it at once.</summary>
/// <param name="Text">What the player has to know about all of them.</param>
/// <param name="Troops">One race of the place, in a group for each way to fight.</param>
/// <param name="Heroes">Come last, whatever race is on show.</param>
/// <param name="Races">All races of the place, one of them on show. Empty when nobody joins.</param>
public sealed record RecruitChoices(
    string Text, IReadOnlyList<IReadOnlyList<Choice>> Troops, IReadOnlyList<Choice> Heroes, IReadOnlyList<(string Name, bool IsShown, Action Show)> Races);

/// <summary>What the player can do with the followers and guards of a place, for its panel and for the town.</summary>
/// <param name="Text">How many there are, and what they do by themselves.</param>
/// <param name="CanSend">Whether anybody here has nothing to do and goes where the player wants.</param>
/// <param name="Guards">Each of them can join the army.</param>
/// <param name="Switch">Whether followers with nothing to do go anywhere by themselves.</param>
public sealed record FollowerChoices(string Text, bool CanSend, IReadOnlyList<Choice> Guards, Choice Switch);
