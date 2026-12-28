using System.Text.Json;
using Covenant.Content;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>One sheet per campaign. The map and the rules have no need of a graphics card.</summary>
internal sealed class GroundPaint(GroundPattern pattern, Torus grid, ImageTexture[] textures, Color[] tones)
{
    private const int Side = LandLayer.PatchSize + 1;
    private static readonly int[] Faces = Triangles();

    public static GroundPaint? Load(MapFile map, Torus grid)
    {
        string? folder = ContentLoader.PacksIn(GameSession.ContentFolder).LastOrDefault(pack => File.Exists(Path.Combine(pack, GroundSheet.Name)));
        if (folder is null)
        {
            return null;
        }

        try
        {
            (GroundSheet sheet, byte[] bytes) = GroundSheet.Read(folder)!.Value;
            using Image atlas = new();
            if (atlas.LoadPngFromBuffer(bytes) != Error.Ok)
            {
                throw new InvalidDataException("Cannot read the ground picture.");
            }

            ImageTexture[] cells = new ImageTexture[sheet.Materials.Length];
            Color[] colors = new Color[cells.Length];
            int width = atlas.GetWidth() / sheet.Columns;
            int height = atlas.GetHeight() / sheet.Rows;
            for (int i = 0; i < cells.Length; i++)
            {
                int x = (i % sheet.Columns * width) + sheet.Padding;
                int y = (i / sheet.Columns * height) + sheet.Padding;
                using Image cell = atlas.GetRegion(new Rect2I(x, y, width - (2 * sheet.Padding), height - (2 * sheet.Padding)));
                cell.GenerateMipmaps();
                cells[i] = ImageTexture.CreateFromImage(cell);
                cell.Resize(1, 1, Image.Interpolation.Trilinear);
                colors[i] = cell.GetPixel(0, 0);
            }

            return new GroundPaint(new GroundPattern(sheet, map, grid), grid, cells, colors);
        }
        catch (Exception e) when (e is IOException or JsonException or InvalidDataException or UnauthorizedAccessException)
        {
            GD.PushWarning($"Using the plain ground. {e.Message}");
            return null;
        }
    }

    public Land Under(Land land, GridPoint tile)
    {
        int index = land.IsUnknown || land.Shape == LandShape.Water ? -1 : pattern.At(tile.X, tile.Y);
        if (index < 0)
        {
            return land;
        }

        float shade = land.Shape switch
        {
            LandShape.Trees => 0.68f,
            LandShape.Reeds => 0.78f,
            LandShape.Peaks => 0.72f,
            LandShape.Hills => 0.85f,
            _ => 1,
        };
        Color color = land.Shape == LandShape.Road ? land.Color : land.Color.Lerp(tones[index].Darkened(1 - shade), 0.78f);
        return land with { Surface = index, Shade = shade, Color = color };
    }

    /// <summary>Four tiles share a vertex. Both patches at a seam compute it from the same tiles, including across the map wrap.</summary>
    public void DrawOn(Rid item, Vector2I first, Land[] lands)
    {
        if (!Array.Exists(lands, land => land.Surface >= 0 && !land.IsUnknown))
        {
            return;
        }

        const int Stride = LandLayer.PatchSize + (2 * LandPainter.Beyond);
        Vector2[] points = new Vector2[Side * Side];
        Vector2[] uv = new Vector2[points.Length];
        Color[] colors = new Color[points.Length];
        float[] weights = new float[points.Length * textures.Length];
        float[] total = new float[points.Length];
        uint used = 0;
        float across = 2f * Math.Max(1, grid.Width / 18) / grid.Width;
        float down = 2f * Math.Max(1, grid.Height / 18) / grid.Height;
        for (int i = 0; i < points.Length; i++)
        {
            int x = first.X + (i % Side);
            int y = first.Y + (i / Side);
            points[i] = Ground.ToView((x - 0.5f) * TileView.Step, (y - 0.5f) * TileView.Step);
            // An even number of mirrored copies meets itself in either direction.
            float u = x * across;
            float v = y * down;
            uv[i] = new Vector2(u + (0.07f * MathF.Sin(v * MathF.PI)), v + (0.07f * MathF.Cos(u * MathF.PI)));
            float light = 0;
            int samples = 0;
            total[i] = 0.55f;
            for (int j = 0; j < 4; j++)
            {
                int column = (i % Side) + LandPainter.Beyond - (j % 2);
                int row = (i / Side) + LandPainter.Beyond - (j / 2);
                Land land = lands[(row * Stride) + column];
                if (land.IsUnknown || land.Surface < 0)
                {
                    total[i]++;
                    continue;
                }

                used |= 1u << land.Surface;
                weights[(land.Surface * points.Length) + i] += 1 - land.Haze;
                total[i] += land.Haze;
                light += land.Shade * (1 - land.Fog) * (1 + (land.Wave * 0.08f));
                samples++;
            }

            float value = samples > 0 ? light / samples : 1;
            colors[i] = new Color(value, value, value);
        }

        RenderingServer.CanvasItemSetDefaultTextureRepeat(item, RenderingServer.CanvasItemTextureRepeat.Mirror);
        RenderingServer.CanvasItemSetDefaultTextureFilter(item, RenderingServer.CanvasItemTextureFilter.LinearWithMipmaps);
        for (int surface = 0; surface < textures.Length; surface++)
        {
            if ((used & (1u << surface)) == 0)
            {
                continue;
            }

            // Source-over compositing with a running sum gives each of the four neighbours equal weight.
            for (int i = 0; i < points.Length; i++)
            {
                float weight = weights[(surface * points.Length) + i];
                total[i] += weight;
                colors[i].A = weight / total[i];
            }

            RenderingServer.CanvasItemAddTriangleArray(item, Faces, points, colors, uv, bones: default, weights: default, texture: textures[surface].GetRid(), count: -1);
        }
    }

    private static int[] Triangles()
    {
        List<int> faces = [];
        for (int y = 0; y < Side - 1; y++)
        {
            for (int x = 0; x < Side - 1; x++)
            {
                int i = (y * Side) + x;
                faces.AddRange([i, i + 1, i + Side, i + Side, i + 1, i + Side + 1]);
            }
        }

        return [.. faces];
    }
}
