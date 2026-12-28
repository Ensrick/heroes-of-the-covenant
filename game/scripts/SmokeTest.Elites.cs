using System.Collections.Frozen;
using Covenant.Content;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>What two guilds build together: where it stands in a town, which cards lead there, and the elite squads that come from there.</summary>
internal sealed partial class SmokeTest
{
    /// <param name="pictures">What the names of the pictures begin with.</param>
    private async Task UseEliteSquads(string pictures)
    {
        await ShowTwelveDistricts(pictures);
        await BuildForTwoGuilds(pictures);
        await RecruitEliteSquads(pictures);
    }

    /// <summary>A trial, never for the game: a town with one more district of two guilds, and with a place to learn in each guild and in each such district.</summary>
    private async Task ShowTwelveDistricts(string pictures)
    {
        GameContent usual = GameSession.LoadContent();
        BuildingDef monument = usual.Buildings["base:monument"];
        List<BuildingDef> buildings = [.. usual.Buildings.Values];
        const string third = "test:warriors-and-thieves";
        buildings.Add(monument with
        {
            Id = "test:common-house", Name = "Common house", District = third,
            Asks = [new AskDef(["base:warriors-hall"], 2), new AskDef(["base:thieves-hall"], 2)],
        });
        AddSteps("First service", third);
        AddSteps("Second service", third);
        AddSteps("Academy of both", third);
        AddSteps("Academy", "base:warriors-and-mages");
        AddSteps("School of both", "base:thieves-and-mages");
        AddSteps("School of warriors", "base:warriors-guild");
        AddSteps("School of thieves", "base:thieves-guild");
        AddSteps("School of mages", "base:mages-guild");
        GameContent content = usual with
        {
            Districts = usual.Districts.Values.Append(new DistrictDef(third, "Warriors and thieves", DistrictShape.Barracks, "test:common-house")).ToFrozenDictionary(district => district.Id),
            Buildings = buildings.ToFrozenDictionary(building => building.Id),
        };
        MapFile map = GameSession.LoadMaps(content)[0];
        main.StartSession(GameSession.OnMap(content, map, map.Starts.ToList().FindIndex(start => start.Faction.Name == "Order"), seed: 1, content.Rules.Difficulties.First(level => level.IsFair)));
        await WaitUntil(() => main.IsPlayersTurn);
        GameSession session = main.Session!;
        Site capital = session.HumanPlaces.Single();
        await LookAt(capital);
        await Choose("Enter town");
        Check(main.TownScreen.Picture.Names.Count == content.Districts.Count, $"all twelve districts have their names in the picture, not only {main.TownScreen.Picture.Names.Count}");
        await Photograph($"{pictures}twelve-districts-empty");
        await Press(Key.Escape);

        // Everything that a town could have, so that no picture is ever more crowded than this one.
        Arrange(session, () =>
        {
            GiveGold(session, 2000);
            capital.Buildings.Clear();
            capital.Buildings.AddRange(content.Buildings.Keys.Order(StringComparer.Ordinal));
        });
        await LookAt(capital);
        await Choose("Enter town");
        await Photograph($"{pictures}twelve-districts-full");
        await Choose("Warriors and thieves");
        await Photograph($"{pictures}twelve-districts-third");
        await Press(Key.Escape);

        void AddSteps(string name, string district)
        {
            string id = $"test:{name.ToLowerInvariant().Replace(' ', '-')}";
            for (int step = 1; step <= 3; step++)
            {
                buildings.Add(usual.Buildings["base:elite-barracks"] with
                {
                    Id = $"{id}-{step}", Name = step == 1 ? name : $"{name} {new string('I', step)}", District = district, Tier = step,
                    After = step == 1 ? null : $"{id}-{step - 1}", Rebuilds = step > 1, Healing = 100,
                });
            }
        }
    }

