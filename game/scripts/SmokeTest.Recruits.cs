using System.Collections.Frozen;
using Covenant.Content;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <content>The cards of those who can join, and the panel that says all about one of them.</content>
internal sealed partial class SmokeTest
{
    /// <summary>The panel of a recruit, in a town or in the window of a place. Null while nobody is chosen.</summary>
    private UnitPanel? PanelOfRecruit => main.FindChildren("*", nameof(HBoxContainer), recursive: true, owned: false).OfType<UnitPanel>().SingleOrDefault(panel => panel.IsVisibleInTree());

    /// <summary>Whoever recruits several squads leaves the panel open. This closes it, and the window of a place with it.</summary>
    /// <param name="name">The first line of their card.</param>
    private async Task Recruit(string name)
    {
        await NextFrames();
        await ScrollTo(ButtonNamed(name));
        await DoubleClickAt(ButtonNamed(name).GetGlobalRect().GetCenter());
        if (PanelOfRecruit is not null)
        {
            await Press(Key.Escape);
        }
    }

    /// <summary>A click on the card, and another one on the button of the panel, which leads to whatever is missing.</summary>
    private async Task AskWhatIsMissingFor(string name)
    {
        await ReadAbout(name);
        await Click(PanelOfRecruit!.Action!.GetGlobalRect().GetCenter());
    }

    /// <summary>Everything that the panel says about somebody, one line for each entry, and a line without anything around all of it.</summary>
    private async Task<string> ReadAbout(string name)
    {
        await NextFrames();
        await ScrollTo(ButtonNamed(name));
        if (ButtonNamed(name) is not ChoiceButton { IsLit: true })
        {
            await Choose(name);
        }

        UnitPanel panel = PanelOfRecruit ?? throw new InvalidOperationException($"No panel opens for '{name}'.");
        Check(name == panel.Sheet!.Title || name.StartsWith($"{panel.Sheet.Title}, level ", StringComparison.Ordinal), $"the panel is about '{name}', not about '{panel.Sheet.Title}'");
        CheckPanel(panel);
        await NextFrames();
        CheckThatCardShows();
        return $"\n{string.Join('\n', Find<Label>(panel).Select(label => label.Text))}\n";
    }

    /// <summary>The card of whoever the panel is about is in sight among the others.</summary>
    private void CheckThatCardShows()
    {
        ChoiceButton lit = Find<Button>(main).OfType<ChoiceButton>().Single(card => card.IsLit);
        Rect2 list = Find<ScrollContainer>(main).Single(scroll => scroll.IsAncestorOf(lit)).GetGlobalRect();
        Check(list.Grow(1).Encloses(lit.GetGlobalRect()), $"the card of '{PanelOfRecruit!.Sheet!.Title}' at {lit.GetGlobalRect()} is in sight in {list}");
    }

    /// <summary>However long the text is, the figure, the numbers and the button are in the panel, and the panel is on the screen.</summary>
    private void CheckPanel(UnitPanel panel)
    {
        (Rect2 screen, Rect2 all, string who) = (main.GetViewport().GetVisibleRect(), panel.GetGlobalRect().Grow(1), panel.Sheet!.Title);
        Check(screen.Encloses(all.Grow(-1)), $"the panel of '{who}' at {all} fits the screen {screen}");
        Control[] parts = [.. panel.Fixed];
        foreach (Control part in parts)
        {
            Check(all.Encloses(part.GetGlobalRect()), $"the panel of '{who}' at {all} has all of {part} at {part.GetGlobalRect()} in it");
            Check(!Array.Exists(parts, other => other != part && other.GetGlobalRect().Grow(-1).Intersects(part.GetGlobalRect())), $"nothing lies on {part} in the panel of '{who}'");
        }

        Check(panel.Scrolled.Size is { X: > 150, Y: > 60 }, $"there is room to read about '{who}', not only {panel.Scrolled.Size}");
        Rect2 figure = new(Vector2.Zero, panel.Figure.Size);

        // Whoever is long and low takes most of the width and cannot be any larger.
        Vector2 share = panel.Figure.Shown.Size / figure.Size;
        Check(figure.Grow(1).Encloses(panel.Figure.Shown) && (share.Y > 0.4f || share.X > 0.8f), $"all of '{who}' shows, and large: {panel.Figure.Shown} in {figure}");
    }

