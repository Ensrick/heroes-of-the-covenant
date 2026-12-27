using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>Workshops in the guilds: where they stand in a town, how the list leads to the best of them, and whom of them the player asks.</summary>
internal sealed partial class SmokeTest
{
    private static readonly string[] AllWorkshops = ["Weaponsmith", "Armourer", "Bowyer", "Fletcher"];

    /// <param name="pictures">What the names of the pictures begin with.</param>
    private async Task UseWorkshops(string pictures)
    {
        await MakeAHallLarger(pictures);
        await FollowTheWayToTheBestWorkshop();
        await AskSomeOfTheWorkshops(pictures);
        await AskWorkshopsThatMakeNothingForAnybody(pictures);
        await OpenAGameWithSmiths(pictures);
    }

    /// <summary>
    /// Whatever makes a building larger stands on the same plot. Two clicks on a hall that stands begin the next one, the hall stays where
    /// it is meanwhile, and the list has a card for every step.
    /// </summary>
    private async Task MakeAHallLarger(string pictures)
    {
        (GameSession session, Player player, Site capital) = await BeginWithGold(5000);
        TownScreen town = main.TownScreen;
        TownPicture picture = town.Picture;
        (BuildingDef hall, BuildingDef larger, BuildingDef smith) = (BuildingOf(session, "warriors-hall"), BuildingOf(session, "warriors-hall-2"), BuildingOf(session, "weaponsmith"));
        BuildingDef[] district = [.. session.Truth.BuildingsFor(capital).Where(building => building.District == hall.District)];
        await Choose("Enter town");
        await ShowGuildOf(hall);
        int standing = picture.Buildings.Count();
        Vector2 plot = town.PlotOnScreen(hall.Id);
        Check(district.Where(building => building.Rebuilds).All(building => town.PlotOnScreen(building.Id) == town.PlotOnScreen(building.After!)) && town.PlotOnScreen(smith.Id) != plot,
            "every building that makes another one larger stands on the plot of that one, and nothing else does");
        Check(Find<Button>(town).OfType<BuildingCard>().Select(card => card.Text).SequenceEqual(district.Select(building => building.Name)), "the list has a card for each of them");

        // The plot speaks of what can come next, and says that something stands there already.
        string about = picture._GetTooltip(picture.GetGlobalTransformWithCanvas().AffineInverse() * plot);
        Check(about.StartsWith($"{hall.Name} stands.\n{larger.Name}: {ConstructionText.CostOf(larger.Price, larger.Turns)}\n", StringComparison.Ordinal), $"the explanation says what stands and what can come next, not \"{about}\"");
        await MoveMouse(plot, Vector2.One, 0);
        Check(CardOf(larger).IsLit && !CardOf(hall).IsLit, "the mouse on the plot lights up the card of what comes next");
        await Click(plot);
        Check(picture.Plate == $"{larger.Name}\n{ConstructionText.CostOf(larger.Price, larger.Turns)}\nClick again to build", $"the plate says what it takes, not \"{picture.Plate}\"");
        await Photograph($"{pictures}hall-to-build");
        await Click(plot);
        Check(player.Gold == 5000 - larger.Price && capital.UnderWay is [{ Building: "base:warriors-hall-2" }], "a second click on the hall that stands begins the larger one");
        Check(picture.Buildings.Count() == standing, "the hall stays where it is while it is made larger");
        CheckNotesOf(picture, 1);
        await Photograph($"{pictures}hall-under-way");

        // One more click asks what to do with it, like everywhere else.
        await Click(plot);
        Check(picture.Plate == $"{larger.Name}\n{ConstructionText.Left(larger.Turns)}\nClick again to call off", $"the plate speaks of what is being built, not \"{picture.Plate}\"");
        await Click(plot);
        Check(main.Dialog.Visible, "the game asks before it calls anything off");

        // Older saved games have workshops under way for which nobody has paid, and so has whoever wins a town.
        Check(ConstructionText.Refund(session.View, capital.UnderWay[0] with { Paid = 0 }) == "Nothing comes back, because you have paid nothing for it since this place became yours.", "nobody reads of another owner who never was there");
        await Choose("Go on building");
        await Press(Key.Escape);

        // The news lead to the building that stands now, and not to the next one.
        LetItStand(session, capital);
        await LookAt(capital);
        await Choose("Enter town");
        await ShowGuildOf(smith);
        town.PointAt(larger);
        await NextFrames();
        Check(town.Marked?.Text == larger.Name && picture.Plate.Length == 0, $"whoever is led to what stands reads nothing about the next step: \"{picture.Plate}\"");
        await Press(Key.Escape);

        // With everything built each branch is as large as it can be, and a click on it does nothing any more.
        Arrange(session, () =>
        {
            foreach (BuildingDef building in session.Truth.BuildingsFor(capital).Where(building => session.Content.Districts[building.District].Main is not null && !capital.Buildings.Contains(building.Id)).ToArray())
            {
                capital.Buildings.Add(building.Id);
            }
        });
        await LookAt(capital);
        await Choose("Enter town");

        // Where many buildings stand, some cover others. A part of every one can still be clicked, or finding a spot for it would fail.
        Check(capital.Buildings.Select(town.PlotOnScreen).Distinct().Count() > 1, "every building has a spot for the mouse");
        foreach ((string building, string last, string name) in ((string, string, string)[])[("weaponsmith", "weaponsmith-3", "warriors"), ("bowyer", "bowyer-3", "thieves")])
        {
            (BuildingDef first, BuildingDef best) = (BuildingOf(session, building), BuildingOf(session, last));
            await ShowGuildOf(first);
            (int gold, Vector2 at) = (player.Gold, town.PlotOnScreen(first.Id));
            await Click(at);
            await Click(at);
            Check(picture.Plate == $"{best.Name}\nbuilt" && player.Gold == gold && capital.UnderWay.Count == 0, $"nothing is left to build there: \"{picture.Plate}\"");
            string once = BuildingText.Of(session.View, capital, first)[^1];
            Check(once.StartsWith("Costs ", StringComparison.Ordinal) && BuildingText.Of(session.View, capital, best)[^1] == once.Replace(" per turn", " more per turn", StringComparison.Ordinal),
                $"the card of a later step says that it costs this on top of \"{once}\"");
            CheckPlateOf(picture);
            town.PointAt(best);
            await IsLedTo(capital, best);
            await Photograph($"{pictures}town-{name}");
        }

        await Press(Key.Escape);
    }

