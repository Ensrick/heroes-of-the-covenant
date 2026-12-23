using Covenant.Core.Campaigns;
using Godot;

namespace Covenant.Game;

/// <summary>What the last window of a game shows below its words: the last picture, a few numbers, and what will be remembered.</summary>
internal sealed partial class EndPage : VBoxContainer
{
    /// <summary>What else the window needs, so that all of it shows at once on a usual screen.</summary>
    private const float RoomForOthers = 530;
    private const float LowestPicture = 100;

    /// <summary>With the largest text, one more line of words has to fit above it.</summary>
    private const float LowestPictureOfALoss = 80;
    private const float HighestPicture = 240;

    /// <param name="besides">What the words above tell already.</param>
    /// <param name="screen">How much room there is.</param>
    public EndPage(GameSession session, EndPicture picture, ChronicleEntry? besides, Vector2 screen)
    {
        AddThemeConstantOverride("separation", 8);
        CustomMinimumSize = new Vector2(Math.Min(700, screen.X - 60), 0);
        picture.CustomMinimumSize = new Vector2(0, Math.Clamp(screen.Y - RoomForOthers, besides is null ? LowestPicture : LowestPictureOfALoss, HighestPicture));
        AddChild(picture);

        Chronicle chronicle = session.View.State.Players[session.HumanPlayer].Chronicle;
        HBoxContainer numbers = new();
        numbers.AddChild(Number(session.View.State.Turn, session.View.State.Turn == 1 ? "turn" : "turns", string.Empty));
        numbers.AddChild(Number(chronicle.BattlesWon, chronicle.BattlesWon == 1 ? "battle won" : "battles won", string.Empty));
        numbers.AddChild(Number(chronicle.BattlesLost, chronicle.BattlesLost == 1 ? "battle lost" : "battles lost", string.Empty));
        numbers.AddChild(Number(chronicle.MostPlaces, chronicle.MostPlaces == 1 ? "place held" : "places held", "The most towns, temples, villages and hamlets that you had at the same time."));
        numbers.AddChild(Number(
            chronicle.StrongestArmy?.Strength ?? 0, "strongest army", chronicle.StrongestArmy is { } army ? $"The strength of the strongest army that you ever had. It had {army.Squads} squads." : string.Empty));
        AddChild(numbers);
        if (chronicle.Since > 1)
        {
            AddChild(new Label { Text = $"All but the turns are counted since turn {chronicle.Since}.", HorizontalAlignment = HorizontalAlignment.Center });
        }

        VBoxContainer lines = new();
        lines.AddThemeConstantOverride("separation", 3);
        foreach (ChronicleEntry entry in chronicle.Highlights(besides))
        {
            HBoxContainer line = new();
            line.AddThemeConstantOverride("separation", 6);
            line.AddChild(JournalPage.TurnLabel(entry.Turn));
            line.AddChild(new StoryLine(ChronicleText.SignOf(entry), ChronicleText.Sum(session, entry), ChronicleText.ColorOf(entry)) { SizeFlagsHorizontal = SizeFlags.ExpandFill });
            lines.AddChild(line);
        }

        AddChild(lines);
    }

    /// <summary>A large number above what it counts.</summary>
    private static VBoxContainer Number(int number, string what, string explanation)
    {
        VBoxContainer both = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill, TooltipText = explanation, MouseFilter = MouseFilterEnum.Pass };
        both.AddThemeConstantOverride("separation", -4);
        Label large = Widgets.Heading(26, $"{number}");
        Label small = new() { Text = what, HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
        large.HorizontalAlignment = HorizontalAlignment.Center;
        large.MouseFilter = MouseFilterEnum.Ignore;
        small.AddThemeFontSizeOverride("font_size", 14);
        both.AddChild(large);
        both.AddChild(small);
        return both;
    }
}