    /// <summary>
    /// A click on the card of a recruit shows all about them, and nobody has joined yet. The button of the panel, Enter and a double click do
    /// that, and the panel stays open for the next squad. The town is open, and its strip shows the recruits.
    /// </summary>
    /// <param name="pictures">What the names of the pictures begin with.</param>
    private async Task LookAtRecruits(GameSession session, Site town, string pictures)
    {
        Campaign campaign = session.Truth;
        Player player = campaign.State.Players[session.HumanPlayer];
        PlaceDef place = campaign.PlaceOf(town);
        UnitDef[] ready = [.. campaign.RecruitableTroops(town).Where(unit => !unit.Elite && unit.Race == player.Faction.LeadingRace)];
        (UnitDef first, UnitDef second) = (ready[0], ready[^1]);
        (string title, string other) = (TitleOf(first, town), TitleOf(second, town));
        Check(PanelOfRecruit is null && first != second, "nobody is chosen before the player clicks a card");
        string about = await ReadAbout(title);
        Check(town.Recruited == 0 && main.TownScreen.Town == town, $"a click only shows '{title}'");
        int price = campaign.PriceAt(town, first);
        int perTurn = campaign.NetIncomeOnTheMarch(town, first) - campaign.NetIncomeWithArmies(session.HumanPlayer, areAway: true);
        Check(about.Contains($"\nFigures\n{first.Figures}\n", StringComparison.Ordinal) && about.Contains($"\n{UnitText.GoodFor(session.Content, first)}\n", StringComparison.Ordinal)
            && about.Contains($"\nPrice\n{price} gold, one follower\n", StringComparison.Ordinal) && about.Contains($"\n{perTurn} gold on the march, ", StringComparison.Ordinal)
            && about.Contains($"\nNeeds\n{EffectText.Amounts(0, campaign.NeedsAt(town, first))}\n", StringComparison.Ordinal),
            $"the panel says how many they are, what they are good for, what they cost now and every turn, and which goods they need, not \"{about}\"");
        Check(PanelOfRecruit!.Action is { Disabled: false } button && button.Text == $"Recruit for {price} gold", "its button says what a click costs");
        await Photograph($"{pictures}recruit-panel");

        // The arrows go through all cards, and the panel follows.
        ChoiceButton[] cards = [.. Find<Button>(main.TownScreen.Strip).OfType<ChoiceButton>()];
        int at = Array.FindIndex(cards, card => card.IsLit);
        for (int card = 0; card <= at; card++)
        {
            await Press(Key.Left);
        }

        Check(cards[^1].IsLit && !cards[0].IsLit && cards[^1].TooltipText.Length == 0 && cards[0].TooltipText.Length > 0, "left of the first card is the last one, and it is lit");
        CheckPanel(PanelOfRecruit!);
        await Photograph($"{pictures}recruit-panel-locked");
        await Press(Key.Right);
        Check(cards[0].IsLit && town.Recruited == 0, "and the other arrow leads back");
        for (int card = 0; card < at; card++)
        {
            await Press(Key.Right);
        }

        await Press(Key.Enter);
        Check(town.Recruited == 1 && PanelOfRecruit is { } open && open.Sheet!.Title == title, "Enter recruits, and the panel stays open");
        Check(town.Recruited < place.Recruits || PanelOfRecruit!.Action is { Disabled: true, Text: "More recruits come next turn" }, "it says at once whether anybody else can join");

        // Ten equal squads take one click on the card and ten on the button.
        LetOneMoreJoin();
        for (int squad = 0; squad < 9; squad++)
        {
            await Click(PanelOfRecruit!.Action!.GetGlobalRect().GetCenter());
            Check(town.Recruited == place.Recruits, $"click {squad + 1} on the button of the panel recruits another squad: \"{main.Message}\"");
            LetOneMoreJoin();
        }

        await Press(Key.Escape);
        Check(PanelOfRecruit is null && main.TownScreen.Town == town, "Esc closes the panel and stays in the town");
        await ReadAbout(title);
        await Click(ButtonNamed("Back").GetGlobalRect().GetCenter());
        Check(PanelOfRecruit is null && main.TownScreen.Town == town, "the button beside the one that recruits closes the panel, too");
        (int squads, int gold) = (session.HumanArmies.Sum(army => army.Squads.Count), player.Gold);
        await ScrollTo(ButtonNamed(other));
        await DoubleClickAt(ButtonNamed(other).GetGlobalRect().GetCenter());
        Check(session.HumanArmies.Sum(army => army.Squads.Count) == squads + 1 && player.Gold == gold - campaign.PriceAt(town, second), $"a double click on the card of '{other}' recruits them: \"{main.Message}\"");
        await Photograph($"{pictures}recruit-panel-done");

        // On a large screen the picture of the town shows around the panel, and a click there closes it.
        if (main.TownScreen.Picture.IsVisibleInTree())
        {
            await Click(main.TownScreen.Picture.GetGlobalRect().Position + new Vector2(5, 5));
            Check(PanelOfRecruit is null && main.TownScreen.Town == town, "a click beside the panel closes it, and does nothing else");
        }
        else
        {
            await Press(Key.Escape);
        }

        void LetOneMoreJoin()
        {
            Arrange(session, () => (town.Recruited, town.Followers) = (place.Recruits - 1, 40));
            main.TownScreen.Refresh();
        }
    }

