using System.Globalization;
using System.Text.RegularExpressions;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>Cards and windows that say what is missing, what something costs, and where it goes on.</summary>
internal sealed partial class SmokeTest
{
    /// <param name="pictures">What the names of the pictures begin with.</param>
    private async Task ReadWhatIsMissing(string pictures)
    {
        await FollowTheDarkCards(pictures);
        await ReadBesideThePanels(pictures);
    }

    /// <summary>
    /// The dark card of a recruit leads to the building that they need, or to the first one that has to stand before it: in the
    /// town itself, from the window on the map, and from a village, whose recruits need a building in a town.
    /// </summary>
    private async Task FollowTheDarkCards(string pictures)
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        await WaitUntil(() => main.IsPlayersTurn);
        Campaign campaign = session.Truth;
        Site capital = session.HumanPlaces.Single();
        Site village = campaign.State.Sites.First(site => campaign.PlaceOf(site).Kind == PlaceKind.Village);
        Site small = new() { Id = "small-town", Place = "base:town", Name = "Small town", Position = StepsFrom(campaign, capital.Position).First(), Owner = session.HumanPlayer, Guards = [], Buildings = [] };
        Arrange(session, () =>
        {
            village.Owner = session.HumanPlayer;
            LeaveUndefended(village);
        });
        BuildingDef lodge = session.Content.Buildings["base:rangers-lodge"];
        BuildingDef circle = session.Content.Buildings["base:great-circle"];
        BuildingDef tower = session.Content.Buildings["base:mages-tower"];
        UnitDef shooter = campaign.RecruitsAt(capital).First(unit => unit.Building == lodge.Id);
        UnitDef creature = campaign.RecruitsAt(capital).First(unit => unit.Building == circle.Id);
        (string archer, string called) = (TitleOf(shooter, capital), TitleOf(creature, capital));
        await LookAt(capital);
        await Choose("Enter town");
        await Open(TownPart.Recruit);
        await ReadAbout(archer);
        Check(PanelOfRecruit!.Action is { TooltipText: "A click shows where to build it: Thieves' guild" } leads && leads.Text == $"Needs {lodge.Name}", $"the button of a dark card says where a click leads, not \"{PanelOfRecruit.Action?.Text}: {PanelOfRecruit.Action?.TooltipText}\"");
        await AskWhatIsMissingFor(archer);
        await IsLedTo(capital, lodge);
        Check(main.Message == $"Build the {lodge.Name} for the {archer}.", $"the top line says what to do, not \"{main.Message}\"");
        await Photograph($"{pictures}led-to-building");
        await AskWhatIsMissingFor(called);
        await IsLedTo(capital, tower);
        Check(main.Message == $"The {called} needs the {circle.Name}. Build the {tower.Name} first.", $"the top line says what comes first, not \"{main.Message}\"");
        await Photograph($"{pictures}led-to-first");
        await Press(Key.Escape);

        await LookAt(capital);
        await Choose("Recruit");
        Check(main.Dialog.IsCrowded || WordsInDialog().Any(text => text.EndsWith("A click on a dark card shows what to build.", StringComparison.Ordinal)), "the window on the map says what a dark card is good for");
        await AskWhatIsMissingFor(archer);
        await IsLedTo(capital, lodge);
        await Press(Key.Escape);
        await LookAt(village);
        await Choose("Recruit");
        CheckThatCardShows();
        await Photograph($"{pictures}recruit-in-village");
        await AskWhatIsMissingFor(called);
        await IsLedTo(capital, tower);
        await Photograph($"{pictures}led-from-village");
        await Press(Key.Escape);

