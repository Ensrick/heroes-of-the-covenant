using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>What everybody carries, and whether one sees it.</summary>
internal sealed partial class SmokeTest
{
    private static readonly WeaponShape[] ForBlows =
        [WeaponShape.Sword, WeaponShape.Spear, WeaponShape.Axe, WeaponShape.Mace, WeaponShape.Hammer, WeaponShape.Dagger, WeaponShape.Club];

    private static readonly WeaponShape[] ForShots = [WeaponShape.Bow, WeaponShape.Crossbow, WeaponShape.Javelin, WeaponShape.ThrowingAxe];

    /// <summary>Whoever puts a faction together can read every choice in its list. Only with large text a pack can have names of races that are too long for that.</summary>
    /// <param name="except">What the list is called that has no room for its longest names.</param>
    private void CheckChoices(string except)
    {
        // The lists for the number of rivals and how hard they are stand between those of the player and those of the rivals.
        int count = FactionPicks.Names.Count;
        foreach ((int number, OptionButton list) in Lists.Where((_, place) => place < count || place >= count + 2).Index().Where(list => FactionPicks.Names[list.Index % count] != except))
        {
            Font font = list.GetThemeFont("font");
            float used = list.GetThemeStylebox("normal").GetMinimumSize().X + list.GetThemeIcon("arrow").GetWidth() + list.GetThemeConstant("h_separation");
            float most = main.GetViewport().GetVisibleRect().Size.X < FactionTable.LeastWidth && FactionPicks.Names[number % count].EndsWith(" race", StringComparison.Ordinal)
                ? FactionPicks.WidestRaceWithLargeText - used : float.PositiveInfinity;
            float needed = Enumerable.Range(0, list.ItemCount).Select(entry => font.GetStringSize(list.GetItemText(entry), fontSize: list.GetThemeFontSize("font_size")).X)
                .Where(name => name <= most).DefaultIfEmpty().Max();
            Check(needed <= list.Size.X - used, $"all of \"{FactionPicks.Names[number % count]}\" can be read, which needs {needed} of {list.Size.X - used} points");
        }
    }

    /// <summary>
    /// The window before a game says of people with both hands what they carry, and the same words stand in every explanation of a
    /// squad. In the open set those are dwarves. Whoever stands in for them can have other weapons.
    /// </summary>
    private async Task ReadWhatTheyCarry()
    {
        GameContent content = GameSession.LoadContent();
        FactionDef faction = Summary().Faction! with { Grip = Grip.BothHands };
        Control infantry = Summary().Explained[1];
        string carried = KitText.Describe(content, content.Units[content.VersionFor(faction, "base:light-infantry")], faction);
        Check(infantry.TooltipText.Contains(carried, StringComparison.Ordinal) && carried.Contains(" for both hands", StringComparison.Ordinal), $"one reads what the infantry carries, and not \"{infantry.TooltipText}\" without \"{carried}\"");
        await RestMouseOn(infantry);
        await Photograph("what-they-carry");
        string great = KitText.Describe(content, content.Units["base:dwarf-light-infantry"], faction);
        Check(great.StartsWith("Carries: great axes for both hands", StringComparison.Ordinal), $"dwarves have axes, and not \"{great}\"");
        string line = KitText.Describe(content, content.Units["base:dwarf-skirmisher"], faction with { Grip = Grip.Shield });
        Check(line == "Carries: axes, shields and throwing axes (+20 armour, -15% damage of blows)", $"and what a shield is good for, not \"{line}\"");
        string free = KitText.Describe(content, faction, isYours: true);
        Check(free == "Both hands: without shields your infantry have 20 less armour and do 18% more damage with blows.", $"and what both hands mean, not \"{free}\"");
    }

    /// <summary>A pack can have other pictures for those who fight with both hands, and one sees them as soon as somebody chooses that.</summary>
    private async Task ChooseBetweenPictures()
    {
        await Press(Key.Escape);
        await Choose("New game");
        await Choose("Random world");

        // The window still knows what somebody chose there before.
        Select(ListsOf(row: 0).Last(), "Shields");
        await NextFrames();
        Texture2D[] shields = Shown();
        await Photograph("pictures-with-shields");
        Select(ListsOf(row: 0).Last(), "Both hands");
        await NextFrames();
        Texture2D[] free = Shown();
        await Photograph("pictures-with-both-hands");
        Check(shields.Length == 1 && free.Length == 1 && shields[0] != free[0], "a pack shows with other pictures who has a shield and who fights with both hands");
        await Choose("Back");
        await Choose("Back");
        if (main.Dialog.Visible)
        {
            await Press(Key.Escape);
        }

        Check(!main.Dialog.Visible, "one gets back to the game from there");

        // Everybody in the first army who can choose. All whom the test paints look alike, so there is one picture for each choice.
        Texture2D[] Shown() =>
        [
            .. Summary().Explained.Take(5).Select(figure => figure.GetChild<Portrait>(0).Person).Where(person => person.Look.Great || person.Look.Shield != ShieldShape.None)
                .Select(person => person.Still?.Texture).OfType<Texture2D>().Distinct(),
        ];
    }