    /// <summary>
    /// Whoever has pictures in a pack stands in the panel, too. Until the sheet has been read in which they move, one frame of it is there. A
    /// portrait is so large that there is never more than one, and it goes when nobody looks at it any more.
    /// </summary>
    /// <param name="folder">Content with pictures of units in it. The usual ones have a portrait.</param>
    private async Task LookAtPortraits(string folder)
    {
        const string Light = "base:light-infantry";
        const string Archer = "base:archer";
        const string Heavy = "base:heavy-infantry";
        (GameContent content, MapFile map) = LoadFrom(folder);

        // Others borrow the usual pictures, but not the portrait: the archers have none, and that of the heavy infantry shows something long and low.
        SpriteDef usual = content.Sprites[new SpriteKey(Light)];
        SpriteDef[] others = [usual with { Unit = Archer, Portrait = null }, usual with { Unit = Heavy, Portrait = TestSheets.LongAndLow(folder) }];
        content = content with { Sprites = content.Sprites.Values.Where(sprites => sprites.Unit is not (Archer or Heavy)).Concat(others).ToFrozenDictionary(SpriteKey.Of) };
        GameSession session = NewGame("Order", content, map);
        main.StartSession(session);
        await WaitUntil(() => main.IsPlayersTurn);
        await LookAt(session.HumanPlaces.Single());
        await Choose("Recruit");
        await SeeThemMove(TitleOf(Light), usual.Portrait!.File, "recruit-portrait");
        await SeeThemMove(TitleOf(Heavy), others[1].Portrait!.File, "recruit-long-and-low");
        LargeFigure low = PanelOfRecruit!.Figure;
        Check(low.Shown.Size.Y < low.Size.Y * 0.4f, $"the animal is so low that only its width can say whether it is large: {low.Shown} in {low.Size}");
        await SeeThemMove(TitleOf(Archer), Stills.SheetOf(usual).File, "recruit-from-battle");
        LargeSheet sheets = main.GetChildren().OfType<LargeSheet>().Single();
        Check(!sheets.IsEmpty, "the sheet is there as long as somebody looks at it");

        // The mage of the open set has no pictures, so nobody needs a sheet.
        await ReadAbout(TitleOf("base:mage"));
        Check(PanelOfRecruit!.Figure is { File: null, IsAlive: true }, "the game draws whoever has no pictures");
        await WaitUntil(() => sheets.IsEmpty);
        await Press(Key.Escape);

        async Task SeeThemMove(string name, string file, string picture)
        {
            await ReadAbout(name);
            LargeFigure figure = PanelOfRecruit!.Figure;
            await WaitUntil(() => figure.IsAlive);
            await NextFrames();
            Check(figure.File == file, $"'{name}' moves in {file}, not in {figure.File}");
            CheckPanel(PanelOfRecruit!);
            await Photograph(picture);
        }
    }

