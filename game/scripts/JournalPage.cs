using Covenant.Core.Campaigns;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>
/// What has happened to the player, the last turn first and each turn from its beginning: the stories that the map tells, and
/// the chronicle that every game writes by itself.
/// </summary>
internal sealed partial class JournalPage : VBoxContainer
{
    private const int TurnWidth = 74;

    /// <param name="stories">What the map tells.</param>
    /// <param name="show">Shows a tile on the map.</param>
    /// <param name="width">Long sentences need fewer lines on a wide page.</param>
    public JournalPage(GameSession session, IEnumerable<(int Turn, string Name, string Text)> stories, Action<GridPoint> show, float width)
    {
        CustomMinimumSize = new Vector2(width, 0);
        AddThemeConstantOverride("separation", 7);
        Chronicle chronicle = session.View.State.Players[session.HumanPlayer].Chronicle;
        ILookup<int, (int Turn, string Name, string Text)> told = stories.ToLookup(story => story.Turn);
        ILookup<int, ChronicleEntry> written = chronicle.Entries.ToLookup(entry => entry.Turn);
        foreach (int turn in told.Select(group => group.Key).Union(written.Select(group => group.Key)).OrderDescending())
        {
            VBoxContainer lines = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            lines.AddThemeConstantOverride("separation", 3);
            foreach ((_, string name, string text) in told[turn])
            {
                lines.AddChild(new StoryLine(SignShape.Spells, name, Widgets.Gilt));

                // Below its name, not below the sign.
                MarginContainer below = new();
                below.AddThemeConstantOverride("margin_left", StoryLine.TextBegins);
                below.AddChild(new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart });
                lines.AddChild(below);
            }

            foreach (ChronicleEntry entry in written[turn])
            {
                lines.AddChild(new StoryLine(ChronicleText.SignOf(entry), ChronicleText.Tell(session, entry), ChronicleText.ColorOf(entry), entry.Places is [{ } place, ..] ? () => show(place.Position) : null));
            }

            HBoxContainer row = new();
            row.AddThemeConstantOverride("separation", 6);
            row.AddChild(TurnLabel(turn));
            row.AddChild(lines);
            AddChild(row);
        }

        // Right after loading such a game, nothing is written down yet.
        int since = chronicle.Since == 0 ? session.View.State.Turn : chronicle.Since;
        if (since > 1)
        {
            AddChild(Note($"This game was begun with an older version, which wrote nothing down before turn {since}."));
        }
        else if (GetChildCount() == 0)
        {
            AddChild(Note("Nothing worth telling has happened yet."));
        }
    }

    internal static Label TurnLabel(int turn)
    {
        Label label = new() { Text = $"Turn {turn}", CustomMinimumSize = new Vector2(TurnWidth, 0), SizeFlagsVertical = SizeFlags.ShrinkBegin };
        label.AddThemeColorOverride("font_color", Widgets.Gilt);
        return label;
    }

    private static Label Note(string text) => new() { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart, HorizontalAlignment = HorizontalAlignment.Center };
}
