namespace Covenant.Core.Definitions;

/// <summary>Faiths are data. No code may list them or assume how many there are.</summary>
public sealed record FaithDef(string Id, string Name, string Opposes, string Color);
