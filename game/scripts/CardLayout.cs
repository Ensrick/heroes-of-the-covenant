using Godot;

namespace Covenant.Game;

/// <summary>
/// How large the cards of the squads are in a battle: as large as there is room for all of them. That is decided once for the
/// whole battle, whoever is selected, so that neither they nor the field ever change their size.
/// </summary>
/// <param name="Card">The size of one of them.</param>
/// <param name="Columns">How many stand beside each other.</param>
/// <param name="Rows">How many rows are in sight.</param>
internal readonly record struct CardLayout(Vector2 Card, int Columns, int Rows)
{
    /// <summary>So many cards of a side are in sight at once. Everybody else scrolls, so that nobody becomes too small to be known.</summary>
    public const int Most = 16;

    /// <summary>Between two cards.</summary>
    public const float Gap = 3;

    /// <summary>Between the cards and the frame around them.</summary>
    public const float Margin = 7;

    /// <summary>Beside the orders there have to be so many points for the cards of a side. Otherwise they stand above the orders.</summary>
    private const float LeastBeside = 240;

    /// <summary>How wide a card is for its height, and how wide it becomes at most.</summary>
    private const float Shape = 0.74f;
    private const float Widest = 84;

    /// <summary>With little room a card lies on the next one, but at least this part of it is seen.</summary>
    private const float LeastSeen = 0.65f;

    /// <summary>The part of the screen that one row, or several, may take from the field.</summary>
    private const float OneRow = 0.165f;
    private const float MoreRows = 0.24f;
    private const float MoreRowsBeside = 0.18f;

    public float Height => (Rows * (Card.Y + Gap)) - Gap;

    /// <summary>What they need so that none lies on another one.</summary>
    public float Width => (Columns * (Card.X + Gap)) - Gap;

    /// <summary>Whether there is room for the cards of both sides beside the orders, where they take nothing away from the field.</summary>
    /// <param name="beside">The room between the orders and the edge of the screen.</param>
    public static bool FitsBeside(float beside) => beside >= LeastBeside;

    /// <param name="count">Of the squads on that side, or <see cref="Most"/> if there are more.</param>
    /// <param name="width">What the cards of the side get at least.</param>
    /// <param name="height">What the bars leave them in any case. Several rows can take more.</param>
    /// <param name="screen">How high all of it is.</param>
    public static CardLayout For(int count, float width, float height, float screen, bool isBeside)
    {
        (float best, CardLayout found) = (0, default);
        for (int rows = 1; rows <= Math.Clamp(count, 1, 3); rows++)
        {
            int columns = Math.Max(1, (count + rows - 1) / rows);
            float most = (screen * (rows == 1 ? OneRow : isBeside ? MoreRowsBeside : MoreRows)) - (isBeside ? 2 * Margin : 2 * Gap);
            foreach (float high in (float[])[height, Math.Max(height, most)])
            {
                float wide = Math.Min(Widest, Shape * (high - ((rows - 1) * Gap)) / rows);
                float fitting = (width - ((columns - 1) * Gap)) / columns;
                if (wide > fitting)
                {
                    wide = Math.Max(fitting, Math.Min(wide, width / (1 + (LeastSeen * (columns - 1)))));
                }

                // A card counts for less if a part of it is hidden, or if the field has to become smaller for it.
                float seen = columns == 1 ? 1 : Math.Min(1, (width - wide) / (columns - 1) / wide);
                float value = wide * (0.4f + (0.6f * seen)) * (high > height ? 0.93f : 1);
                if (value > best)
                {
                    (best, found) = (value, new CardLayout(new Vector2(wide, wide / Shape).Floor(), columns, rows));
                }
            }
        }

        return found;
    }
}
