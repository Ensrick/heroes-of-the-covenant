namespace Covenant.Core.Definitions;

/// <summary>
/// What a champion can become besides what they are, once and for good: something of another class, or more of their own. Their unit stays
/// the same, and so do their guild, what they cost every turn and what they look like. The buildings that teach it say so themselves, see
/// <see cref="BuildingDef.Paths"/>.
/// </summary>
/// <param name="Name">What the champion is called then, like "Warrior and mage".</param>
/// <param name="Units">Ids of every <see cref="UnitDef"/> that can take it. All of them are champions.</param>
/// <param name="Steps">What it gives, one entry for each step. Whoever has taken a step keeps what those before it gave.</param>
/// <param name="Guild">Id of the <see cref="DistrictDef"/> whose schools teach the champion as well from then on. Null for none but their own.</param>
public sealed record PathDef(string Id, string Name, IReadOnlyList<string> Units, IReadOnlyList<PathStepDef> Steps, string? Guild = null);

/// <summary>What one step of a path gives.</summary>
/// <param name="Abilities">Ids of what the champion can do from then on besides what everybody of their kind can. Null for nothing.</param>
/// <param name="Mana">
/// So much mana they have more at level 1. Whoever has none of their own learns no spell with it. For them it is only there for what an
/// ability makes of the mana that is left, see <see cref="AbilityDef.Tends"/>.
/// </param>
/// <param name="Better">By how much what their kind can do does more, in basis points, see <see cref="AbilityDef.BetterBy"/>.</param>
public sealed record PathStepDef(IReadOnlyList<string>? Abilities = null, int Mana = 0, int Better = 0);

/// <summary>A building teaches a step of a path. With the first one a champion begins there, and the later ones come to all who are on it.</summary>
/// <param name="Path">Id of the <see cref="PathDef"/>.</param>
/// <param name="Step">Which of its steps, from 1.</param>
public sealed record PathLesson(string Path, int Step);

/// <summary>What it takes to begin a path. What each of them gives says <see cref="PathDef"/>, and who can begin which <see cref="Campaigns.CampaignView.PathAt"/>.</summary>
/// <param name="Level">The champion needs at least this level.</param>
/// <param name="Price">Gold, paid once. The later steps cost nothing but the building.</param>
/// <param name="Turns">For so many turns the champion stays in the town.</param>
public sealed record PathRules(int Level = 3, int Price = 100, int Turns = 4);