    /// <summary>
    /// The infantry of every race on both sides of one battle. A look has to tell who has shields and who fights with both hands,
    /// and what one sees has to be what counts.
    /// </summary>
    private async Task FightShieldsWithBothHands()
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        CampaignState state = session.Truth.State;
        GameContent content = session.Content;
        (Army ours, Army theirs) = (session.HumanArmies.Single(), RivalOf(session));
        string[] infantry = [.. content.Races.Values.OrderBy(race => race.Id, StringComparer.Ordinal).SelectMany(race =>
            ((string[])["base:light-infantry", "base:skirmisher", "base:heavy-infantry"]).Select(race.VersionOf))];
        Arrange(session, () =>
        {
            foreach (List<Squad> squads in (List<Squad>[])[ours.Squads, theirs.Squads])
            {
                squads.RemoveRange(1, squads.Count - 1);
                squads.AddRange(infantry.Select(unit => Squad.Fresh(content, state.TakeId(), unit, level: 1)));
            }

            theirs.Position = StepsFrom(session.Truth, ours.Position).First();
        });
        await SendToArmy(theirs.Position);
        await WaitUntil(() => main.Dialog.Visible);
        await Photograph("shields-and-both-hands-world");
        await Choose("Fight");
        BattleView view = main.CurrentBattle!;
        foreach (string unit in infantry)
        {
            BattleSquad[] both = [.. view.Battle.Squads.Where(squad => squad.Unit.Id == unit).OrderBy(squad => squad.Side == view.Side ? 0 : 1)];
            LookDef[] looks = [.. ((Army[])[ours, theirs]).Select(army => content.LookOf(content.Units[unit], session.FactionOf(army.Owner)))];
            Check(looks[0].Shield != ShieldShape.None && !looks[0].Great && looks[1].Great && looks[1].Shield == ShieldShape.None, $"one sees which {content.Units[unit].Name} has a shield");

            // The customs of a culture can be about armour, too.
            int[] customs = [.. ((Army[])[ours, theirs]).Select(army => SquadChange.Sum(content.ChangesOf(session.FactionOf(army.Owner)!, content.Units[unit])).Armour)];
            Check(both[0].Armour - customs[0] == both[1].Armour - customs[1] + content.Rules.Equipment.Shield!.Armour, $"and that one has more armour, {both[0].Armour} and not {both[1].Armour}");
        }

