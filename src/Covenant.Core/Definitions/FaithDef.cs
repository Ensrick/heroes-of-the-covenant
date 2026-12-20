namespace Covenant.Core.Definitions;

/// <summary>Faiths are data. No code may list them or assume how many there are.</summary>
/// <param name="StartingArmy">Empty for a faith that cannot be played yet.</param>
public sealed record FaithDef(string Id, string Name, string Opposes, string Color, IReadOnlyList<SquadSpec> StartingArmy);
