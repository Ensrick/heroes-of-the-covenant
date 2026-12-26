using Covenant.Core.Campaigns;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>How much of the list at the left one sees at once, beside whatever else is open.</summary>
internal sealed partial class SmokeTest
{
    /// <summary>
    /// The open list takes all of the height that there is, and only what does not fit scrolls: in a small and in a large window, with the
    /// usual and with the largest text, beside the card of a town and without one.
    /// </summary>
    private async Task ReadTheListBesideTheCards()
    {
        await OpenALongList();
        Window window = main.GetTree().Root;
        Vector2I before = window.Size;

        // Where there are pictures all of them have the same size.
        foreach (Vector2I size in DisplayServer.GetName() == "headless" ? (Vector2I[])[new(1280, 720), new(1920, 1080)] : [before])
        {
            window.Size = size;
            await ReadIt($"{size.X} x {size.Y}", string.Empty);
            await WithTheLargestText(() => ReadIt($"{size.X} x {size.Y} with the largest text", "largest-"));
        }

        window.Size = before;
        await NextFrames();

        async Task ReadIt(string where, string pictures)
        {
            GameSession session = NewGame("Order");
            main.StartSession(session);
            await WaitUntil(() => main.HaveCaptainsAnswered);
            Site capital = session.HumanPlaces.Single();
            Army army = session.HumanArmies.Single();
            await LookAt(capital);
            Check(main.Place == capital && main.PlacePanel.Cards.Count() == capital.Defenders().Count, "the card of a town shows everybody who defends it");
            await CheckTheOpenList($"{where}, beside the card of a town", $"{pictures}list-beside-a-town");
            Check(main.PlacePanel.Cards.Count() == capital.Defenders().Count, "whoever has made room for the list is back when it is folded away");
            main.TurnList.Show([new TurnRow(TurnRowKind.Order, "The only one", string.Empty, null)]);
            await CheckTheOpenList($"{where}, beside the card of a town, with a single row", string.Empty, () =>
                Check(main.PlacePanel.Cards.Count() == capital.Defenders().Count, $"{where}: nobody makes room for a list that fits without it"));

            GridPoint outside = (await OpenTilesNear(session.Truth, capital.Position)).First();
            Arrange(session, () => army.Position = outside);
            await ClickOnArmy(outside);
            Check(main.Place is null && main.World.Selected == army, "only the army is selected");
            await CheckTheOpenList($"{where}, with an army selected", $"{pictures}list-beside-an-army");
            Arrange(session, () => army.Squads.AddRange(Enumerable.Range(0, 20).Select(_ => Squad.Fresh(session.Content, session.Truth.State.TakeId(), "base:archer", level: 1))));
            await ClickOnArmy(outside);
            await CheckTheOpenList($"{where}, with a large army selected", $"{pictures}list-beside-many");

            // The list remembers that somebody wanted to see all of it, until there is nothing in it. The next scene begins as a player does.
            main.TurnList.Show([]);
        }
    }

    /// <summary>
    /// A list of its own with more rows than usually show at once. Where it was folded away, one click opens all of it, and no row is lost
    /// to a line that asks for a second click. Where there is much room, it still ends with that line.
    /// </summary>
    private async Task OpenALongList()
    {
        const int Rows = 12;
        foreach (bool isFolded in (bool[])[true, false])
        {
            TurnList list = new() { FreeArea = () => new Rect2(8, 60, 600, isFolded ? 130 : 400), RoomMade = () => 0 };
            main.TurnList.GetParent().AddChild(list);
            list.Show([.. Enumerable.Range(1, Rows).Select(number => new TurnRow(TurnRowKind.Order, $"Row {number}", string.Empty, null))]);
            await NextFrames();
            Button? title = Find<Button>(list).SingleOrDefault(button => button.Text == $"To do: {Rows}");
            Check(title is not null == isFolded && RowsOf(list) < Rows, $"at first only a few of {Rows} rows show, not {RowsOf(list)}");
            title?.EmitSignal(BaseButton.SignalName.Pressed);
            await NextFrames();
            bool hasMore = Find<Button>(list).Any(button => button.Text.StartsWith("and ", StringComparison.Ordinal));
            Check(isFolded ? RowsOf(list) == Rows && !hasMore : RowsOf(list) < Rows && hasMore, $"{(isFolded ? "where the list was folded away, one click shows all" : "beside much room, a line says how many more there are than")} {RowsOf(list)} of {Rows} rows");
            list.QueueFree();
        }

        static int RowsOf(TurnList list) => Find<Button>(list).Count(button => button.Text.StartsWith("Row ", StringComparison.Ordinal));
    }

    /// <summary>Opens the whole list, reads it, and folds it away again if it was.</summary>
    /// <param name="whileOpen">What else is true as long as it is open.</param>
    private async Task CheckTheOpenList(string where, string picture, Action? whileOpen = null)
    {
        await SettleTheList();
        Button? title = ButtonIn("To do: ");
        if ((title ?? ButtonIn("and ")) is { } more)
        {
            await Click(more.GetGlobalRect().GetCenter());
            await SettleTheList();
        }

        if (picture.Length > 0)
        {
            await Photograph(picture);
        }

        whileOpen?.Invoke();
        ScrollContainer scroll = Find<ScrollContainer>(main.TurnList).Single();
        (Rect2 list, Rect2 free, Rect2 seen) = (main.TurnList.GetGlobalRect(), main.TurnList.FreeArea(), scroll.GetGlobalRect());
        Button[] rows = [.. Find<Button>(scroll)];
        int inSight = rows.Count(row => seen.Grow(1).Encloses(row.GetGlobalRect()));
        Check(main.TurnList.Visible && free.Grow(1).Encloses(list), $"{where}: the list at {list} stays in the free part of the screen at {free}");
        Check(rows.Length == main.TurnList.Rows.Count, $"{where}: all {main.TurnList.Rows.Count} rows are in the open list, not {rows.Length}");
        Check(inSight == rows.Length || free.End.Y - list.End.Y < 2, $"{where}: the list ends at {list.End.Y} and leaves nothing free down to {free.End.Y} while only {inSight} of {rows.Length} rows are in sight");
        Check(inSight >= Math.Min(4, rows.Length), $"{where}: one sees at least four rows at once, not {inSight} in a room of {seen.Size.Y}");
        if (title is not null)
        {
            await Click(ButtonIn("To do: ")!.GetGlobalRect().GetCenter());
            await SettleTheList();
        }

        Button? ButtonIn(string start) => Find<Button>(main.TurnList).SingleOrDefault(button => button.IsVisibleInTree() && button.Text.StartsWith(start, StringComparison.Ordinal));
    }

    /// <summary>The panels need a few pictures to make room for each other.</summary>
    private async Task SettleTheList()
    {
        for (int time = 0; time < 3; time++)
        {
            await NextFrames();
        }
    }
}
