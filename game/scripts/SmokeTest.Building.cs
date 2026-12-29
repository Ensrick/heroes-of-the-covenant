using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>Buildings take their time, and several can be under way at once.</summary>
internal sealed partial class SmokeTest
{
    /// <summary>What is under way at a place stands at once, for whoever wants to see something else than how it is built.</summary>
    private static void LetItStand(GameSession session, Site place) => Arrange(session, () =>
    {
        place.Buildings.AddRange(place.UnderWay.Select(work => work.Building).OfType<string>());
        place.UnderWay.Clear();
    });

    /// <summary>
    /// Builds three things at once in the capital, from the list and in the picture, calls one of them off and begins it again.
    /// The town, the list at the left and the news say when each of them stands, and it stands when they said so.
    /// </summary>
    /// <param name="pictures">What the names of the pictures begin with.</param>
    private async Task BuildSeveralThings(string pictures)
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        await WaitUntil(() => main.IsPlayersTurn);
        Campaign campaign = session.Truth;
        Player player = campaign.State.Players[session.HumanPlayer];
        Site capital = session.HumanPlaces.Single();
        TownScreen town = main.TownScreen;
        (BuildingDef yard, BuildingDef house, BuildingDef tower, BuildingDef library) = (Building("practice-yard"), Building("counting-house"), Building("mages-tower"), Building("library"));
        (string build, string underWay) = ($"Build: {capital.Name}", $"Being built: {capital.Name}");
        Arrange(session, () => GiveGold(session, 2000));
        await LookAt(capital);
        Check(Row(build) is not null && Row(underWay) is null, $"where nobody builds, the list says that somebody could: {Listed()}");
        await Choose("Enter town");
        Check(town.UnderWay.Count == 0 && WordsIn(town).Any(words => words.EndsWith("Nothing is being built.", StringComparison.Ordinal)), "the town says that nothing is under way");

        // Before anybody clicks, everything says what it costs and how long it takes.
        await ShowThePicture();
        foreach (IGrouping<string, BuildingDef> district in campaign.BuildingsFor(capital).GroupBy(building => building.District))
        {
            await Choose(session.Content.Districts[district.Key].Name);
            Check(district.Where(building => !capital.Buildings.Contains(building.Id)).All(building => WordsOf(building).Split('\n').Contains(ConstructionText.CostOf(building.Price, building.Turns))),
                $"every building of '{district.Key}' says its price and its turns: {string.Join(" | ", district.Select(WordsOf))}");
        }

        await ShowDistrictOf(house);
        await Photograph($"{pictures}town-idle");

        // One from the list, one in the picture, and one more from the list, all in the same turn.
        await ShowDistrictOf(yard);
        await Choose(yard.Name);
        Check(player.Gold == 2000 - yard.Price && !capital.Buildings.Contains(yard.Id) && WordsOf(yard).StartsWith("1 turn left\n", StringComparison.Ordinal), $"it is paid for and under way, not \"{WordsOf(yard)}\"");
        await ShowThePicture();
        await ShowDistrictOf(house);
        Vector2 plot = town.PlotOnScreen(house.Id);
        await Click(plot);
        Check(town.Picture.Plate == $"{house.Name}\n{house.Price} gold, {house.Turns} turns\nClick again to build", $"the plate says what it takes, not \"{town.Picture.Plate}\"");
        await Click(plot);
        Check(player.Gold == 2000 - yard.Price - house.Price && WordsOf(house).StartsWith($"{house.Turns} turns left\n", StringComparison.Ordinal), $"another one begins in the same turn, not \"{WordsOf(house)}\"");
        await ShowDistrictOf(tower);
        await Choose(tower.Name);
        Check(capital.UnderWay.Select(work => work.Building).SequenceEqual([yard.Id, house.Id, tower.Id]), "and a third one");
        string waits = $"First: {tower.Name} ({tower.Turns}\u00a0turns)\n";
        Check(WordsOf(library).StartsWith(waits, StringComparison.Ordinal) && WordsOf(Building("tamers")).StartsWith(waits, StringComparison.Ordinal),
            $"what needs one of them says how long it still waits for it, not \"{WordsOf(library)}\" and \"{WordsOf(Building("tamers"))}\"");
        Check(town.UnderWay.Select(line => line.Text).SequenceEqual([$"{yard.Name} in 1 turn", $"{house.Name} in {house.Turns} turns", $"{tower.Name} in {tower.Turns} turns"]),
            $"the town lists what is under way: {string.Join(" | ", town.UnderWay.Select(line => line.Text))}");
        CheckNotesOf(town.Picture, 3);
        await Photograph($"{pictures}town-under-way");

