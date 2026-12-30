using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>A few words on a plate beside a tile: what an order would do there, or who is there.</summary>
/// <param name="Color">That of the title and of what is expected.</param>
/// <param name="Detail">Goes at the foot, in smaller letters, in one or more lines.</param>
/// <param name="Expected">What the captains expect of a battle there, in one or more lines between the two.</param>
internal sealed record MapNote(string Title, Color Color, string Detail = "", string Expected = "")
{
    private const int TitleSize = 17;
    private const int DetailSize = 13;
    private const float DetailHeight = 18;
    private const float PointerSize = 7;

    /// <summary>A longer line goes on in the next one. With the largest text a plate has only half of the screen between the panels.</summary>
    private const float WidestLine = 320;
    private static readonly Vector2 Margin = new(12, 7);
    private static readonly Color Faint = new("c9ced8");
    private static readonly StyleBoxFlat Plate = MakePlate();

    /// <summary>How large the plate is on the screen.</summary>
    public Vector2 Size => new Vector2(
        Lines.Select(line => WidthOf(line.Text, DetailSize)).Append(WidthOf(Title, TitleSize)).Max(), TitleSize + 4 + (DetailHeight * Lines.Count())).Ceil() + (Margin * 2);

    /// <summary>All that goes below the title.</summary>
    private IEnumerable<(string Text, Color Color)> Lines =>
        ForecastText.Broken(Expected, WidestLine, line => WidthOf(line, DetailSize)).Split('\n').Select(line => (line, Color))
            .Concat(Detail.Split('\n').Select(line => (line, Faint))).Where(line => line.Item1.Length > 0);

    private static Font Font => ThemeDB.FallbackFont;

    /// <summary>What a way means, for the end of the path on show.</summary>
    /// <param name="stages">How many steps are done at the end of each turn, this one first.</param>
    /// <param name="forecast">What the captains expect of an attack at its end. Null as long as they are weighing it up.</param>
    /// <param name="isUnderWay">Whether the army has this goal already, and goes on by itself.</param>
    public static MapNote Of(PlayerView view, TravelPlan plan, IReadOnlyList<int> stages, IReadOnlyCollection<Squad> marching, Danger danger, Forecast? forecast, bool isUnderWay)
    {
        string time = stages.Count switch { 1 => "This turn", 2 => "Next turn", _ => $"Takes {stages.Count} turns" };

        // An army with a goal goes on by itself, but never into a battle.
        string order = plan.EndsInBattle && stages.Count == 1 ? isUnderWay ? "Right-click to attack" : "Right-click again to attack"
            : isUnderWay ? "On its way" : "Right-click again to go";
        if (plan.EndsAtGate && view.SiteAt(plan.Path.Destination) is { } home && view.IsAtPeace(home))
        {
            return new MapNote("Its lord lives in peace", Colors.White, stages.Count > 1 ? $"{time}. {order}" : plan.Steps > 0 ? order : "Your army is beside it");
        }

        if (plan.EndsAtGate)
        {
            string goOn = stages.Count > 1 ? $"{time}. {order}" : plan.Steps > 0 ? order : "Right-click again to besiege it";
            return new MapNote(CastleText.SiegeInShort(view, plan.Path.Destination), Banner.ColorOf(danger), view.SiteAt(plan.Path.Destination)?.Siege is null || plan.Steps > 0 ? goOn : "Your army waits beside it");
        }

        string seen = GuardText.ArmySeenAt(view, plan.Path.Destination);
        seen = seen.Length > 0 ? $"An army was there on turn {view.SeenOn(plan.Path.Destination)}:\n{seen}" : string.Empty;
        if (plan.EndsInBattle)
        {
            // The strength is only an estimate. What comes of the attack is the answer, so it is the title as soon as somebody knows it.
            string strength = $"{view.StrengthOf(marching)} against {view.StrengthOf(view.DefendersAt(plan.Path.Destination))}";
            (string title, string expected) = forecast is null ? ($"Attack: {strength}", ForecastText.Thinking) : ForecastText.InTwo(forecast);
            string[] details = [forecast is null ? string.Empty : $"Strength {strength}", SlotText.Share(view.SlotsAt(plan.Path.Destination), marching.Count), seen, stages.Count == 1 ? order : $"{time}. {order}"];
            return new MapNote(title, Banner.ColorOf(danger), string.Join('\n', details.Where(detail => detail.Length > 0)), expected);
        }

        return view.ArmyAt(plan.Path.Destination) is null ? new MapNote(view.IsExplored(plan.Path.Destination) ? time : $"{time}, or {(stages.Count > 2 ? "longer" : "later")}", Colors.White, seen.Length > 0 ? $"{seen}\n{order}" : order)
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
        foreach ((string text, Color color) in Lines)
        {
            foot += DetailHeight;
            Write(text, DetailSize, foot, color);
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