    /// <summary>Whoever wants the best workshop makes it the goal, and the list names one step after the other over both halls until it stands.</summary>
    private async Task FollowTheWayToTheBestWorkshop()
    {
        (GameSession session, _, Site capital) = await BeginWithGold(5000);
        BuildingDef best = BuildingOf(session, "weaponsmith-3");
        string goal = $"For the {best.Name}";
        await Choose("Enter town");
        await ShowGuildOf(best);
        await Choose(best.Name);
        await Press(Key.Escape);
        List<string> way = [];
        while (!capital.Buildings.Contains(best.Id) && way.Count < 9)
        {
            await LookAt(capital);
            BuildingDef next = session.Content.Buildings.Values.Single(building => RowOf(goal)?.Detail == $"{building.Name}, {building.Price} gold" || (building == best && RowOf(goal)?.Detail == $"{building.Price} gold"));
            way.Add(next.Id);
            RowOf(goal)!.Pressed!();
            await IsLedTo(capital, next);
            await Choose(next.Name);
            await Press(Key.Escape);
            LetItStand(session, capital);
        }

        Check(way.Count == 5 && way[0] == "base:warriors-hall-2" && way[1] == "base:weaponsmith" && way[^1] == best.Id && capital.Buildings.Contains("base:warriors-hall-3"),
            $"the way to the best workshop goes over both halls: {string.Join(", ", way)}");
    }

