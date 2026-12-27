using Covenant.Content;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>How cultures build and dress, and what bodies can look like. A figure is no larger than sixty points of the screen, so the pictures show that size, too.</summary>
internal sealed partial class SmokeTest
{
    /// <summary>With <c>--test-pack=FOLDER</c> the picture of the cultures shows those of that pack beside those of the game.</summary>
    private const string OfAPack = "--test-pack=";

    /// <summary>At this zoom somebody is about sixty points high.</summary>
    private const float AsInTheGame = 0.7f;

    private static readonly Color[] Sides = [new("c04a3a"), new("3f6fb5"), new("d6a53a"), new("4f9a5a"), new("8a5ab0"), new("d07a34"), new("4aa6a6"), new("b04a7a")];

    private async Task LookAtEveryCulture()
    {
        await LookAtWaysToBuild();
        await LookAtWaysToDress();
        await LookAtWaysToBe();
        await LookAtTheCulturesOfThePack();
    }

    /// <summary>Every roof on every base, with every wall, and everything that keeps and temples can be put together from.</summary>
    private async Task LookAtWaysToBuild()
    {
        LandmarkTop[] tops = Enum.GetValues<LandmarkTop>();
        LookSheet.Row[] houses =
        [
            .. Enum.GetValues<Footing>().Select(footing => new LookSheet.Row(
                $"Houses, {footing}",
                [.. Enum.GetValues<RoofShape>().SelectMany(roof => Enum.GetValues<WallFinish>().Where(finish => (int)finish % 2 == (int)footing % 2)
                    .Select(finish => new LookSheet.Cell(1, brush => new Scenery(brush).Home(Of(new BuildDef(roof, Finish: finish, Stands: footing)), Vector2.Zero, 1.2f, (int)roof))))], 0.72f)),
        ];
        LookSheet.Row[] landmarks =
        [
            .. ((int[])[0, 2, LandmarkDef.MostSteps]).Select(steps => new LookSheet.Row(
                $"On the map, {steps} steps",
                [.. tops.Select(top => new LookSheet.Cell(1, brush => new Scenery(brush).Place(PlaceShape.Temple, Vector2.Zero, Sides[0], 0, Of(new BuildDef(RoofShape.Hipped, Temple: new LandmarkDef(top, steps))))))], 0.72f)),
            new LookSheet.Row("In a town, steep", [.. tops.Select(top => new LookSheet.Cell(0.8f, brush => new Scenery(brush).Keep(Of(new BuildDef(RoofShape.Raised, Keep: new LandmarkDef(top, 1, 15_000))), Vector2.Zero, 1, Sides[1])))], 0.8f),
        ];
        await ShowLooks("ways-to-build", [.. houses, .. landmarks]);

        // Whatever a culture says, it keeps to the room that is there for a place, or it would hide those beside it.
        (float reach, float height) = Scenery.MeasuresOf(PlaceShape.Temple);
        Brush painted = new();
        foreach ((LandmarkTop top, int steps) in tops.SelectMany(_ => Enumerable.Range(0, LandmarkDef.MostSteps + 1), (top, steps) => (top, steps)))
        {
            painted.Clear();
            new Scenery(painted).Place(PlaceShape.Temple, Vector2.Zero, Sides[0], 0, Of(new BuildDef(Temple: new LandmarkDef(top, steps, BuildDef.MostSlope))));
            Rect2 shown = painted.BoundsOf((0, painted.Mark));
            Vector2 most = new(((reach * 1.42f) + 0.12f) * Ground.TileWidth / 2 * 1.42f, -Ground.ToView(-reach, -reach, height + 0.35f).Y);
            Check(-shown.Position.X <= most.X && shown.End.X <= most.X && -shown.Position.Y <= most.Y, $"a temple of the kind {top} on {steps} steps keeps to its room, and {shown} is not more than {most}");
        }

        static BuildStyle Of(BuildDef build) => new(HouseShape.Gabled, build);
    }

