using Covenant.Core.Definitions;

namespace Covenant.Game;

/// <summary>All that the <see cref="UnitPanel"/> says about a squad, whether it can join the player or belongs to somebody already.</summary>
/// <param name="Pictures">What a pack shows of it, or null for the figure that the game draws.</param>
/// <param name="Title">What it is called.</param>
/// <param name="About">What it is in plain words, its race and its level.</param>
/// <param name="GoodFor">In a few words.</param>
/// <param name="Story">What a pack tells of it, with empty lines between the paragraphs. Empty if it tells nothing.</param>
/// <param name="People">In the same way what it tells of the people of the squad.</param>
/// <param name="Numbers">Short entries, two of them side by side.</param>
/// <param name="Rest">Everything else that matters in a battle or on the march, one line each.</param>
/// <param name="Price">What it costs, now and every turn.</param>
/// <param name="Action">What the player can do with it, or what is missing for that. Null for a squad with which nobody can do anything here.</param>
public sealed record UnitPage(
    Person Person, UnitPictures? Pictures, string Title, string About, string GoodFor, string Story, string People, IReadOnlyList<(string Name, string Value)> Numbers, string Rest,
    IReadOnlyList<(string Name, string Value)> Price, Choice? Action);

/// <summary>Somebody who can join the player at a place, one day at least.</summary>
/// <param name="Card">Says in a few words what they cost and what they are good for. What it does when it is pressed is what <see cref="UnitPage.Action"/> does.</param>
/// <param name="Sheet">All about them. Only made for the one whom the player looks at.</param>
public sealed record RecruitOffer(UnitDef Unit, Choice Card, Func<UnitPage> Sheet);
