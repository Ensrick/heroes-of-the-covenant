using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>A few words on a plate beside a tile: what an order would do there, or who is there.</summary>
/// <param name="Detail">Goes below, in smaller letters.</param>
internal sealed record MapNote(string Title, Color Color, string Detail = "")
{
    private const int TitleSize = 17;
    private const int DetailSize = 13;
    private const float DetailHeight = 18;
    private const float PointerSize = 7;
    private static readonly Vector2 Margin = new(12, 7);
    private static readonly StyleBoxFlat Plate = MakePlate();

    /// <summary>How large the plate is on the screen.</summary>
    public Vector2 Size => new Vector2(
        Math.Max(WidthOf(Title, TitleSize), Detail.Length == 0 ? 0 : WidthOf(Detail, DetailSize)), Detail.Length == 0 ? TitleSize + 4 : TitleSize + 4 + DetailHeight).Ceil() + (Margin * 2);

    private static Font Font => ThemeDB.FallbackFont;

    /// <summary>What a way means, for the end of the path on show.</summary>
    /// <param name="stages">How many steps are done at the end of each turn, this one first.</param>
    /// <param name="isUnderWay">Whether the army has this goal already, and goes on by itself.</param>
    public static MapNote Of(PlayerView view, TravelPlan plan, IReadOnlyList<int> stages, IReadOnlyCollection<Squad> marching, Danger danger, bool isUnderWay)
    {
        string time = stages.Count switch { 1 => "This turn", 2 => "Next turn", _ => $"Takes {stages.Count} turns" };

        // An army with a goal goes on by itself, but never into a battle.
        string order = plan.EndsInBattle && stages.Count == 1 ? isUnderWay ? "Right-click to attack" : "Right-click again to attack"
            : isUnderWay ? "On its way" : "Right-click again to go";
        if (plan.EndsInBattle)
        {
            string attack = $"Attack: {view.StrengthOf(marching)} against {view.StrengthOf(view.DefendersAt(plan.Path.Destination))}";
            return new MapNote(attack, Banner.ColorOf(danger), stages.Count == 1 ? order : $"{time}. {order}");
        }

        return view.ArmyAt(plan.Path.Destination) is not { } host ? new MapNote(view.IsExplored(plan.Path.Destination) ? time : $"{time}, or {(stages.Count > 2 ? "longer" : "later")}", Colors.White, order)
            : host.Squads.Count + marching.Count > view.Content.Rules.ArmyMaximumSquads ? new MapNote("Not enough room to join", Banner.ColorOf(Danger.Stronger))
            : new MapNote("Join this army", Colors.White, stages.Count == 1 ? order : $"{time}. {order}");
    }

    /// <param name="box">Where the plate goes, as large as <see cref="Size"/>.</param>
    /// <param name="about">What it is about. If the plate is above or below, it points there.</param>
    public void DrawOn(CanvasItem item, Rect2 box, Rect2 about)
    {
        item.DrawStyleBox(Plate, box);
        float middle = Math.Clamp(about.GetCenter().X, box.Position.X + (PointerSize * 2), box.End.X - (PointerSize * 2));
        if (box.End.Y <= about.Position.Y)
        {
            Point(box.End.Y, PointerSize);
        }
        else if (box.Position.Y >= about.End.Y)
        {
            Point(box.Position.Y, -PointerSize);
        }

        float foot = box.Position.Y + Margin.Y + TitleSize - 1;
        Write(Title, TitleSize, foot, Color);
        if (Detail.Length > 0)
        {
            Write(Detail, DetailSize, foot + DetailHeight, new Color("c9ced8"));
        }

        void Point(float edge, float far)
        {
            Vector2[] sides = [new(middle - PointerSize, edge), new(middle, edge + far), new(middle + PointerSize, edge)];

            // It covers the edge of the plate where it begins.
            Vector2 back = new(0, -Math.Sign(far) * 1.5f);
            item.DrawColoredPolygon([sides[0] + back, sides[1], sides[2] + back], Plate.BgColor);
            item.DrawPolyline(sides, Plate.BorderColor, 1.5f, antialiased: true);
        }

        void Write(string text, int size, float at, Color color) =>
            item.DrawString(Font, new Vector2(box.GetCenter().X - (WidthOf(text, size) / 2), at).Round(), text, fontSize: size, modulate: color);
    }

    private static float WidthOf(string text, int size) => Font.GetStringSize(text, fontSize: size).X;

    private static StyleBoxFlat MakePlate()
    {
        StyleBoxFlat plate = new() { BgColor = new Color("17181d"), BorderColor = new Color("a5854c"), ShadowColor = new Color(0, 0, 0, 0.35f), ShadowSize = 4 };
        plate.SetBorderWidthAll(1);
        plate.SetCornerRadiusAll(4);
        return plate;
    }
}