    /// <summary>
    /// Everybody who works at a place has a button in the window that equips an army. Whoever does not want to pay for all of it has some
    /// of them do without, and then the things of a squad can be of different quality.
    /// </summary>
    private async Task AskSomeOfTheWorkshops(string pictures)
    {
        (GameSession session, Player player, Site capital) = await BeginWithGold(5000);
        Army army = session.HumanArmies.Single();
        Arrange(session, () =>
        {
            capital.Buildings.AddRange(["base:warriors-hall-2", "base:thieves-hall-2", "base:weaponsmith", "base:armourer", "base:bowyer", "base:fletcher", "base:enchanter"]);
            army.Position = capital.Position;
            army.Squads.RemoveRange(1, army.Squads.Count - 1);
            army.Squads.AddRange(ManySquads.Select((unit, number) => Squad.Fresh(session.Content, session.Truth.State.TakeId(), unit, level: 1 + (number % 3))));
        });
        await LookAt(capital);
        await Choose("Equip");
        Check(AllWorkshops.Append("Enchanter").All(name => ButtonNamed(name).ButtonPressed) && WordsInDialog().Any(words => words.Contains("\nHere work: Weaponsmith up to +1, Armourer up to +1, Bowyer up to +1, Fletcher up to +1, Enchanter up to +1.", StringComparison.Ordinal)),
            $"everybody who works there has a button, and all of them work: {string.Join(" | ", Find<Button>(main.Dialog.Panel).Select(button => button.Text))}");
        await RestMouseOn(ButtonNamed("Weaponsmith"));
        Check(ButtonNamed("Weaponsmith").TooltipText == "Weaponsmith, up to +1: with every + your squads do 15% more damage with blows.\nA click leaves it out.", $"its button says what it is good for, not \"{ButtonNamed("Weaponsmith").TooltipText}\"");
        await Photograph($"{pictures}workshops-five");
        await MoveMouse(new Vector2(60, 60), by: Vector2.One, held: 0);

        // Without the armourer everybody pays less and gets no armour. The Enchanter is left out as well.
        await Choose("Armourer");
        await Choose("Enchanter");
        int price = session.View.SmithOffersAt(capital, kinds: GearKinds.Weapon | GearKinds.Bow | GearKinds.Arrows).Sum(offer => offer.Price);
        Check(!ButtonNamed("Armourer").ButtonPressed && !ButtonNamed("Enchanter").ButtonPressed && ButtonNamed("Bowyer").ButtonPressed && ButtonNamed("Light Infantry, level 1").Text.Contains("\nweapons +1: ", StringComparison.Ordinal)
            && ButtonNamed("Archer, level 2").Text.Contains("\nweapons +1, aim +1,\nshots +1: ", StringComparison.Ordinal),
            $"whoever is left out does nothing for anybody, not \"{ButtonNamed("Light Infantry, level 1").Text}\" and \"{ButtonNamed("Archer, level 2").Text}\"");
        await Photograph($"{pictures}workshops-some");
        await Choose($"Equip all 10 squads: {EffectText.Gold(price)} gold");
        Check(player.Gold == 5000 - price && main.Message == "10 squads have better weapons, aim and shots now, +1." && army.Squads.Count(squad => squad.Kit is { Craft: 1, Armour: 0, Blessing: 0 }) == 10,
            $"they get what the others make for {price} gold: \"{main.Message}\", {string.Join(" ", army.Squads.Select(squad => $"{squad.Unit} {squad.Kit}"))}");

        // With better workshops the numbers of one squad differ, on its card as well as in the window.
        Arrange(session, () => capital.Buildings.AddRange(["base:weaponsmith-2", "base:warriors-hall-3", "base:weaponsmith-3", "base:fletcher-2"]));
        await LookAt(capital);
        Check(main.Squads.Any(card => card.Visible && card.TooltipText.Contains("Carries: weapons +1, aim +1, shots +1 (", StringComparison.Ordinal)), "the card of a squad names each kind for itself where they differ");
        await Choose("Equip");
        Check(ButtonNamed("Archer, level 2").Text.Contains("\nweapons +3, armour +1,\nshots +2, enchanted +1", StringComparison.Ordinal), $"a card has a number for every kind, not \"{ButtonNamed("Archer, level 2").Text}\"");
        await ScrollTo(ButtonNamed("Archer, level 2"));
        await RestMouseOn(ButtonNamed("Archer, level 2"));
        Check(ButtonNamed("Light Infantry, level 1").TooltipText.Contains("is drawn by lot, from ", StringComparison.Ordinal) && !ButtonNamed("Archer, level 2").TooltipText.Contains("by lot", StringComparison.Ordinal),
            $"only infantry draws its weapons by lot, and archers get better ones of the same kind: \"{ButtonNamed("Archer, level 2").TooltipText}\"");
        await Photograph($"{pictures}workshops-mixed");
        await MoveMouse(new Vector2(60, 60), by: Vector2.One, held: 0);

        // Somebody has to work, so the last button stays down.
        foreach (string name in (string[])["Weaponsmith", "Armourer", "Fletcher"])
        {
            await Choose(name);
        }

        await Choose("Enchanter");
        Check(ButtonNamed("Enchanter").ButtonPressed && !ButtonsNamed("Bowyer").Any() && !AllWorkshops.Except(["Bowyer"]).Any(name => ButtonNamed(name).ButtonPressed) && !ButtonsNamed("Both hands").Any(),
            "the last of them cannot be left out, whoever can do nothing more has no button, and without new weapons nobody fights in another way");
        await Press(Key.Escape);
    }

