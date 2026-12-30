namespace Covenant.Content;

/// <summary>Frames lie in rows, from left to right. The last row can end early.</summary>
public sealed record SceneryAtlas(string File, IReadOnlyList<int> Cell, int Columns, int Rows, int Frames, IReadOnlyList<float> Pivot);

/// <summary>The pivot of the frame stands at Centre on the picture of the place, in pixels of that picture.</summary>
public sealed record SceneryPart(int FromTier, IReadOnlyList<float> Centre, int InitialCell, int CellsPerSecond, float SizePixels);

/// <summary>One still picture per tier of a place on the map. All moving parts share one sheet.</summary>
/// <param name="Atlas">Null if nothing moves in it.</param>
/// <param name="GrownBy">Each of these buildings that stands there shows the next tier. Without any it stays the first.</param>
/// <param name="Culture">Only for places that this culture has built. Null for those of everybody without a picture of their own.</param>
/// <param name="Terrains">Only for places on one of these terrains or close to it. Null for all others.</param>
/// <param name="WidthPixels">The width of the first picture without transparent margins. By default the whole canvas counts. It does nothing beside <paramref name="PixelsPerMetre"/>.</param>
/// <param name="PixelsPerMetre">How fine the picture is, so that everything on the map can have the same scale. Null fits it to the usual width of such a place.</param>
/// <param name="Road">Where a road comes to an end at the picture, in pixels of the canvas. The rest of it is painted. Null leads it on to the middle, under all walls.</param>
public sealed record SceneryDef(
    string Place, IReadOnlyList<int> Canvas, IReadOnlyList<float> Pivot, IReadOnlyDictionary<int, string> Tiers, int Fps = 0, SceneryAtlas? Atlas = null,
    IReadOnlyList<SceneryPart>? Parts = null, IReadOnlyList<string>? GrownBy = null, string? Culture = null, int? WidthPixels = null,
    IReadOnlyList<string>? Terrains = null, float? PixelsPerMetre = null, IReadOnlyList<float>? Road = null)
{
    /// <summary>The largest tier with a picture that the buildings of a place have reached.</summary>
    public int TierWith(IReadOnlyCollection<string>? buildings)
    {
        int reached = 1 + (buildings is null ? 0 : (GrownBy ?? []).Count(buildings.Contains));
        return Tiers.Keys.Where(tier => tier <= reached).Max();
    }

    /// <summary>All parts step together, even if one crosses several cells in a step and another takes several steps per cell.</summary>
    /// <param name="phase">Where this place begins in the loop, in eighths, from 0 to 7.</param>
    public int FrameAt(SceneryPart part, double seconds, int phase = 0)
    {
        double step = Math.Floor(seconds * Fps);
        int frames = Atlas!.Frames;
        int offset = phase * frames / 8;
        return (int)((part.InitialCell + offset + Math.Floor(step * part.CellsPerSecond / Fps)) % frames);
    }
}
