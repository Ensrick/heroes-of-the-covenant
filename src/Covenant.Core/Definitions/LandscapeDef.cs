namespace Covenant.Core.Definitions;

/// <summary>What most of a random world looks like. All shares are in percent.</summary>
/// <param name="Sea">Share of the world that is open sea. There are shallows around it.</param>
/// <param name="Hills">Share of the world that is hills.</param>
/// <param name="Mountains">Share of the world that is mountains, in the middle of the hills.</param>
/// <param name="Woods">Share of all lower land that is wet enough for trees or a marsh. The rest is grass.</param>
/// <param name="Marshes">Share of the world, beginning at the shore, where wet land is a marsh and not a forest.</param>
public sealed record LandscapeDef(string Id, string Name, int Sea, int Hills, int Mountains, int Woods, int Marshes);