        // Whoever waits for it says when they can join, and the list of recruits still needs no scrolling.
        await Open(TownPart.Recruit);
        UnitDef mage = campaign.RecruitsAt(capital).First(unit => unit.District == tower.District);
        Check(ButtonNamed(TitleOf(mage, capital)).Text.Contains($"\ncan join in {tower.Turns} turns\n", StringComparison.Ordinal), $"the card says when they can join, not \"{ButtonNamed(TitleOf(mage, capital)).Text}\"");
        Check(main.GetViewport().GetVisibleRect().Size.Y < LargeScreen || !town.Strip.GetVScrollBar().Visible, "on a large screen all recruits are still in sight at once");
        await ShowThePicture();

        // A click on a line leads to the building, and one on its card asks before anything is lost.
        await Click(town.UnderWay[1].GetGlobalRect().GetCenter());
        Check(town.Marked?.Text == house.Name && town.Picture.Plate == $"{house.Name}\n{house.Turns} turns left\nClick again to call off", $"the line leads to the building, not to \"{town.Picture.Plate}\"");
        await Choose(house.Name);
        Check(main.Dialog.Visible && WordsInDialog().Any(words => words.Contains($"All of the {house.Price} gold comes back", StringComparison.Ordinal)), $"the game asks first, not \"{string.Join(" | ", WordsInDialog())}\"");
        await Photograph($"{pictures}town-call-off");
        await Choose("Call it off");
        Check(player.Gold == 2000 - yard.Price - tower.Price && capital.UnderWay.Count == 2 && WordsOf(house).StartsWith($"{house.Price} gold, ", StringComparison.Ordinal), "all of the gold is back in the same turn");
        await Choose(house.Name);
        await Press(Key.Escape);
        Check(Row(build) is null && Row(underWay)?.Detail == $"{yard.Name} in 1,\n{house.Name} in {house.Turns},\n{tower.Name} in {tower.Turns} turns", $"the list says what is under way and asks for nothing more: {Listed()}");
        await Photograph($"{pictures}under-way");

        // Each stands when it said so, and the news lead to it.
        int begun = campaign.State.Turn;
        foreach (BuildingDef building in (BuildingDef[])[yard, house, tower])
        {
            while (!capital.Buildings.Contains(building.Id))
            {
                await EndTurn();
            }

            Check(campaign.State.Turn == begun + building.Turns, $"{building.Name} stands on turn {begun + building.Turns}, not {campaign.State.Turn}");
            string news = $"Built: {building.Name}";
            Check(Row(news)?.Detail.Split('\n')[0] == $"At {capital.Name}" && main.Message.Contains($"{news}, at {capital.Name}.", StringComparison.Ordinal), $"the news say that {building.Name} stands: \"{main.Message}\" and {Listed()}");
            await Photograph($"{pictures}built-{building.Id.Split(':')[^1]}");
            Row(news)!.Pressed!();
            await NextFrames();
            Check(town.Town == capital && town.Marked?.Text == building.Name && WordsOf(building).StartsWith("built\n", StringComparison.Ordinal), $"a click on the news leads to it, not to '{town.Marked?.Text}'");
            await Press(Key.Escape);
        }

        // Nobody builds now. Whoever wants to keep the gold puts the line away.
        Check(Row(build) is not null && Row(underWay) is null, $"the list is as it was before: {Listed()}");
        Row(build)!.Hide!();
        Check(Row(build) is null, "and the player can put that away");

