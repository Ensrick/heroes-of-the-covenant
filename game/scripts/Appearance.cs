using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>What showed somebody in the last picture of a battle, so that the test can tell whether anybody has disappeared.</summary>
/// <param name="Picture">The sheet out of a content pack and the frame in it, or null for a figure that the game draws itself.</param>
/// <param name="At">Where their feet are, in points of the view.</param>
/// <param name="Light">How bright they are. One is as in the picture.</param>
internal readonly record struct Appearance((SpriteSheet Sheet, int Frame)? Picture, Vector2 At, float Light);