    /// <summary>A town with nobody but a bowyer has nothing for an army that never shoots, and the window says so.</summary>
    private async Task AskWorkshopsThatMakeNothingForAnybody(string pictures)
    {
        (GameSession session, _, Site capital) = await BeginWithGold(5000);
        Army army = session.HumanArmies.Single();
        Arrange(session, () =>
        {
            capital.Buildings.AddRange(["base:thieves-hall-2", "base:bowyer"]);
            army.Position = capital.Position;
            army.Squads.RemoveRange(1, army.Squads.Count - 1);
            army.Squads.AddRange(((string[])["base:light-infantry", "base:heavy-infantry", "base:light-cavalry"]).Select(unit => Squad.Fresh(session.Content, session.Truth.State.TakeId(), unit, level: 1)));
        });
        await LookAt(capital);
        Check(!main.TurnList.Rows.Any(row => row.Text.StartsWith("Equip: ", StringComparison.Ordinal)), "the list does not lead anybody to workshops that have nothing for them");
        await Choose("Equip");
        Check(WordsInDialog().Any(words => words.EndsWith("\nBowyer, up to +1: with every + your squads shoot 10% farther and hit 8 more times in 100 shots.", StringComparison.Ordinal))
            && ((string[])["Light Infantry, level 1", "Heavy Infantry, level 1", "Light Cavalry, level 1"]).All(name => ButtonNamed(name) is { Disabled: true } card && card.Text.Contains("nothing for them here", StringComparison.Ordinal))
            && !Find<Button>(main.Dialog.Panel).Any(button => button.Text.StartsWith("Equip ", StringComparison.Ordinal)) && !ButtonsNamed("Bowyer").Any() && !ButtonsNamed("Both hands").Any(),
            $"the window says what a bowyer is good for, and that nobody here needs one, not \"{string.Join(" | ", WordsInDialog())}\"");
        await Photograph($"{pictures}workshops-for-nobody");
        await Press(Key.Escape);
    }

    /// <summary>A game from before there were workshops in the guilds opens with them, and its owner reads what has become of the smiths.</summary>
    private async Task OpenAGameWithSmiths(string pictures)
    {
        (GameSession session, _, Site capital) = await BeginWithGold(500);
        Arrange(session, () =>
        {
            capital.Buildings.AddRange(["base:smithy", "base:weaponsmiths"]);
            session.Truth.State.Edition = 1;
        });
        await Press(Key.F5);
        await Press(Key.F9);
        Site now = main.Session!.HumanPlaces.Single();
        Check(main.Session != session && now.Buildings.Contains("base:weaponsmith-2") && now.Buildings.Contains("base:armourer-2") && now.Buildings.Contains("base:warriors-hall-2"), $"the smiths have become workshops: {string.Join(", ", now.Buildings)}");
        Check(main.Message == $"Your smiths make better weapons and armour in the guilds now: Weaponsmith II and Armourer II in {now.Name}. They need 8 armaments per turn.", $"the top line says what has become of them, not \"{main.Message}\"");
        await Photograph($"{pictures}workshops-old-game");

        // Later the temples gave the magic in weapons to the guild of the mages. Whoever had one reads that, too, with all that came along.
        Arrange(main.Session!, () =>
        {
            now.Buildings.RemoveAll(id => main.Session!.Content.Buildings[id] is { WorksForSquads: true } || id == "base:mages-tower");
            now.Buildings.AddRange(["base:town-temple", "base:shrines"]);
            main.Session!.Truth.State.Edition = 2;
        });
        await Press(Key.F5);
        await Press(Key.F9);
        now = main.Session!.HumanPlaces.Single();
        Check(now.Buildings.Contains("base:enchanter-2") && now.Buildings.Contains("base:weaponsmith") && now.Buildings.Contains("base:mages-tower-2"), $"the temple has given its magic to an Enchanter: {string.Join(", ", now.Buildings)}");
        Check(main.Message == $"The guild of the mages enchants weapons and armour now, and no longer a temple: Enchanter II, Weaponsmith and Mages' tower in {now.Name}. They need 2 armaments, 11 crystal per turn.", $"the top line says what has become of it, not \"{main.Message}\"");
        await Photograph($"{pictures}enchanter-old-game");

        // A game from before both reads of both at once, and nobody says that the mages have made its workshops.
        Arrange(main.Session!, () =>
        {
            now.Buildings.RemoveAll(id => main.Session!.Content.Buildings[id] is { WorksForSquads: true } || id.StartsWith("base:mages-tower", StringComparison.Ordinal));
            main.Session!.Truth.State.Edition = 1;
        });
        await Press(Key.F5);
        await Press(Key.F9);
        now = main.Session!.HumanPlaces.Single();
        Check(main.Message == $"Your smiths make better weapons and armour in the guilds now, and the mages enchant them instead of a temple: Weaponsmith II, Armourer II, Enchanter II and Mages' tower in {now.Name}. They need 8 armaments, 11 crystal per turn.", $"the top line says what has become of smiths and temple, not \"{main.Message}\"");
        await Photograph($"{pictures}enchanter-oldest-game");
    }

    /// <summary>A new game with so much gold, with the capital in the middle of the screen.</summary>
    private async Task<(GameSession Session, Player Player, Site Capital)> BeginWithGold(int gold)
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        await WaitUntil(() => main.IsPlayersTurn);
        Player player = session.Truth.State.Players[session.HumanPlayer];
        Site capital = session.HumanPlaces.Single();
        Arrange(session, () => GiveGold(session, gold));
        await LookAt(capital);
        return (session, player, capital);
    }

    private static BuildingDef BuildingOf(GameSession session, string name) => session.Content.Buildings[$"base:{name}"];
}