        // Two that stand since the same turn share one line, in which both can be read, and what can begin now below them.
        (BuildingDef market, BuildingDef brewery) = (Building("market"), Building("brewery"));
        Arrange(session, () => capital.UnderWay.AddRange(
            ((BuildingDef[])[market, brewery]).Select(building => new Construction(building.Id, campaign.State.Turn, campaign.State.Turn + 1, building.Price))));
        await EndTurn();
        string opened = string.Join(", ", campaign.OffersAt(capital).Where(building => building.After == market.Id || building.After == brewery.Id).Select(building => building.Name));
        Check(opened.Contains(", ", StringComparison.Ordinal) && Row($"Built: {capital.Name}")?.Detail == $"{market.Name}, {brewery.Name}\nOpens: {opened}" && main.Message.Contains($"Built: {market.Name}, {brewery.Name}, at {capital.Name}.", StringComparison.Ordinal),
            $"both of them are in the news: \"{main.Message}\" and {Listed()}");
        await Photograph($"{pictures}built-two");

        // Somebody with much gold begins everything at once. Every plot still says how long it takes, and the list tells the rest in its last line.
        Arrange(session, () => GiveGold(session, 5000));
        BuildingDef[] all = [.. campaign.OffersAt(capital)];
        foreach (BuildingDef building in all)
        {
            Check(session.Execute(new ConstructBuilding(capital.Id, building.Id)).IsDone, $"{building.Name} can begin beside all others");
        }

        await LookAt(capital);
        await Choose("Enter town");
        await ShowThePicture();
        Check(all.Length > 4 && player.Gold == 5000 - all.Sum(building => building.Price) && town.UnderWay.Count == 4 && town.UnderWay[^1].Text == $"and {all.Length - 3} more",
            $"the town lists {all.Length} buildings under way: {string.Join(" | ", town.UnderWay.Select(line => line.Text))}");
        CheckNotesOf(town.Picture, all.Length);

        // The time stands at the end of a line, so it is the first thing that would be cut off. The explanation always has all of it.
        Button first = town.UnderWay[0];
        float room = first.Size.X - first.GetThemeStylebox("normal").GetMinimumSize().X;
        foreach (BuildingDef building in session.Content.Buildings.Values)
        {
            string text = town.LineFor(first, building.Name, building.Turns);
            Check(WidthOf(first, text) <= room && text.StartsWith($"{building.Name} in {building.Turns}", StringComparison.Ordinal), $"\"{text}\" is not cut off in the list of what is under way");
        }

        Check(town.UnderWay.SkipLast(1).All(line => line.TooltipText.Split('\n')[0].StartsWith(line.Text, StringComparison.Ordinal)), "and the explanation of a line begins with the same words");

        await Photograph($"{pictures}town-all-under-way");
        await Press(Key.Escape);

        BuildingDef Building(string id) => session.Content.Buildings[$"base:{id}"];

        string WordsOf(BuildingDef building) => Find<Button>(town).OfType<BuildingCard>().Single(card => card.Text == building.Name).Words;

        TurnRow? Row(string text) => main.TurnList.Rows.FirstOrDefault(row => row.Text == text);

        string Listed() => string.Join(" | ", main.TurnList.Rows.Select(row => $"{row.Text}: {row.Detail}"));

        async Task ShowDistrictOf(BuildingDef building)
        {
            await ShowThePicture();
            await Choose(session.Content.Districts[building.District].Name);
        }

        // On a low screen the names of the districts are only there while the picture has its turn.
        async Task ShowThePicture()
        {
            if (town.TabOf(TownPart.Picture) is { ButtonPressed: false } tab && tab.IsVisibleInTree())
            {
                await Open(TownPart.Picture);
            }
        }
    }

    /// <summary>The small signs of what is being built can all be read: none lies on another one, on the name of a district, or outside.</summary>
    private static void CheckNotesOf(TownPicture picture, int count)
    {
        (string Text, Rect2 Place)[] notes = [.. picture.Notes];
        Check(notes.Length == count && notes.All(note => note.Text.EndsWith(" left", StringComparison.Ordinal)), $"every plot says how long it takes: {string.Join(" | ", notes)}");
        foreach ((string text, Rect2 place) in notes)
        {
            Check(picture.GetGlobalRect().Encloses(place) && notes.Count(other => other.Place.Intersects(place)) == 1 && !picture.Names.Any(name => name.GetGlobalRect().Intersects(place)),
                $"'{text}' at {place} can be read, beside {string.Join(" | ", notes)} and {string.Join(" | ", picture.Names.Select(name => (name.Text, name.GetGlobalRect())))}");
        }
    }
}