    /// <summary>Every cap and helmet with every rim, every cut and every shield. Nothing of it may be cut off on a card, and no bar may lie on it.</summary>
    private async Task LookAtWaysToDress()
    {
        LookDef plain = new(Weapon: WeaponShape.Sword);
        HeadDef[] heads =
        [
            .. Enum.GetValues<HeadRim>().SelectMany(_ => Enum.GetValues<HeadTop>(), (rim, top) => new HeadDef(top, rim, 7000)).Where(head => head is not { Top: HeadTop.None, Rim: HeadRim.None }),
        ];
        DressDef[] cuts = [.. Enum.GetValues<CutShape>().Select(cut => new DressDef(Cut: cut, Second: "8a4a2e"))];
        LookDef[] clothes = [.. cuts.SelectMany(dress => (LookDef[])[plain with { Dress = dress }, plain with { Dress = dress, Armoured = true, Helmet = true }])];
        LookDef[] riders = [.. cuts.Select(dress => plain with { Dress = dress, Mount = BodyShape.Horse, Weapon = WeaponShape.Spear })];
        LookDef[] shields = [.. Enum.GetValues<ShieldShape>().Where(shield => shield != ShieldShape.None).Select(shield => plain with { Shield = shield, Weapon = WeaponShape.Spear })];
        LookDef[] capped = [.. heads.Select(head => plain with { Helmet = head.Rim is HeadRim.Neck or HeadRim.Face, Dress = new DressDef(head with { Rim = head.Rim == HeadRim.Face ? HeadRim.None : head.Rim }, head, Second: "8a4a2e") })];
        await ShowLooks("ways-to-dress",
        [
            RowOf("Caps and helmets", capped[..(capped.Length / 2)], AsInTheGame), RowOf(string.Empty, capped[(capped.Length / 2)..], AsInTheGame),
            RowOf("Clothes and shields", [.. clothes, .. shields], AsInTheGame), RowOf("Riders", [.. riders, .. riders], AsInTheGame),
        ]);
        await ShowLooks("ways-to-dress-large", [RowOf("Caps and helmets", [.. capped.Where((_, number) => number % 4 == 0)], 1.7f), RowOf("Shields", shields, 1.7f), RowOf("Clothes", clothes, 1.7f), RowOf("Riders", riders, 1.3f)]);

        Brush brush = new();
        FigureModel model = new(brush);
        PortraitPainter painter = new();
        foreach (LookDef look in (LookDef[])[.. capped, .. clothes, .. riders, .. shields])
        {
            brush.Clear();
            model.Draw(look with { Weapon = WeaponShape.None, Shield = ShieldShape.None }, new FigurePose { Facing = 0.6f }, Vector2.Zero, Sides[0]);
            float top = Ground.ToView(0, 0, FigureModel.HeightOf(look)).Y;
            Check(brush.BoundsOf((0, brush.Mark)).Position.Y > top - 6, $"{look.Dress} stands no higher than {top}, where the bar begins, and not {brush.BoundsOf((0, brush.Mark))}");
            foreach (Rect2 card in (Rect2[])[new(0, 0, 30, 40), new(0, 0, 44, 60), new(0, 0, 33, 76)])
            {
                // Long weapons go past the edge of every card. Whoever has a shield as well is drawn small enough for both.
                painter.Paint(new Person(look.Shield == ShieldShape.None ? look with { Weapon = WeaponShape.None } : look, Sides[0]), card, usual: 0.6f);
                Check(card.Grow(3.5f).Encloses(painter.Shown), $"all of {look} shows on a card, not {painter.Shown} of {card}");
            }
        }

        static LookSheet.Row RowOf(string name, LookDef[] looks, float zoom) => new(name, [.. looks.Select((look, number) => CellOf(look, new FigurePose { Facing = number % 2 == 0 ? 0.5f : 1.3f }, zoom, Sides[1]))]);
    }

