using Covenant.Content;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>The land around the homes of cultures that name colours for it, and whether one still sees everything on it.</summary>
internal sealed partial class SmokeTest
{
    /// <summary>A dark colour that a pack could give to open ground.</summary>
    private const string BlackSand = "584638";

    /// <summary>
    /// The open set has none of its own, so this takes what the test pack says: first all lands side by side, and then a world for two
    /// peoples whose land is different.
    /// </summary>
    private async Task LookAtTheLandOfEveryHome()
    {
        await LeaveTheUsualLandAsItIs();
        GameContent content = ContentOfThePack();
        FactionDef any = content.ReadyMadeFactions()[0];
        FactionDef[] peoples =
        [
            .. content.Cultures.Values.OrderBy(culture => culture.Id, StringComparer.Ordinal).SelectMany(culture => content.Faiths.Values.OrderBy(faith => faith.Id, StringComparer.Ordinal)
                .Select(faith => any with { Name = $"{culture.Name}, {faith.Name}", Culture = culture.Id, Faith = faith.Id }))
                .Where(people => content.StyleOf(people).Land is not null).DistinctBy(people => (people.Culture, TextOf(content.StyleOf(people).Land!))),
        ];
        Check(peoples.Length > 1 || !OS.GetCmdlineUserArgs().Any(argument => argument.StartsWith(OfAPack, StringComparison.Ordinal)), "the test pack has two cultures or sides with land of their own");
        await ShowTheirLands(content, peoples);
        if (peoples.Length > 1)
        {
            await LiveOnDifferentLand(content, any with { Name = "Order", Culture = peoples[1].Culture, Faith = peoples[1].Faith }, any with { Name = "Others", Color = "3a6fc0", Culture = peoples[0].Culture, Faith = peoples[0].Faith });

            // Nothing of their land stays when the next game begins.
            await LeaveTheUsualLandAsItIs();
        }

        static string TextOf(IReadOnlyDictionary<string, string> land) => string.Join(' ', land.OrderBy(own => own.Key, StringComparer.Ordinal).Select(own => $"{own.Key} {own.Value}"));
    }

    /// <summary>Without any colours of a culture each tile has exactly that of its terrain. In the open set nobody names any.</summary>
    private async Task LeaveTheUsualLandAsItIs()
    {
        GameSession session = NewGame("Order");
        if (!session.Map.HomelandsOf(session.Content).AreAsUsual)
        {
            return;
        }

        main.StartSession(session);
        SeeEverything(session);
        Torus grid = session.View.Map.Grid;
        Check(Enumerable.Range(0, grid.Count).Select(grid.PointAt).All(tile => main.World.LandOf(tile) is { Tint: null } land && land.Color == new Color(session.View.Map.TerrainAt(tile).Color)),
            "land looks as usual around those who say nothing about it");
    }

    /// <summary>Nothing is hidden from somebody who is out of the game.</summary>
    private void SeeEverything(GameSession session)
    {
        Arrange(session, () => session.Truth.State.Players[session.HumanPlayer].IsDefeated = true);
        session.Reveal();
        main.World.QueueRedraw();
    }

    /// <summary>All lands of a pack with the usual one before them, as many as there is room for on a picture.</summary>
    private async Task ShowTheirLands(GameContent content, FactionDef[] peoples)
    {
        TerrainDef open = content.Terrains.Values.OrderBy(terrain => terrain.Id, StringComparer.Ordinal).First(terrain => terrain.Shape == LandShape.Meadow);
        Check(peoples.Select(content.LandAround).Append(LandTint.Of(content.Terrains.Values, new Dictionary<string, string> { [open.Id] = BlackSand })).Append(null).All(EndsClearly),
            "one sees on every open ground where one's sight ends, on dark sand, too");

        Dictionary<LandShape, TerrainDef> lands = content.Terrains.Values.OrderBy(terrain => terrain.Id, StringComparer.Ordinal).GroupBy(terrain => terrain.Shape)
            .ToDictionary(same => same.Key, same => same.FirstOrDefault(terrain => terrain.IsPassable) ?? same.First());
        lands[LandShape.Plain] = content.Terrains.Values.OrderBy(terrain => terrain.Id, StringComparer.Ordinal).First(terrain => !terrain.IsPassable);
        LookDef somebody = new(Weapon: WeaponShape.Spear, Shield: ShieldShape.Round);
        LandSheet.Sample[] samples =
        [
            new("Usual", lands, null, default, somebody, Sides[0]),
            .. peoples.Select((people, number) => new LandSheet.Sample(people.Name, lands, content.LandAround(people), content.StyleOf(people).Building, somebody with { Dress = content.StyleOf(people).Dress }, Sides[number % Sides.Length])),
        ];
        foreach ((int number, LandSheet.Sample[] some) in samples.Chunk(LandSheet.OnOne).Index())
        {
            CanvasLayer above = new() { Layer = 100 };
            above.AddChild(new LandSheet(some));
            main.AddChild(above);
            await Photograph($"land-of-the-pack-{number + 1}");
            above.QueueFree();
        }

        // By at least a twelfth of a full red, green or blue. The woods of the open set have a little more than that.
        bool EndsClearly(LandTint? tint)
        {
            Color seen = LandColors.Fit(new Color(open.Color), tint, LandShape.Meadow);
            (float fog, float haze) = Game.Land.Remembered(tint);
            Color later = Game.Land.Dim(seen, fog, haze);
            return new Vector3(seen.R, seen.G, seen.B).DistanceTo(new Vector3(later.R, later.G, later.B)) >= 1 / 12f;
        }
    }

