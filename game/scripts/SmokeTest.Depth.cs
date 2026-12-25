using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>What stands in front of what on the map of the world.</summary>
internal sealed partial class SmokeTest
{
    /// <summary>
    /// The land is painted in patches, and each comes when the camera gets there. Where they meet, mountains, hills and trees of
    /// one stand in front of those of another. The same ones have to stand in front wherever the camera came from.
    /// </summary>
    private async Task SeeTheSameLandAgain()
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        SeeEverything(session);
        Torus grid = session.View.Map.Grid;
        Check(grid.Width % LandLayer.PatchSize == 0 && grid.Height % LandLayer.PatchSize == 0, "patches begin at the same tiles after a way around the world");

        // Four patches meet at the near corner of one tile. Two of them lie beside each other on the screen. Where something high stands
        // on both sides of that corner, one of them covers a part of the other.
        GridPoint corner = Enumerable.Range(0, grid.Count).Select(grid.PointAt).Where(tile => tile.X % LandLayer.PatchSize == 0 && tile.Y % LandLayer.PatchSize == 0)
            .MaxBy(tile => Height(grid.Offset(tile, new GridPoint(-1, 0))) + Height(grid.Offset(tile, new GridPoint(0, -1))));
        Check(Height(grid.Offset(corner, new GridPoint(-1, 0))) > 0 && Height(grid.Offset(corner, new GridPoint(0, -1))) > 0, "something high stands on both sides of a corner between four patches");
        using Image? fromTheLeft = await ComeFrom(-1);
        await SavePicture("land-from-the-left");
        using Image? fromTheRight = await ComeFrom(1);
        await SavePicture("land-from-the-right");
        if (fromTheLeft is null || fromTheRight is null)
        {
            return;
        }

        int others = Enumerable.Range(0, fromTheLeft.GetWidth()).Sum(x => Enumerable.Range(0, fromTheLeft.GetHeight()).Count(y => fromTheLeft.GetPixel(x, y) != fromTheRight.GetPixel(x, y)));
        Check(others == 0, $"the land around ({corner.X}, {corner.Y}) looks the same from wherever the camera comes, and not other in {others} points");

        // Only the patches on the side from which the camera comes are there before the others.
        async Task<Image?> ComeFrom(int side)
        {
            const int Far = 22;
            await LookAt(grid.Offset(corner, new GridPoint(side * Far, -side * Far)));
            await LookAt(corner);
            if (pictures is null)
            {
                return null;
            }

            await main.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using Image picture = main.GetViewport().GetTexture().GetImage();
            Vector2I size = new(picture.GetWidth() / 4, picture.GetHeight() / 4);
            return picture.GetRegion(new Rect2I((new Vector2I(picture.GetWidth(), picture.GetHeight()) - size) / 2, size));
        }

        int Height(GridPoint tile) => session.View.Map.TerrainAt(tile).Shape switch
        {
            LandShape.Peaks => 3,
            LandShape.Hills => 2,
            LandShape.Trees => 1,
            _ => 0,
        };
    }
}
