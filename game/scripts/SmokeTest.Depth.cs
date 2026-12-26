using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>What stands in front of what on the map of the world.</summary>
internal sealed partial class SmokeTest
{
    /// <summary>
    /// The land is painted in patches, and each comes when the camera gets there. Where they meet, mountains and hills of one stand in
    /// front of those of another. The same ones have to stand in front wherever the camera came from.
    /// </summary>
    private async Task SeeTheSameLandAgain()
    {
        const int Side = 40;
        Vector2I[] patches = [.. Enumerable.Range(-Side / 2, Side).SelectMany(x => Enumerable.Range(-Side / 2, Side).Select(y => new Vector2I(x, y)))];
        Check(patches.Select(LandLayer.PlaceOf).Distinct().Count() == patches.Length, "no two patches of land are drawn at the same place in the order, or chance would decide between them");
        Check(patches.OrderBy(LandLayer.PlaceOf).SequenceEqual(patches.OrderBy(patch => patch.X + patch.Y).ThenBy(patch => patch.X)), "nearer patches are drawn later, and those beside each other from left to right");
        if (pictures is null)
        {
            return;
        }

        // Mountains at the left and hills at the right, with corners of patches where they meet.
        Dictionary<LandShape, TerrainDef> lands = GameSession.LoadContent().Terrains.Values.OrderBy(terrain => terrain.Id, StringComparer.Ordinal).GroupBy(terrain => terrain.Shape).ToDictionary(same => same.Key, same => same.First());
        Vector2I[] seen = [.. patches.Where(patch => Math.Abs(patch.X) <= 1 && Math.Abs(patch.Y) <= 1)];
        byte[] fromTheLeft = await ComeAcross(seen.OrderBy(patch => patch.X - patch.Y), "land-from-the-left");
        byte[] fromTheRight = await ComeAcross(seen.OrderBy(patch => patch.Y - patch.X), "land-from-the-right");
        int others = fromTheLeft.Zip(fromTheRight).Count(both => both.First != both.Second);
        Check(fromTheLeft.Length > 0 && others == 0, $"the same land looks the same from wherever the camera comes, and does not differ in {others} of {fromTheLeft.Length} values");

        async Task<byte[]> ComeAcross(IEnumerable<Vector2I> order, string name)
        {
            const float Zoom = 1.5f;
            CanvasLayer above = new() { Layer = 100 };
            LandLayer land = new(TileView.Step) { Position = (main.GetViewport().GetVisibleRect().Size / 2).Round(), Scale = Vector2.One * Zoom };
            above.AddChild(land);
            main.AddChild(above);
            HashSet<Vector2I> shown = [];
            foreach (Vector2I patch in order)
            {
                shown.Add(patch);
                land.Show(shown, LandAt, land);
            }

            await NextFrames();
            await SavePicture(name);
            await main.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using Image picture = main.GetViewport().GetTexture().GetImage();
            above.QueueFree();

            // The land does not reach into the corners of the screen, and below it the game goes on.
            Vector2I size = picture.GetSize() / 2;
            using Image middle = picture.GetRegion(new Rect2I(size / 2, size));
            return middle.GetData();
        }

        Land LandAt(int x, int y)
        {
            LandShape shape = x < y ? LandShape.Peaks : LandShape.Hills;
            return new Land(new Color(lands[shape].Color), shape, LandPainter.HashOf(x, y));
        }
    }
}