    /// <summary>What a race or a creature can have that others have not, while it stands, on the way, when it strikes and when it lies on the ground.</summary>
    private async Task LookAtWaysToBe()
    {
        LookDef person = new(Weapon: WeaponShape.Sword, Hair: "4a2f1c");
        (string Name, LookDef Look)[] bodies =
        [
            ("Wings of feathers", person with { Wings = WingShape.Feathers }), ("Wings of skin, tail", person with { Wings = WingShape.Skin, Tail = true, Horn = true, Skin = "8a5a4a" }),
            ("Muzzle, hooves", person with { Snout = SnoutShape.Muzzle, Legs = LegShape.Hooves, Horn = true, Skin = "8a6a4a" }), ("Beak", person with { Snout = SnoutShape.Beak }),
            ("Smoke", person with { Legs = LegShape.Smoke, Skin = "cfe0ea" }), ("Joined", person with { Joined = true, Mount = BodyShape.Horse, Weapon = WeaponShape.Spear, Shield = ShieldShape.Round }),
            ("Bird", new LookDef(Body: BodyShape.Bird, Skin: "7a5a3a", Mane: true)), ("Dragon", new LookDef(Body: BodyShape.Dragon, Skin: "4f7a5a", Horn: true)),
            ("Dragon with wings", new LookDef(Body: BodyShape.Dragon, Skin: "9a4a3a", Horn: true, Wings: WingShape.Skin)), ("Serpent", new LookDef(Body: BodyShape.Serpent, Skin: "4a8a9a", Horn: true, Mane: true)),
            ("Hound with a muzzle", new LookDef(Body: BodyShape.Hound, Skin: "6a4a34", Snout: SnoutShape.Muzzle)), ("Cat with wings and a beak", new LookDef(Body: BodyShape.Cat, Skin: "c08a4a", Wings: WingShape.Feathers, Snout: SnoutShape.Beak)),
            ("Horse with wings", new LookDef(Body: BodyShape.Horse, Skin: "e8e4dc", Mane: true, Wings: WingShape.Feathers)), ("Horse with a horn", new LookDef(Body: BodyShape.Horse, Skin: "e8e4dc", Mane: true, Horn: true)),
        ];
        FigurePose[] poses =
        [
            new() { Facing = 0.4f }, new() { Facing = 2.6f }, new() { Facing = 0.4f, Pace = 1, Stride = 1.1f }, new() { Facing = 0.4f, Strike = 1, Swing = 0.4f }, new() { Facing = 0.4f, Fall = 1, Shade = 0.3f },
        ];
        await ShowLooks("ways-to-be", [.. bodies.Select(body => new LookSheet.Row(body.Name, [.. poses.Select(pose => CellOf(body.Look, pose, 0.95f, Sides[0]))], 0.84f))], columns: 2);

        PortraitPainter painter = new();
        foreach ((string name, LookDef look) in bodies)
        {
            foreach (Rect2 card in (Rect2[])[new(0, 0, 30, 40), new(0, 0, 44, 60)])
            {
                painter.Paint(new Person(look, Sides[0]), card, usual: 0.6f);
                Check(card.Grow(4.5f).Encloses(painter.Shown), $"all of the body \"{name}\" shows on a card, not {painter.Shown} of {card}");
            }
        }
    }

