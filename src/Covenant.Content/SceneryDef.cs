namespace Covenant.Content;

/// <summary>Frames lie in rows, from left to right. The last row can end early.</summary>
public sealed record SceneryAtlas(string File, IReadOnlyList<int> Cell, int Columns, int Rows, int Frames, IReadOnlyList<float> Pivot);

/// <summary>The pivot of the frame stands at Centre on the picture of the place, in pixels of that picture.</summary>
public sealed record SceneryPart(int FromTier, IReadOnlyList<float> Centre, int InitialCell, int CellsPerSecond, float SizePixels);

/// <summary>One still picture per tier of a place on the map. All moving parts share one sheet.</summary>
/// <param name="WidthPixels">The width of the first picture without transparent margins. By default the whole canvas counts.</param>
public sealed record SceneryDef(
    string Place, IReadOnlyList<int> Canvas, IReadOnlyList<float> Pivot, int Fps, SceneryAtlas Atlas, IReadOnlyList<SceneryPart> Parts,
    IReadOnlyDictionary<int, string> Tiers, int? WidthPixels = null)
{
    /// <summary>All parts step together, even if one crosses several cells in a step and another takes several steps per cell.</summary>
    /// <param name="phase">Where this place begins in the loop, in eighths, from 0 to 7.</param>
    public int FrameAt(SceneryPart part, double seconds, int phase = 0)
    {
        double step = Math.Floor(seconds * Fps);
        int offset = phase * Atlas.Frames / 8;
        return (int)((part.InitialCell + offset + Math.Floor(step * part.CellsPerSecond / Fps)) % Atlas.Frames);
    }
}