        // A smaller town never has room for the highest buildings, so nothing leads there.
        Arrange(session, () => campaign.State.Sites.Add(small));
        await LookAt(small);
        await Choose("Enter town");
        await Open(TownPart.Recruit);
        await ReadAbout(TitleOf(creature, small));
        Check(PanelOfRecruit!.Action is { Disabled: true } never && never.TooltipText == $"This town has no room for the {circle.Name}", $"a button that leads nowhere says why, not \"{PanelOfRecruit.Action?.TooltipText}\"");
        await Press(Key.Escape);
        await Press(Key.Escape);
    }

    /// <summary>Explanations of an army and of the guards of a place open beside their panels, so that both can be read together.</summary>
    private async Task ReadBesideThePanels(string pictures)
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        await WaitUntil(() => main.IsPlayersTurn);
        await RestMouseOn(main.Squads.First());
        CheckIsBeside(main.Squads.First());
        await Photograph($"{pictures}squad-explained");
        await RestMouseOn(main.Squads.Last());
        CheckIsBeside(main.Squads.Last());
        Site temple = session.View.State.Sites.First(site => session.View.PlaceOf(site).Kind == PlaceKind.Temple && site.Guards.Count > 1);
        await ClickOn(temple.Position);
        Check(main.Place?.Id == temple.Id, "a click on a temple shows it");
        await RestMouseOn(main.PlacePanel.Cards.Last());
        CheckIsBeside(main.PlacePanel.Cards.Last());
        string words = main.GetTree().Root.FindChildren("*", nameof(PopupPanel), recursive: true, owned: false).OfType<PopupPanel>()
            .Single(popup => popup.Visible && popup.ThemeTypeVariation == "TooltipPanel").GetChildren().OfType<Label>().First().Text;
        Check(words.Split('\n').All(line => line.Contains(' ')), $"no single word is left over on a line of its own, as in \"{words}\"");
        await Photograph($"{pictures}guard-explained");
        await MoveMouse(main.GetViewport().GetVisibleRect().GetCenter(), by: Vector2.One, held: 0);

        void CheckIsBeside(Control card)
        {
            Node panel = card;
            while (panel is not PanelContainer)
            {
                panel = panel.GetParent();
            }

            (Rect2 box, Rect2 explanation) = (((PanelContainer)panel).GetGlobalRect(), OpenExplanation());
            Check(!box.Intersects(explanation) && main.GetViewport().GetVisibleRect().Encloses(explanation), $"the explanation at {explanation} stands beside the panel at {box}");
        }
    }

    /// <summary>
    /// Whoever comes out of a battle alive but wounded reads how much weaker the army is now, with the same number as in its
    /// panel, and a bar never looks empty while there is something left.
    /// </summary>
    private void ReadWhatItCost(GameSession session, Army army)
    {
        string line = WordsInDialog().Single(text => text.StartsWith("Your side: ", StringComparison.Ordinal));
        int now = session.View.StrengthOf(army.Squads);
        Match numbers = Regex.Match(line, @"^Your side: no losses\. Strength (\d+), now (\d+)$");
        Check(numbers.Success && int.Parse(numbers.Groups[2].Value, CultureInfo.InvariantCulture) == now && int.Parse(numbers.Groups[1].Value, CultureInfo.InvariantCulture) > now,
            $"the window after a battle says what it cost beside the dead, with {now} left, not \"{line}\"");
        Check(SquadCard.FilledOf(44, 0.001f) >= 3 && SquadCard.FilledOf(44, 0) == 0 && SquadCard.FilledOf(44, 0.5f) == 22 && SquadCard.FilledOf(44, 1) == 44, "a bar only looks empty when nothing is left");
    }

    /// <summary>Whatever is written above squads can be read: nothing lies on anything else.</summary>
    private static void CheckWritten(BattleView view)
    {
        Rect2[] rooms = [.. view.Written];
        Check(rooms.Length > 0 && rooms.Index().All(one => !rooms.Skip(one.Index + 1).Any(other => other.Intersects(one.Item))), $"no words above squads cover others, at {string.Join(", ", rooms)}");
    }

    /// <summary>The shield of a squad that holds its place touches its banner, whatever else is written above it.</summary>
    private static void CheckShields(BattleView view)
    {
        foreach (BattleSquad squad in view.Battle.Squads.Where(squad => squad is { IsActive: true, Order.Kind: OrderKind.Hold } && view.SelectedSquads.Contains(squad.Index)))
        {
            Rect2 banner = view.BannerOf(squad)!.Value.Flag;
            Check(view.Written.Any(room => room.Size == BattleView.ShieldSize && room.Intersects(banner.Grow(8))), $"the shield of {squad.Unit.Name} is right at its banner at {banner}, among {string.Join(", ", view.Written)}");
        }
    }

    /// <summary>No shield covers a banner. The banners need a moment to make room for one.</summary>
    private static bool AreShieldsClear(BattleView view)
    {
        Rect2[] shields = [.. view.Written.Where(room => room.Size == BattleView.ShieldSize)];
        return shields.Length > 0 && view.Battle.Squads.Select(view.BannerOf).OfType<SquadBanners.Shown>().All(banner => !Array.Exists(shields, shield => shield.Intersects(banner.Flag)));
    }

    /// <summary>Words in the way of each other, or of a banner, move line by line, and only move back again where there is room to spare.</summary>
    private static void CheckTheRoomForWords()
    {
        const int Line = Captions.LineHeight;
        Captions captions = new();
        Rect2 wanted = new(100, 200, 80, Line);

        // It covers the first two lines above that.
        Rect2 banner = new(100, 200 - (2 * Line) + 5, 24, Line);
        Check(Take(wanted, "first", highest: 0) == Vector2.Zero, "words stand where they belong as long as nothing else is there");
        Check(Take(wanted, "second", highest: 0) == new Vector2(0, -3 * Line), "others move up, past the banner of somebody else");
        Check(Take(wanted, "third", highest: 190) == new Vector2(0, Line), "at the upper edge they go down instead");
        captions.Clear();
        banner = default;
        captions.Take(new Rect2(100, 200 + Line + 2, 80, Line), squad: 1, "below", new Rect2(0, 0, 1000, 1000), Hidden);
        Check(Take(wanted, "second", highest: 0) != Vector2.Zero, "words do not move back while it is close there");
        captions.Clear();
        Check(Take(wanted, "second", highest: 0) == Vector2.Zero, "and then they do");

        Vector2? Take(Rect2 room, string text, float highest) => captions.Take(room, squad: 0, text, new Rect2(0, highest, 1000, 1000), Hidden);

        float Hidden(Rect2 room, bool isBelow) => banner.Intersection(room).Area;
    }

    private OptionsPage Options => Find<VBoxContainer>(main.Dialog).OfType<OptionsPage>().Single();

    /// <summary>The options say how everything is set, change it with one click, and show in grey what goes no further.</summary>
    private async Task TryTheOptions()
    {
        Window window = main.GetTree().Root;
        (int volume, float size) = (Settings.Volume, window.ContentScaleFactor);
        Check(Options.Values == ($"{Mathf.RoundToInt(size * 100)}%", $"{volume}%"), $"the options say how large the text is and how loud the game, not {Options.Values}");
        Check(Options.Asks.ButtonPressed && !Options.Explains.ButtonPressed && Options.FullScreen.ButtonPressed == Settings.IsFullScreen, "every switch shows whether it is on");
        Check(!Options.KeepsMouse.ButtonPressed, "the tests leave the mouse alone");
        await Use(Options.KeepsMouse);
        Check(Settings.KeepsMouse && Options.KeepsMouse.ButtonPressed, "one click keeps the mouse in the game");
        await Use(Options.KeepsMouse);
        Check(!Settings.KeepsMouse && !Options.KeepsMouse.ButtonPressed, "and the next lets it go");
        await Use(Options.Louder);
        Check(Settings.Volume == volume + 10 && Options.Values.Volume == $"{volume + 10}%", "sounds can be louder");
        while (!Options.Louder.Disabled)
        {
            await Use(Options.Louder);
        }

        Check(Settings.Volume == 100, "the plus is grey once the game is as loud as it can be");
        while (!Options.Quieter.Disabled)
        {
            await Use(Options.Quieter);
        }

        Check(Settings.Volume == 0 && !Options.Louder.Disabled, "the minus is grey once the game is silent");
        await Photograph("options-silent");
        Settings.Volume = volume;
        await Use(Options.Larger);
        Check(window.ContentScaleFactor > size && Options.Values.Size == $"{Mathf.RoundToInt(window.ContentScaleFactor * 100)}%", $"larger text shows its size, not {Options.Values.Size}");
        await Use(Options.Smaller);
        Check(window.ContentScaleFactor == size, "and the next click takes it back");
    }

    /// <summary>Makes the text as large as there is room for. The options are open.</summary>
    private async Task EnlargeTheText()
    {
        while (!Options.Larger.Disabled)
        {
            float before = main.GetTree().Root.ContentScaleFactor;
            await Use(Options.Larger);
            Check(main.GetTree().Root.ContentScaleFactor > before, "every step makes the text larger, until the plus is grey");
        }
    }

    /// <summary>Clicks a button that has no name of its own.</summary>
    private async Task Use(Button button)
    {
        await NextFrames();
        await ScrollTo(button);
        await Click(button.GetGlobalRect().GetCenter());
        await NextFrames();
    }

    /// <summary>The town is open at this building, which catches the eye in the list, and in the picture if that is in sight.</summary>
    private async Task IsLedTo(Site town, BuildingDef building)
    {
        await NextFrames();
        Check(main.TownScreen.Town == town && !main.Dialog.Visible, $"the town with the {building.Name} is open");
        await WaitUntil(() => main.TownScreen.Marked is { } card && IsInSight(card.GetParent().GetParent<ScrollContainer>().GetGlobalRect(), card.GetGlobalRect()), "the list shows the building");
        Check(main.TownScreen.Marked!.Text == building.Name, $"the list marks the {building.Name}, not '{main.TownScreen.Marked.Text}'");
        if (main.TownScreen.Picture.IsVisibleInTree())
        {
            TownPicture picture = main.TownScreen.Picture;

            // Where something stands already that can become larger, the plate would speak of the next step, and nobody has asked for that.
            if (town.Buildings.Contains(building.Id) && main.Session!.Content.Buildings.Values.Any(larger => larger.Rebuilds && larger.After == building.Id))
            {
                Check(picture.Plate.Length == 0, $"the picture says nothing about what comes after the {building.Name}, not \"{picture.Plate}\"");
                return;
            }

            Check(picture.Plate.StartsWith($"{building.Name}\n", StringComparison.Ordinal), $"the picture marks it too, not \"{picture.Plate}\"");
            Check(!picture.PlaceOfPlate.HasPoint(picture.Asked!.Value), $"the plate at {picture.PlaceOfPlate} does not hide the plot at {picture.Asked}");

            // With large text it may touch the edge of a name, but one can still read all of them.
            foreach (Rect2 name in picture.Names.Select(button => button.GetGlobalRect()))
            {
                Check(picture.PlaceOfPlate.Intersection(name).Area < name.Area / 4, $"the plate at {picture.PlaceOfPlate} does not hide the name at {name}");
            }
        }

        // All of the card, or its beginning if the list is lower than that.
        static bool IsInSight(Rect2 list, Rect2 card) => list.Grow(1).Encloses(card) || (card.Size.Y > list.Size.Y && Math.Abs(card.Position.Y - list.Position.Y) <= 1);
    }
}