    /// <summary>
    /// Each culture with a town, a village and a temple as on the map, and some of its troops, each side of it in a row of its own. Nobody
    /// may take one of them for another.
    /// </summary>
    private async Task LookAtTheCulturesOfThePack()
    {
        const int OnASheet = 12;
        GameContent content = ContentOfThePack();
        FactionDef any = content.ReadyMadeFactions()[0];
        UnitDef[] all = [.. content.Units.Values.Where(unit => unit is { Conventional: true, Elite: false } && unit.Id == unit.Type).OrderBy(unit => unit.Price).ThenBy(unit => unit.Id, StringComparer.Ordinal)];
        string[] types =
        [
            .. ((UnitDef[])[all.First(unit => unit.Role == UnitRole.Infantry), all.Last(unit => unit.Role == UnitRole.Infantry), all.First(unit => unit.Ranged is not null), all.Last(unit => unit.Role == UnitRole.Cavalry)]).Select(unit => unit.Id),
        ];
        string captain = content.Units.Values.First(unit => unit is { Role: UnitRole.Champion, Race: null }).Id;
        FactionDef[] peoples =
        [
            .. content.Cultures.Values.OrderBy(culture => culture.Build is null && culture.Dress is null).ThenBy(culture => culture.Id, StringComparer.Ordinal).SelectMany(culture => content.Faiths.Values.OrderBy(faith => faith.Id, StringComparer.Ordinal)
                .DistinctBy(faith => culture.Sides?.Index().Where(side => side.Item.Fits(faith)).Select(side => side.Index).FirstOrDefault(-1) ?? -1)
                .Select(faith => any with { Name = culture.Name, Culture = culture.Id, Faith = faith.Id, Grip = Grip.Shield, Races = [.. Enumerable.Repeat(RaceOf(culture), any.Races.Count)] })),
        ];
        foreach ((int sheet, FactionDef[] some) in peoples.Chunk(OnASheet).Index())
        {
            await ShowLooks($"cultures-of-the-pack-{sheet + 1}", [.. some.Select((people, number) => RowOf(people, Sides[number % Sides.Length]))], columns: 2);
        }

        // Cultures that say nothing look like others, and all that say something are different at first sight.
        string[] villages = [.. peoples.Select(content.StyleOf).Where(style => style.Building.Build is not null).Select(style => MarksOf(brush => new Scenery(brush).Place(PlaceShape.Village, Vector2.Zero, Sides[0], 0, style.Building)))];
        string[] troops = [.. peoples.Where(people => content.StyleOf(people).Dress is not null).Select(people => MarksOf(brush => new FigureModel(brush).Draw(LookOf(people, types[0]), default, Vector2.Zero, Sides[0])))];
        Check(troops.Distinct().Count() == troops.Length, "no two cultures with clothes of their own look alike");
        Check(villages.Distinct().Count() > 1 || villages.Length < 2, "not all villages look alike");

        string RaceOf(CultureDef culture) => culture.Races.FirstOrDefault(race => content.Races[race].Traits is null) ?? culture.Races[0];

        LookDef LookOf(FactionDef people, string type) => content.LookOf(content.Units[content.VersionFor(people, type)], people);

        LookSheet.Row RowOf(FactionDef people, Color side)
        {
            BuildStyle style = content.StyleOf(people).Building;
            LookSheet.Cell[] places = [.. ((PlaceShape[])[PlaceShape.Castle, PlaceShape.Village, PlaceShape.Temple]).Select(place => new LookSheet.Cell(0.95f, brush => new Scenery(brush).Place(place, Vector2.Zero, side, 1, style), place == PlaceShape.Temple ? 1.5f : 1.9f))];
            return new LookSheet.Row($"{people.Name}, {content.Faiths[people.Faith].Name}", [.. places, .. types.Append(captain).Select(type => CellOf(LookOf(people, type), new FigurePose { Facing = 0.7f }, AsInTheGame, side))], 0.74f);
        }

        static string MarksOf(Action<Brush> paint)
        {
            Brush brush = new();
            paint(brush);
            return $"{brush.Mark} {brush.BoundsOf((0, brush.Mark))}";
        }
    }

    /// <summary>That of the game, and with it the pack that the command line names.</summary>
    private static GameContent ContentOfThePack()
    {
        string? pack = Array.Find(OS.GetCmdlineUserArgs(), argument => argument.StartsWith(OfAPack, StringComparison.Ordinal))?[OfAPack.Length..];
        return pack is null ? GameSession.LoadContent() : ContentLoader.Load([.. ContentLoader.PacksIn(GameSession.ContentFolder), pack]);
    }

    private static LookSheet.Cell CellOf(LookDef look, FigurePose pose, float zoom, Color side) => new(zoom, brush =>
    {
        brush.Disc(Vector2.Zero, look.Mount is null ? 0.35f : 0.5f, new Color(0, 0, 0, 0.32f));
        new FigureModel(brush) { Outline = Math.Clamp(1 / zoom, 0.7f, 1.8f) }.Draw(look, pose, Vector2.Zero, side);
    });

    private async Task ShowLooks(string name, LookSheet.Row[] rows, int columns = 1)
    {
        CanvasLayer above = new() { Layer = 100 };
        above.AddChild(new LookSheet(rows, columns));
        main.AddChild(above);
        await Photograph(name);
        above.QueueFree();
    }
}