        await Photograph("shields-and-both-hands");
        await Choose("Automatic");
        await RunUntil(view, () => view.Battle.IsOver || view.Battle.Tick > 12 * Battle.TicksPerSecond);
        await Photograph("shields-and-both-hands-melee");
    }

    /// <summary>
    /// All weapons, both ways to fight and every race, side by side. An axe has to be an axe, and nobody may take people with
    /// shields for people who fight with both hands.
    /// </summary>
    private async Task LookAtEveryWeapon()
    {
        GameContent content = GameSession.LoadContent();
        (Color gold, Color red) = (new Color("e3c35b"), new Color("c8503c"));
        FactionDef usual = content.ReadyMadeFactions()[0];
        CultureDef[] cultures = [.. content.Cultures.Values.OrderBy(culture => culture.Id, StringComparer.Ordinal)];
        RaceDef[] races = [.. content.Races.Values.OrderBy(race => race.Id, StringComparer.Ordinal)];
        UnitDef[] types = [.. content.Units.Values.Where(unit => unit is { Conventional: true, Elite: false } && races.Any(race => race.Traits is null && race.Id == unit.Race)).OrderBy(unit => unit.Price).ThenBy(unit => unit.Id, StringComparer.Ordinal)];
        UnitDef[] captains = [.. content.Units.Values.Where(unit => unit is { Role: UnitRole.Champion, Race: null }).OrderBy(unit => unit.Id, StringComparer.Ordinal)];

        // At the size of a battle, from four sides: at rest, at rest, with a blow that has just landed, and while they throw.
        await Show("figures-in-battle", 1, [.. races.Index().SelectMany(race => Enum.GetValues<Grip>().Select(grip => new FigureSheet.Row(
            $"{race.Item.Name}, {KitText.NameOf(grip).ToLowerInvariant()}",
            [.. types.Where(type => type.Arms is { Hands: true }).SelectMany(type => Enumerable.Range(0, 5).Select(view => (
                LookOf(race.Index, type, grip), new FigurePose { Facing = 0.4f + (view * Mathf.Tau / 5), Strike = view == 2 ? 1 : 0, Swing = view == 2 ? 1 : 0, Shoots = view == 4, Aim = view == 4 ? 1 : 0 }, grip == Grip.Shield ? gold : red)))])))]);

        await Show("figures-weapons", 1.3f, [.. Enum.GetValues<Grip>().SelectMany(grip => ((int[])[0, -1]).Select(strike => new FigureSheet.Row(
            $"{KitText.NameOf(grip)}, {(strike == 0 ? "at rest" : "before and after a blow")}",
            [.. ForBlows.SelectMany((weapon, number) => Enumerable.Range(0, 2).Select(view => (
                new LookDef(Weapon: weapon, Shield: grip == Grip.Shield ? (ShieldShape)(1 + (number % 3)) : ShieldShape.None, Great: grip == Grip.BothHands && weapon.HasFamily(), Helmet: true),
                new FigurePose { Facing = strike == 0 ? 0.6f + (2.2f * view) : 0.3f, Strike = strike == 0 ? 0 : view == 0 ? -1 : 1, Swing = strike != 0 && view == 1 ? 0.6f : 0 }, grip == Grip.Shield ? gold : red)))])))]);

        await Show("figures-shots", 1.6f, [.. ((bool[])[false, true]).Select(isAiming => new FigureSheet.Row(
            isAiming ? "Ready to shoot" : "At rest",
            [.. ForShots.SelectMany(weapon => Enumerable.Range(0, 4).Select(view => (
                new LookDef(Weapon: WeaponShape.Sword, Shot: weapon, Shield: weapon.IsThrown() && view < 2 ? ShieldShape.Round : ShieldShape.None, Great: weapon.IsThrown() && view >= 2),
                new FigurePose { Facing = 0.5f + (view % 2 * 2.4f), Shoots = true, Aim = isAiming ? 1 : 0 }, view < 2 ? gold : red)))]))]);

        await Show("figures-peoples", 1.3f, [.. races.Index().Select(race => new FigureSheet.Row(
            $"{race.Item.Name}, {cultures[race.Index % cultures.Length].Name}",
            [.. types.Concat(captains).Select(unit => (LookOf(race.Index, unit, race.Index == 1 ? Grip.BothHands : Grip.Shield), new FigurePose { Facing = 0.8f, Shoots = unit.Ranged is not null }, race.Index == 1 ? red : gold))]))]);

        // Great weapons rise above the heads, so one sees them in a crowd as well.
        Brush brush = new();
        FigureModel model = new(brush);
        foreach (WeaponShape weapon in ForBlows.Where(weapon => weapon.HasFamily()))
        {
            float free = Reach(new LookDef());
            Check(Reach(new LookDef(Weapon: weapon, Great: true)) > free + 12, $"a great {weapon} rises above the head of whoever carries it");
            Check(Reach(new LookDef(Weapon: weapon, Great: true)) > Reach(new LookDef(Weapon: weapon)), $"a great {weapon} is larger than one for one hand");
        }

        // On cards of every size too, where nothing may cut off the point of a spear or the edge of a shield.
        PortraitPainter painter = new();
        foreach (Rect2 card in (Rect2[])[new(0, 0, 30, 40), new(0, 0, 44, 60), new(0, 0, 33, 76)])
        {
            foreach (WeaponShape weapon in ForBlows.Where(weapon => weapon.HasFamily()))
            {
                foreach (ShieldShape shield in Enum.GetValues<ShieldShape>())
                {
                    painter.Paint(new Person(new LookDef(Weapon: weapon, Shield: shield, Great: shield == ShieldShape.None, Helmet: true), gold), card, usual: 0.6f);
                    Check(card.Grow(3.5f).Encloses(painter.Shown), $"all of a {weapon} with {shield} shows on a card, not {painter.Shown} of {card}");
                }
            }
        }

        // How far it reaches up on the screen.
        float Reach(LookDef look)
        {
            brush.Clear();
            model.Draw(look, new FigurePose { Facing = 0.6f }, Vector2.Zero, gold);
            return -brush.BoundsOf((0, brush.Mark)).Position.Y;
        }

        LookDef LookOf(int race, UnitDef type, Grip grip)
        {
            FactionDef faction = usual with { Culture = cultures[race % cultures.Length].Id, Races = [races[race].Id, races[race].Id, races[race].Id], Grip = grip };
            return content.LookOf(content.Units[content.VersionFor(faction, type.Id)], faction);
        }

        async Task Show(string name, float zoom, FigureSheet.Row[] rows)
        {
            CanvasLayer above = new() { Layer = 100 };
            above.AddChild(new FigureSheet(rows, zoom));
            main.AddChild(above);
            await Photograph(name);
            above.QueueFree();
        }
    }
}
