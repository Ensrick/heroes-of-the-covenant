using Godot;

namespace Covenant.Game;

/// <summary>What a new player has to know, on one page. The keys and mouse buttons are explained by <see cref="Controls"/>.</summary>
internal static class HowToPlay
{
    /// <summary>What the page is called, and the button that opens it.</summary>
    public const string Title = "How to play";

    /// <summary>With the largest text there is just enough room for it, and otherwise the page needs no scrolling.</summary>
    private const int Width = 720;

    private static readonly (string About, string Text)[] Paragraphs =
    [
        ("How to win", "You win when no rival is left. A rival is out of the game without an army and without a town whose people join them. The line with the red flag at the left says what comes next."),
        ("Your turn", "Send your armies, build in your towns and recruit. Every town raises one squad per turn. A click on a recruit or a double click on a squad shows all about it. The list at the left says what is left to do, and Space ends the turn."),
        ("Take places", "Right-click a place to see the path of your army, and again to go. One sword beside its name means an easy victory, three a defeat. Begin with small places: many defend a village."),
        ("Towns", "Double-click a town to enter it. Buildings bring gold, goods, troops, spells, guards, weapons, and creatures for your Great Temples. A click on a dark one makes it your goal."),
        ("Gold and goods", "Armies need food, drink, armaments and crystal. What is missing is bought with your gold, and what is left over is sold. Armies need less while they stay at a place of yours."),
        ("Followers", "More places bring more followers to your villages. They work, guard and become recruits. Mercenaries take none: send an army to them on the map."),
        ("Champions", "They learn skills at new levels and schools. Some lead, some steal, mages cast what their town knows. The fallen are dead, or injured if you win. A temple of their faith revives them."),
        ("Battles", "Lead them, or let the computer do it. Left-click squads, and right-click to send them. Space stops the time. The fewer fight, the faster they learn."),
    ];

    /// <summary>All of it below each other, which can be scrolled if the screen is too small.</summary>
    public static Control Show()
    {
        VBoxContainer column = new();
        column.AddThemeConstantOverride("separation", 2);
        foreach ((string about, string text) in Paragraphs)
        {
            column.AddChild(Widgets.Heading(20, about));
            column.AddChild(new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(Width, 0) });
            column.AddChild(new Control { CustomMinimumSize = new Vector2(0, 6) });
        }

        return Widgets.Scroll(column);
    }
}