    /// <summary>
    /// The district is there from the beginning, as empty ground with its name. Both guilds say on their second step that they open it
    /// together, and whoever makes something there the goal is led through both of them.
    /// </summary>
    private async Task BuildForTwoGuilds(string pictures)
    {
        (GameSession session, Player player, Site capital) = await BeginWithGold(5000);
        GameContent content = session.Content;
        TownScreen town = main.TownScreen;
        (BuildingDef hall, BuildingDef lodge, BuildingDef tower) = (BuildingOf(session, "warriors-hall-2"), BuildingOf(session, "thieves-hall-2"), BuildingOf(session, "mages-tower-2"));
        (BuildingDef monument, BuildingDef shared) = (BuildingOf(session, "monument"), BuildingOf(session, "shared-hall"));
        await Choose("Enter town");
        Check(town.Picture.Names.Count == content.Districts.Count, $"every district has its name in the picture, not only {town.Picture.Names.Count} of {content.Districts.Count}");
        CheckNamesOf(town.Picture);
        await Photograph($"{pictures}town-with-all-districts");

        // The mages have such a district with each of the two others, and their card names both.
        foreach ((BuildingDef step, string who, (BuildingDef Main, BuildingDef Other)[] opens) in ((BuildingDef, string, (BuildingDef, BuildingDef)[])[])
            [(hall, "warriors", [(monument, tower)]), (lodge, "thieves", [(shared, tower)]), (tower, "mages", [(monument, hall), (shared, lodge)])])
        {
            await ShowGuildOf(step);
            await ScrollTo(CardOf(step));
            foreach ((BuildingDef main, BuildingDef other) in opens)
            {
                string expected = $"Opens {content.Districts[main.District].Name}, with {other.Name}";
                Check(CardOf(step).Words.Split('\n').Contains(expected), $"the card of '{step.Name}' says \"{expected}\", not \"{CardOf(step).Words}\"");
            }

            // For the picture all of the card has to be in sight, and not only its middle.
            Node around = CardOf(step);
            while (around is not ScrollContainer)
            {
                around = around.GetParent();
            }

            ((ScrollContainer)around).EnsureControlVisible(CardOf(step));
            await NextFrames();
            await Photograph($"{pictures}opens-a-district-{who}");
        }

        // The way there leads through both guilds, like every other way.
        BuildingDef last = BuildingOf(session, "elite-barracks-3");
        await ShowGuildOf(monument);
        Check(CardOf(monument).Words.StartsWith("First: ", StringComparison.Ordinal), $"the card of '{monument.Name}' names what comes first, not \"{CardOf(monument).Words}\"");
        await Photograph($"{pictures}district-of-two-guilds");
        await ScrollTo(CardOf(last));
        await RestMouseOn(CardOf(last));
        IReadOnlyList<BuildingDef> way = content.NeededFor(last, capital.Buildings);
        Check(way.Select(step => content.Districts[step.District].Name).Distinct().Count() == 3 && way.All(step => CardOf(last).TooltipText.Contains($"{step.Name}: ", StringComparison.Ordinal)),
            $"the explanation of '{last.Name}' names all {way.Count} steps, not \"{CardOf(last).TooltipText}\"");
        await Photograph($"{pictures}way-to-elite-squads");
        await Choose(last.Name);
        Check(player.Goal == new BuildingGoal(capital.Id, last.Id), $"a click makes it the goal, not {player.Goal}");
        await Press(Key.Escape);
        Check(RowOf($"For the {last.Name}") is not null, $"the list leads to the first step: {RowsInTheList()}");

        // With both guilds large enough it can begin. That is all: no hero has to be there.
        Arrange(session, () => capital.Buildings.AddRange(content.NeededFor(monument, capital.Buildings).SkipLast(1).Select(step => step.Id)));
        await LookAt(capital);
        await Choose("Enter town");
        await ShowGuildOf(monument);
        await Choose(monument.Name);
        Check(capital.UnderWay is [{ } work] && work.Building == monument.Id, "both guilds together are enough to begin");
        await Photograph($"{pictures}monument-under-way");
        await Press(Key.Escape);
    }