    /// <summary>Looks at the recruits of a town where many can join, for the pictures of the panel.</summary>
    private async Task LookCloselyAtRecruits(string pictures)
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        await WaitUntil(() => main.IsPlayersTurn);
        Site capital = session.HumanPlaces.Single();
        Arrange(session, () =>
        {
            GiveGold(session, 20_000);
            capital.Followers = 40;
        });
        await LookAt(capital);
        await Choose("Enter town");
        await Open(TownPart.Recruit);
        await LookAtRecruits(session, capital, pictures);
        await Press(Key.Escape);
        Check(main.TownScreen.Town is null, "another Esc leaves the town");
    }

    /// <summary>
    /// The squads of a people that has titles for them, on their cards and in the panel. One of them has the longest title and the longest
    /// text that a pack can have, and still everything has its place. Another one has as much to tell as a usual pack: 95 words about the squad,
    /// and 60 about its people. On a large screen nobody has to scroll for that. The scene brings all of this along, as the closest records that
    /// there can be, so it does not matter what the packs say of these people, or who stands in for the dwarves among them.
    /// </summary>
    private async Task ReadTitlesOfAPeople(string pictures)
    {
        const string LongTitle = "The Wardens of the Wells";
        const string OtherTitle = "Reed Archer";
        const string Heavy = "base:heavy-infantry";
        const string Archer = "base:archer";
        const string Sentence = "Somebody always stands beside the river with a bucket, because the meadow drinks more than anybody would believe.";
        const string Usual = $"{Sentence} {Sentence} {Sentence}\n\n{Sentence} {Sentence} That is all of it.";
        GameContent content = GameSession.LoadContent();
        string story = string.Join("\n\n", Enumerable.Repeat(Usual, 2))[..900].Trim();
        MapFile map = GameSession.LoadMaps(content)[0];
        FactionDef faction = content.AsPlayed(map.Starts.Single(start => start.Faction.Name == "Order").Faction with { Culture = "base:celtic", Faith = "base:earth-water", Races = ["base:dwarf", "base:elf", "base:human"] });
        RaceDef race = content.Races[faction.LeadingRace];
        LoreDef people = new(faction.Culture, faction.Faith, Race: race.Id, Text: $"{Sentence} {Sentence} {Sentence} They all like it that way.");
        LoreDef[] told = [people, people with { Unit = Heavy, Title = LongTitle, Text = story }, people with { Unit = Archer, Title = OtherTitle, Text = Usual }];
        content = content with { Lore = content.Lore.Values.ExceptBy(told.Select(LoreKey.Of), LoreKey.Of).Concat(told).ToFrozenDictionary(LoreKey.Of) };
        GameSession session = NewGame("Order", content, map with
        {
            Starts = [.. map.Starts.Select(start => start.Faction.Name == faction.Name ? start with { Faction = faction } : start)],
        });
        main.StartSession(session);
        await WaitUntil(() => main.IsPlayersTurn);
        await LookAt(session.HumanPlaces.Single());
        await Choose("Recruit");
        UnitDef heavy = content.Units[race.VersionOf(Heavy)];
        string about = await ReadAbout(LongTitle);
        Check(about.Contains($"\n{LongTitle}\n", StringComparison.Ordinal) && about.Contains(heavy.Name, StringComparison.Ordinal) && about.Contains(story, StringComparison.Ordinal),
            $"the panel says the title, the kind of troops and the whole text, not \"{about}\"");
        Check(ButtonNamed(LongTitle).Text.EndsWith($"\n{heavy.Name}", StringComparison.Ordinal), $"their card says what they are, not \"{ButtonNamed(LongTitle).Text}\"");
        await Photograph($"{pictures}recruit-titles");
        await ReadAUsualText($"{pictures}recruit-usual");
        await Press(Key.Right);
        Check(PanelOfRecruit!.Sheet!.Title != LongTitle, "the arrows go through the cards of the window, too");
        await Press(Key.Escape);
        await Choose("Enter town");
        await Open(TownPart.Recruit);
        await ReadAbout(LongTitle);
        await Photograph($"{pictures}recruit-titles-town");
        await ReadAUsualText($"{pictures}recruit-usual-town");
        await Press(Key.Escape);
        await Press(Key.Escape);
        await LookAtOwnSquads(session, content.Units[race.VersionOf(Archer)], pictures);

        async Task ReadAUsualText(string picture)
        {
            string all = await ReadAbout(OtherTitle);
            await NextFrames();
            Check(all.Contains(Usual, StringComparison.Ordinal) && all.Contains(people.Text!, StringComparison.Ordinal), $"the panel tells of the squad and of its people, not \"{all}\"");
            CheckThatTextsShow(PanelOfRecruit!);
            await Photograph(picture);
        }
    }

    /// <summary>In a world that tells nothing of anybody, squads have the names of their units, and nothing stands where a text would.</summary>
    private async Task ReadWhereNothingIsTold()
    {
        const string Archer = "base:archer";
        GameContent content = GameSession.LoadContent() with { Lore = FrozenDictionary<LoreKey, LoreDef>.Empty };
        GameSession session = NewGame("Order", content, GameSession.LoadMaps(content)[0]);
        main.StartSession(session);
        await WaitUntil(() => main.IsPlayersTurn);
        await LookAt(session.HumanPlaces.Single());
        await Choose("Enter town");
        await Open(TownPart.Recruit);
        UnitDef archer = session.Content.RecruitsOf(session.FactionOf(session.HumanPlayer)!).First(unit => unit.Type == Archer);
        await ReadAbout(archer.Name);
        UnitPanel panel = PanelOfRecruit!;
        Check(panel.Sheet is { Story: "", People: "" } && !panel.Texts.Any(text => text.IsVisibleInTree()), $"nothing is told of {archer.Name}, not '{panel.Sheet!.Story}'");
        await Photograph("recruit-plain-town");
        await Press(Key.Escape);
        await Press(Key.Escape);
    }

    /// <summary>On a large screen nobody has to scroll for a usual text about a squad and its people.</summary>
    private void CheckThatTextsShow(UnitPanel panel)
    {
        Rect2 seen = panel.Scrolled.GetGlobalRect().Grow(1);
        foreach (Label text in panel.Texts)
        {
            Rect2 place = text.GetGlobalRect();
            Check(main.GetViewport().GetVisibleRect().Size.Y < LargeScreen || !panel.Scrolled.IsAncestorOf(text) || seen.Encloses(place), $"on a large screen nobody has to scroll for a usual text at {place}, in {seen}");
            Check(text.GetParent<Control>().GetGlobalRect().Grow(1).Encloses(place), $"all of the text at {place} has its place");
        }
    }

    /// <summary>
    /// Whoever has joined keeps the title, in the news and on the card of the army. A double click there shows all about them, and changes
    /// nothing about who marches. It is the same for whoever defends a place.
    /// </summary>
    private async Task LookAtOwnSquads(GameSession session, UnitDef unit, string pictures)
    {
        Site capital = session.HumanPlaces.Single();
        string title = session.Content.TitleOf(unit, session.FactionOf(session.HumanPlayer));
        Check(title != unit.Name, $"{unit.Name} have a title of their own");
        await Choose("Recruit");
        await Recruit(title);
        Check(main.Message.StartsWith($"New at {capital.Name}: {title}.", StringComparison.Ordinal), $"the message says the title, not \"{main.Message}\"");
        SquadCard card = main.Squads.Last();
        Check(card.TooltipText.StartsWith($"{title} ({unit.Name}): ", StringComparison.Ordinal), $"the card in the army says the title and the kind, not \"{card.TooltipText}\"");
        bool[] marching = [.. main.Squads.Select(squad => squad.ButtonPressed)];
        await ScrollTo(card);
        await DoubleClickAt(card.GetGlobalRect().GetCenter());
        await NextFrames();
        UnitPanel panel = PanelOfRecruit ?? throw new InvalidOperationException("No panel opens for a squad of the army.");
        Check(panel.Sheet!.Title == title && panel.Sheet.Story.Length > 0 && panel.Action is null, $"it is about the squad, and nobody recruits it again: '{panel.Sheet.Title}'");
        CheckPanel(panel);
        CheckThatTextsShow(panel);
        await Photograph($"{pictures}squad-panel");
        await Press(Key.Escape);
        Check(main.Squads.Select(squad => squad.ButtonPressed).SequenceEqual(marching), "everybody marches who did before");

        // Their own town has a home defence.
        Squad guard = capital.Defenders()[0];
        await DoubleClickAt(main.PlacePanel.Cards.First().GetGlobalRect().GetCenter());
        await NextFrames();
        Check(PanelOfRecruit?.Sheet!.Title == session.View.TitleOf(guard, session.HumanPlayer, capital), "the cards of the defenders open the panel, too");
        await Press(Key.Escape);
        await MeetSquadsWithTitles(session, unit, title);
    }

    /// <summary>A rival who has recruited in a town of theirs has squads with the same title, and the window before the battle and the battle itself say it.</summary>
    private async Task MeetSquadsWithTitles(GameSession session, UnitDef unit, string title)
    {
        FactionDef people = session.FactionOf(session.HumanPlayer)!;
        (Army ours, Army rival) = (session.HumanArmies.First(), RivalOf(session));
        Meet(session, ours, rival);
        Arrange(session, () =>
        {
            CampaignState state = session.Truth.State;
            ours.Squads.Add(Squad.Fresh(session.Content, state.TakeId(), unit.Id, level: 1));
            rival.Squads.Add(Squad.Fresh(session.Content, state.TakeId(), unit.Id, level: 2, people.Faith, people.Culture));
        });
        await SendToArmy(rival.Position);
        string[] said = [.. Find<Button>(main.Dialog).OfType<SquadCard>().Select(card => card.TooltipText.Split(':')[0])];
        Check(said.Count(words => words == $"{title} ({unit.Name})") >= 2, $"the cards before the battle say the title of both sides, not \"{string.Join(", ", said)}\"");
        await Choose("Fight");
        BattleView view = main.CurrentBattle!;
        string[] archers = [.. view.Battle.Squads.Where(squad => squad.Unit.Id == unit.Id).OrderBy(squad => squad.Level).Select(squad => view.WordsAbout(squad, spell: null))];
        Check(archers.Length >= 2 && Array.TrueForAll(archers, words => words.StartsWith($"{title} ({unit.Name}), level ", StringComparison.Ordinal)), $"and so does the battle, not \"{string.Join(", ", archers)}\"");
    }
}
