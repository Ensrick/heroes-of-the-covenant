using Godot;

namespace Covenant.Game;

/// <summary>
/// Lists of cards in rows. Two rows are in sight at most, and everybody after them scrolls, so that an army of any size takes as
/// much of the screen as one of twelve squads, with cards of the same size.
/// </summary>
internal static class CardRows
{
    public const int InSight = 2;

    /// <summary>Between two cards.</summary>
    public const int Gap = 4;

    /// <summary>A list for these cards, which stand in rows of so many.</summary>
    public static ScrollContainer Of(GridContainer cards)
    {
        cards.AddThemeConstantOverride("h_separation", Gap);
        cards.AddThemeConstantOverride("v_separation", Gap);
        return Widgets.Scroll(cards);
    }

    /// <summary>Whether so many cards need more rows than are in sight.</summary>
    public static bool AreLong(int count, int columns, int inSight = InSight) => count > inSight * columns;

    /// <summary>Makes a list as high as its rows, or as those that are in sight.</summary>
    /// <param name="height">Of a card.</param>
    /// <param name="inSight">How many rows are in sight at most.</param>
    public static void Fit(ScrollContainer list, int count, int columns, float height, int inSight = InSight)
    {
        int rows = Math.Min(inSight, (count + columns - 1) / columns);
        list.CustomMinimumSize = new Vector2(0, Math.Max(0, (rows * (height + Gap)) - Gap));
        list.VerticalScrollMode = AreLong(count, columns, inSight) ? ScrollContainer.ScrollMode.Auto : ScrollContainer.ScrollMode.Disabled;
    }
}