    /// <summary>With everything built, the elite squads have cards of their own beside those of all others, and one of them joins without a hero of their own.</summary>
    private async Task RecruitEliteSquads(string pictures)
    {
        (GameSession session, Player player, Site capital) = await BeginWithGold(5000);
        Army army = session.HumanArmies.Single();
        UnitDef[] elites = [.. session.Content.RecruitsOf(player.Faction).Where(unit => unit.Elite && unit.Race == player.Faction.LeadingRace)];
        Arrange(session, () =>
        {
            foreach (BuildingDef building in session.Truth.BuildingsFor(capital).Where(building => session.Content.Districts[building.District].Main is not null && !capital.Buildings.Contains(building.Id)).ToArray())
            {
                capital.Buildings.Add(building.Id);
            }

            capital.Followers = Math.Max(capital.Followers, 5);
            army.Position = capital.Position;
        });
        // The window that a place on the map opens has a button for them, and so has the town.
        await LookAt(capital);
        await Choose("Recruit");
        Check(!ButtonsNamed(elites[0].Name).Any(), "elite squads do not stand among the others in the window either");
        await Choose(RecruitChoices.EliteSquads);
        Check(elites.All(unit => ButtonsNamed(unit.Name).Count() == 1) && ButtonsNamed(RecruitChoices.AllOthers).Any(), "the window shows them after a click, and leads back");
        await Photograph($"{pictures}window-of-elite-squads");
        await Choose(RecruitChoices.AllOthers);
        await Choose("Back");
        await Choose("Enter town");
        CheckNamesOf(main.TownScreen.Picture);
        await ShowGuildOf(session.Content.Buildings[elites[0].Building!]);
        await Photograph($"{pictures}town-with-elite-barracks");
        await Open(TownPart.Recruit);
        Check(elites.Length > 0 && !elites.Any(unit => ButtonsNamed(unit.Name).Any()), "elite squads do not stand among the ordinary troops");
        CheckThatNobodyHasToScroll("ordinary troops");
        await Choose(RecruitChoices.EliteSquads);
        string[] shown = [.. Find<Button>(main.TownScreen.Strip).OfType<ChoiceButton>().Where(card => card.IsVisibleInTree()).Select(card => card.Text.Split('\n')[0])];
        Check(shown.Order().SequenceEqual(elites.Select(unit => unit.Name).Order()), $"a click shows a card for each of them and nobody else, not only for {string.Join(", ", shown)}");
        CheckThatNobodyHasToScroll("elite squads");
        await ReadTheCardsOfRecruits(session.Truth);
        await ScrollTo(ButtonNamed(elites[^1].Name));
        await Photograph($"{pictures}recruit-elite-squads");
        await ScrollTo(ButtonNamed(elites[0].Name));
        await RestMouseOn(ButtonNamed(elites[0].Name));
        Check(main.GetViewport().GetVisibleRect().Grow(1).Encloses(OpenExplanation()), $"all of the explanation of '{elites[0].Name}' is on the screen, not only a part of {OpenExplanation()}");
        await Photograph($"{pictures}elite-squad");
        int gold = player.Gold;
        await Choose(elites[0].Name);
        Check(army.Squads[^1].Unit == elites[0].Id && player.Gold == gold - elites[0].Price, $"'{elites[0].Name}' joins the army for {elites[0].Price} gold");
        await Choose(RecruitChoices.EliteSquads);
        Check(!ButtonsNamed(elites[0].Name).Any(), "another click shows all others again");
        await Press(Key.Escape);

        // With every district full there is the least room for all the names.
        Arrange(session, () => capital.Buildings.AddRange(session.Truth.BuildingsFor(capital).Select(building => building.Id).Except(capital.Buildings).ToArray()));
        await LookAt(capital);
        await Choose("Enter town");
        CheckNamesOf(main.TownScreen.Picture);
        await Photograph($"{pictures}town-with-everything-built");
        await Press(Key.Escape);

        void CheckThatNobodyHasToScroll(string whom) => Check(
            main.GetViewport().GetVisibleRect().Size.Y < LargeScreen || !main.TownScreen.Strip.GetVScrollBar().Visible, $"on a large screen nobody has to scroll to see all {whom}");
    }