    /// <summary>Two homes so close to each other that their lands meet, on the map, on the small one, in a town and in a battle.</summary>
    private async Task LiveOnDifferentLand(GameContent content, FactionDef ours, FactionDef theirs)
    {
        const int Size = 64;
        MapFile map = MapGenerator.Generate(content, new MapSettings(Size, [ours, theirs]), seed: 3);
        GameSession session = NewGame(ours.Name, content, map);
        main.StartSession(session);
        await NextFrames();
        Campaign campaign = session.Truth;
        Torus grid = campaign.Map.Grid;
        GridPoint[] tiles = [.. Enumerable.Range(0, grid.Count).Select(grid.PointAt)];
        Check(tiles.Where(tile => !session.View.IsExplored(tile)).All(tile => main.World.LandOf(tile) is { IsUnknown: true, Tint: null }), "land that nobody has seen does not say whose it is");
        Site capital = session.HumanPlaces.Single();
        await LookAt(capital);
        await Photograph("land-of-a-home");
        await Choose("Enter town");
        await Photograph("land-around-a-town");
        await Press(Key.Escape);

        await FightOnTheirLand(session);

        session = NewGame(ours.Name, content, map);
        campaign = session.Truth;
        main.StartSession(session);
        SeeEverything(session);
        foreach ((GridPoint home, FactionDef people) in campaign.State.Starts.Zip((FactionDef[])[ours, theirs]))
        {
            IReadOnlyDictionary<string, string> named = content.StyleOf(people).Land!;
            Check(grid.TilesWithin(home, 5 * Torus.StraightStep).All(tile => ColorAt(tile) == Html(named.GetValueOrDefault(campaign.Map.TerrainAt(tile).Id, campaign.Map.TerrainAt(tile).Color))),
                $"the land around {people.Name} has the colours that they name");
        }

        GridPoint border = tiles.Where(tile => campaign.Map.TerrainAt(tile).Shape == LandShape.Meadow).MinBy(tile => Math.Abs(DistanceTo(0, tile) - DistanceTo(1, tile)) + (DistanceTo(0, tile) / 4));
        await LookAt(border);
        await Photograph("land-between-two-homes");
        await LookAt(campaign.State.Starts[1]);
        await Photograph("land-of-another-home");

        int DistanceTo(int start, GridPoint tile) => grid.Distance(campaign.State.Starts[start], tile);

        string ColorAt(GridPoint tile) => main.World.LandOf(tile).Color.ToHtml(includeAlpha: false);

        static string Html(string color) => new Color(color).ToHtml(includeAlpha: false);
    }

    /// <summary>The field of a battle is the land where the armies meet.</summary>
    private async Task FightOnTheirLand(GameSession session)
    {
        Campaign campaign = session.Truth;
        Army army = session.HumanArmies.Single();
        Army rival = RivalOf(session);
        GridPoint way = new(1, -1);
        Arrange(session, () =>
        {
            army.Position = campaign.Map.Grid.TilesWithin(army.Position, 12 * Torus.StraightStep).OrderBy(tile => campaign.Map.Grid.Distance(tile, army.Position))
                .First(tile => IsMeadow(tile) && campaign.Map.CanStep(tile, way) && IsMeadow(campaign.Map.Grid.Offset(tile, way)));
            rival.Position = campaign.Map.Grid.Offset(army.Position, way);
            Gather(session, army.Squads, 8);
            Gather(session, rival.Squads, 8);
        });
        await SendToArmy(rival.Position);
        await WaitUntil(() => !main.IsArriving && main.Dialog.Visible);
        await Choose("Fight");
        Land here = main.CurrentBattle!.LandAround(0, 0);
        Check(here.Tint is not null && here.Color == main.World.LandOf(rival.Position).Color, "the field has the colour that the map shows there");
        await NextFrames();
        await Photograph("land-of-a-battle");

        bool IsMeadow(GridPoint tile) => campaign.Map.TerrainAt(tile).Shape == LandShape.Meadow && campaign.SiteAt(tile) is null;
    }
}
