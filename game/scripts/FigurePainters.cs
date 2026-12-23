using Godot;

namespace Covenant.Game;

/// <summary>
/// Paints the people of a large battle on several threads. Each of them paints a part of the row with a brush of its own, and
/// the parts go to the picture one after the other. So whoever comes later in the row covers those before, as with one brush.
/// </summary>
internal sealed class FigurePainters
{
    /// <summary>For fewer people than this another thread is not worth it.</summary>
    private const int LeastOfEach = 30;
    private readonly (Brush Brush, FigureModel Model)[] _painters = [.. Enumerable.Range(0, Math.Clamp(System.Environment.ProcessorCount / 2, 1, 4)).Select(_ => Painter())];

    /// <param name="count">How many there are to paint.</param>
    /// <param name="outline">See <see cref="FigureModel.Outline"/>.</param>
    /// <param name="paint">Paints the one with this number. It runs on several threads, so it may only change the brush and the model.</param>
    public void Draw(CanvasItem item, int count, float outline, Action<int, Brush, FigureModel> paint)
    {
        int parts = Math.Clamp(count / LeastOfEach, 1, _painters.Length);
        Parallel.For(0, parts, part =>
        {
            (Brush brush, FigureModel model) = _painters[part];
            brush.Clear();
            model.Outline = outline;
            for (int number = count * part / parts; number < count * (part + 1) / parts; number++)
            {
                paint(number, brush, model);
            }
        });
        foreach ((Brush brush, _) in _painters[..parts])
        {
            brush.DrawOn(item);
        }
    }

    private static (Brush Brush, FigureModel Model) Painter()
    {
        Brush brush = new();
        return (brush, new FigureModel(brush));
    }
}