    /// <summary>
    /// The elite squads beside the ordinary troops, for each race and in the colours of several faiths. Nobody may take one of them for
    /// another. After that they fight each other.
    /// </summary>
    private async Task LookAtEliteSquads()
    {
        GameContent content = GameSession.LoadContent();
        Color gold = new("e3c35b");
        FactionDef usual = content.ReadyMadeFactions()[0];
        UnitDef[] types = [.. content.Units.Values.Where(unit => unit.Conventional && unit.Id == unit.Type).OrderBy(unit => unit.Elite).ThenBy(unit => unit.Role).ThenBy(unit => unit.Price).ThenBy(unit => unit.Id, StringComparer.Ordinal)];
        RaceDef[] races = [.. content.Races.Values.Where(race => race.Traits is null || content.RacesFor(content.Faiths[usual.Faith], content.Cultures[usual.Culture]).Contains(race.Id)).OrderBy(race => race.Id, StringComparer.Ordinal)];
        foreach (IGrouping<UnitRole, UnitDef> role in types.GroupBy(type => type.Role))
        {
            // Side by side with those who fight in the same way, because nobody takes a rider for an archer.
            await ShowFigures($"elite-squads-beside-ordinary-{role.Key.ToString().ToLowerInvariant()}", 1.6f, [.. races.Select(race => new FigureSheet.Row(race.Name,
                [.. role.Select(type => (LookFor(race.Id, usual.Faith, type), new FigurePose { Facing = 0.7f, Shoots = type.Ranged is not null }, gold))]))]);
        }

        // From far away only the outline of somebody and what is on their head tell who they are.
        await ShowFigures("elite-squads-from-afar", 0.6f, [.. races.Select(race => new FigureSheet.Row(race.Name,
            [.. types.Select(type => (LookFor(race.Id, usual.Faith, type), new FigurePose { Facing = 0.7f, Shoots = type.Ranged is not null }, gold))]))]);

        FaithDef[] faiths = [.. content.Faiths.Values.DistinctBy(faith => faith.Elements[0]).OrderBy(faith => faith.Id, StringComparer.Ordinal).Take(4)];
        UnitDef[] elites = [.. types.Where(type => type.Elite)];
        await ShowFigures("elite-squads-of-every-faith", 1.3f, [.. faiths.Select(faith => new FigureSheet.Row(content.Elements[faith.Elements[0]].Name, [.. elites.Select(type =>
            (LookFor(usual.LeadingRace, faith.Id, type), new FigurePose { Facing = 0.7f }, gold))]))]);

        foreach (RaceDef race in races)
        {
            (UnitDef Type, string Marks)[] all = [.. types.Select(type => (type, MarksOf(LookFor(race.Id, usual.Faith, type))))];
            foreach ((UnitDef elite, string marks) in all.Where(entry => entry.Type.Elite))
            {
                Check(!all.Any(other => other.Type != elite && other.Marks == marks), $"nobody of the {race.Name} looks like the {elite.Name}");
            }
        }

        await FightWithEliteSquads(elites);

        LookDef LookFor(string race, string faith, UnitDef type)
        {
            FactionDef faction = usual with { Faith = faith, Races = [race, race, race] };
            return content.LookOf(content.Units[content.VersionFor(faction, type.Id)], faction);
        }

        static string MarksOf(LookDef look)
        {
            Brush brush = new();
            new FigureModel(brush).Draw(look, default, Vector2.Zero, Colors.White);
            return $"{brush.Mark} {brush.BoundsOf((0, brush.Mark))}";
        }

        async Task ShowFigures(string name, float zoom, FigureSheet.Row[] rows)
        {
            CanvasLayer above = new() { Layer = 100 };
            above.AddChild(new FigureSheet(rows, zoom));
            main.AddChild(above);
            await Photograph(name);
            above.QueueFree();
        }
    }

    /// <summary>Every elite squad between ordinary ones, against ordinary troops.</summary>
    private async Task FightWithEliteSquads(UnitDef[] elites)
    {
        GameSession session = await WalkIntoBattle("elite-squads-world", before: AddEliteSquads);
        List<Squad> guards = session.Truth.SiteAt(session.Truth.State.Pending!.Target)!.Guards;
        Arrange(session, () =>
        {
            guards.Clear();
            guards.AddRange(((string[])["heavy-infantry", "light-infantry", "heavy-infantry", "heavy-cavalry", "archer", "heavy-infantry", "light-cavalry", "archer"]).Select(unit => Fresh(session, $"base:{unit}")));
        });
        await Choose("Fight");
        await Choose("Automatic");
        BattleView view = main.CurrentBattle!;
        await Photograph("elite-squads-before-the-battle");
        await RunUntil(view, () => view.Battle.IsOver || view.Battle.Figures.Count(figure => !figure.IsAlive) >= 3);
        await Photograph("elite-squads-in-battle");
        await RunUntil(view, () => view.Battle.IsOver);
        await WaitUntil(() => main.CurrentBattle is null);
        await Choose("Continue");

        void AddEliteSquads(GameSession session) => Arrange(session, () =>
        {
            List<Squad> army = session.HumanArmies.Single().Squads;
            army.RemoveRange(1, army.Count - 1);
            army.AddRange(elites.Select(unit => Fresh(session, unit.Id)));
            army.AddRange(((string[])["base:heavy-infantry", "base:heavy-cavalry"]).Select(unit => Fresh(session, unit)));
        });

        static Squad Fresh(GameSession session, string unit) => Squad.Fresh(session.Content, session.Truth.State.TakeId(), unit, level: 1);
    }
}
