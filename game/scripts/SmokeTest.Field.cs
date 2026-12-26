using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>What a battlefield looks like, and how one tells the people on it apart.</summary>
internal sealed partial class SmokeTest
{
    /// <summary>Every kind of place and land has a battlefield of its own. Some pictures show them side by side.</summary>
    private async Task LookAtEveryField()
    {
        GameContent content = GameSession.LoadContent();
        TerrainDef[] lands = [.. content.Terrains.Values.Where(terrain => terrain.MoveCost > 0).OrderBy(terrain => terrain.Id, StringComparer.Ordinal)];
        TerrainDef meadow = Array.Find(lands, terrain => terrain.Shape == LandShape.Meadow) ?? lands[0];
        TerrainDef[] others = [.. lands.Where(terrain => terrain.Shape is LandShape.Trees or LandShape.Hills)];
        (string Name, PlaceShape? Place, TerrainDef Land)[] kinds =
            [.. Enum.GetValues<PlaceShape>().Select(place => ($"{place}", (PlaceShape?)place, meadow)), .. lands.Select(land => (land.Name, (PlaceShape?)null, land))];
        List<(string Name, Vector2 Size, Brush Ground)> grounds = [];
        List<string> covered = [];
        FieldTurn usual = TurnOf(8, FieldLayout.Sides, Battle.Attacker, isEnemyAtTheRight: true);
        foreach ((string name, PlaceShape? place, TerrainDef land) in kinds)
        {
            Brush ground = Look(name, place, land, usual);
            grounds.Add((name, usual.Size, ground));
            Check(ground.Mark != FieldOf(place, land, seed: 6, usual).Paint(new Color("4179c4")).Mark, $"two battlefields of the kind {name} are not the same");
        }

        // Wherever the defenders start, on the smallest fields and on large ones.
        (string Name, FieldLayout Layout, int Side, bool IsRight)[] ways =
        [
            ("Attack to the right", FieldLayout.Sides, Battle.Attacker, true),
            ("Attack to the left", FieldLayout.Sides, Battle.Attacker, false),
            ("Attack straight ahead", FieldLayout.Corners, Battle.Attacker, false),
            ("Defence to the right", FieldLayout.Sides, Battle.Defender, true),
            ("Defence to the left", FieldLayout.Sides, Battle.Defender, false),
            ("Defence straight ahead", FieldLayout.Corners, Battle.Defender, false),
        ];
        foreach (PlaceShape place in Enum.GetValues<PlaceShape>())
        {
            foreach ((string name, FieldLayout layout, int side, bool isRight) in ways)
            {
                Look($"{place}, 1 squad, {name}", place, meadow, TurnOf(1, layout, side, isRight));
                Look($"{place}, 30 squads, {name}", place, meadow, TurnOf(30, layout, side, isRight));
            }
        }

        // Where the last picture has room, it shows that two places of a kind look different.
        foreach (PlaceShape place in (PlaceShape[])[PlaceShape.Temple, PlaceShape.Village, PlaceShape.Castle, PlaceShape.Cave, PlaceShape.Fort])
        {
            if (grounds.Count % FieldSheet.OnOne != 0)
            {
                grounds.Add(($"{place}, another one", usual.Size, FieldOf(place, meadow, seed: 7, usual).Paint(new Color("4179c4"))));
            }
        }

        Check(covered.Count == 0, $"nothing beside a field covers any of its tiles, as in {string.Join("; ", covered)}");
        Check(grounds[0].Ground.Mark == FieldOf(kinds[0].Place, kinds[0].Land, seed: 5, usual).Paint(new Color("4179c4")).Mark, "but the same battlefield always is");
        foreach ((int number, (string Name, Vector2 Size, Brush Ground)[] some) in grounds.Chunk(FieldSheet.OnOne).Index())
        {
            await PhotographFields($"battlefields-{number + 1}", some);
        }

        foreach ((PlaceShape place, int squads) in ((PlaceShape, int)[])[(PlaceShape.Town, 8), (PlaceShape.Village, 2)])
        {
            await PhotographFields($"battlefields-{place}-from-everywhere".ToLowerInvariant(), [.. ways.Select(way =>
            {
                FieldTurn turn = TurnOf(squads, way.Layout, way.Side, way.IsRight);
                return (way.Name, turn.Size, FieldOf(place, meadow, seed: 5, turn).Paint(new Color("4179c4")));
            })]);
        }

        async Task PhotographFields(string name, (string Name, Vector2 Size, Brush Ground)[] fields)
        {
            CanvasLayer above = new() { Layer = 100 };
            above.AddChild(new FieldSheet(fields));
            main.AddChild(above);
            await Photograph(name);
            above.QueueFree();
        }

        // A battlefield, after a search for whatever covers it.
        Brush Look(string name, PlaceShape? place, TerrainDef land, FieldTurn turn)
        {
            BattleGround field = FieldOf(place, land, seed: 5, turn);
            Brush ground = field.Paint(new Color("4179c4"));
            for (int y = 0; y <= turn.Size.Y; y += 4)
            {
                for (int x = 0; x <= turn.Size.X; x += 4)
                {
                    if (ground.Covers(Ground.ToView(x, y), field.Standing))
                    {
                        covered.Add($"{name} {x}, {y}");
                    }
                }
            }

            return ground;
        }

        static FieldTurn TurnOf(int squads, FieldLayout layout, int side, bool isEnemyAtTheRight)
        {
            GridPoint size = Formation.SizeFor(squads, layout);
            return new FieldTurn(new Arena(size.X, size.Y, layout: layout), side, isEnemyAtTheRight);
        }

        // A piece of land of one kind, with some woods and hills farther away.
        BattleGround FieldOf(PlaceShape? place, TerrainDef land, int seed, FieldTurn turn) => new(turn.Size, (x, y) =>
        {
            uint chance = LandPainter.HashOf(x + (seed * 1000), y);
            TerrainDef there = Math.Abs(x) + Math.Abs(y) > 3 && chance % 6 == 0 && others.Length > 0 ? others[chance / 6 % others.Length] : land;
            return new Land(new Color(there.Color), there.Shape, chance);
        }, place, (HouseShape)(seed % 3), turn.EndOf(Battle.Defender));
    }

    /// <summary>
    /// People who fight each other are drawn a little apart. Nobody is drawn far from where they are, and whoever stands still
    /// stands still in the picture too.
    /// </summary>
    private async Task WatchThemStandApart(BattleView view)
    {
        double before = Settings.BattleSpeed;
        Settings.BattleSpeed = 1;
        BattleFigure[] figures = [.. view.Battle.Figures];
        (Vector2 Drawn, Vector2 Real)[] last = [.. figures.Select(view.PlaceOf)];
        (int moved, int frames, int until) = (0, 0, view.Battle.Tick + (6 * Battle.TicksPerSecond));
        (double farDrawn, double farReal) = (0, 0);
        ulong shown = Engine.GetProcessFrames();
        await RunUntil(view, () =>
        {
            (Vector2 Drawn, Vector2 Real)[] now = [.. figures.Select(view.PlaceOf)];

            // While the battle was started again, some pictures were not looked at. Somebody may have walked there and back.
            bool isNext = Engine.GetProcessFrames() <= shown + 1;
            for (int number = 0; number < figures.Length; number++)
            {
                Vector2 aside = now[number].Drawn - now[number].Real;
                float walked = now[number].Real.DistanceTo(last[number].Real);
                float slid = aside.DistanceTo(last[number].Drawn - last[number].Real);
                Check(aside.Length() <= Crowd.Most + 0.001f, $"nobody is drawn {aside.Length()} tiles from where they are");
                Check(!isNext || slid <= (walked * 0.51f) + 0.001f, $"whoever walks {walked} tiles is not pushed aside by {slid}");
                moved += aside.Length() > 0.05f ? 1 : 0;
            }

            AddHowFarApart();
            (last, frames, shown) = (now, frames + (isNext ? 1 : 0), Engine.GetProcessFrames());
            return view.Battle.IsOver || view.Battle.Tick > until;
        });
        Settings.BattleSpeed = before;
        Check(frames > 30, $"enough pictures follow each other, {frames}");
        Check(moved > 0, $"some of those who fight are drawn a little aside, in {frames} pictures");
        Check(farDrawn > farReal, $"on the screen people of different sides are farther apart, {farDrawn / farReal:P0} of what they were");
        await Photograph("melee");

        // How far away the nearest enemy of everybody who has one close by is on the screen, and how far they would be if nobody was moved.
        void AddHowFarApart()
        {
            BattleFigure[] alive = [.. figures.Where(figure => figure.IsAlive && !view.Battle.SquadOf(figure.Id).HasEscaped)];
            foreach (BattleFigure one in alive)
            {
                (float drawn, float real) = (float.MaxValue, float.MaxValue);
                foreach (BattleFigure other in alive.Where(other => view.Battle.SquadOf(other.Id).Side != view.Battle.SquadOf(one.Id).Side))
                {
                    drawn = Math.Min(drawn, OnTheScreen(view.PlaceOf(one).Drawn, view.PlaceOf(other).Drawn));
                    real = Math.Min(real, OnTheScreen(view.PlaceOf(one).Real, view.PlaceOf(other).Real));
                }

                (farDrawn, farReal) = real < 90 ? (farDrawn + drawn, farReal + real) : (farDrawn, farReal);
            }
        }

        static float OnTheScreen(Vector2 one, Vector2 other) => Ground.ToView(one.X, one.Y).DistanceTo(Ground.ToView(other.X, other.Y));
    }

    /// <summary>
    /// As many squads as fight at once at a temple, on both sides. Each has a banner above it and a card, no card hides much of another one,
    /// and what the player reads there is as large as there is room.
    /// </summary>
    /// <param name="size">Put before the names of the pictures.</param>
    private async Task FightWithEverybody(string size)
    {
        GameSession session = await WalkIntoBattle($"{size}big-battle-world");
        CampaignState state = session.Truth.State;
        List<Squad> army = session.HumanArmies.Single().Squads;
        List<Squad> guards = session.Truth.SiteAt(state.Pending!.Target)!.Guards;
        int slots = session.Truth.SlotsAt(state.Pending!.Target)!.Value;
        Arrange(session, () =>
        {
            Gather(session, army, slots);
            Gather(session, guards, slots);
        });
        await Choose("Fight");
        BattleView view = main.CurrentBattle!;
        Check(slots >= 12 && view.Battle.Squads.Count == 2 * slots, "every squad has come");
        await NextFrames();
        foreach (BattleSquad squad in view.Battle.Squads)
        {
            Check(view.BannerOf(squad) is { } banner && view.FreeArea().Encloses(banner.Flag), $"the banner of {squad.Unit.Name} can be seen");
            foreach (float half in (float[])[9, 60])
            {
                Rect2[] lines = [.. Enumerable.Range(0, 3).Select(line => LineOf(view, squad, line, half))];
                Check(!Array.Exists(lines, line => line.Intersects(view.BannerOf(squad)!.Value.Flag)), $"what is said about {squad.Unit.Name} does not hide its banner");
                Check(!lines[0].Intersects(lines[1]) && !lines[1].Intersects(lines[2]) && !lines[0].Intersects(lines[2]), $"three lines about {squad.Unit.Name} do not cover each other, {string.Join(", ", lines)}");
            }
        }

        BattleSquad lord = view.Battle.Squads.First(squad => squad.Side == view.Side && squad.SquadId == session.View.State.Players[session.HumanPlayer].Lord);
        Check(view.RankOf(lord) == SquadRank.Lord && view.Battle.Squads.Count(squad => view.RankOf(squad) == SquadRank.Lord) == 1, "the banner of the lord has a crown, and no other one");
        foreach (BattleCards side in (BattleCards[])[main.Cards.Ours, main.Cards.Theirs])
        {
            Rect2[] cards = [.. side.Cards.Select(card => card.Box)];
            Rect2[] signs = [.. side.Signs];
            Check(cards.All(card => card.Size.Y >= 48 && main.GetViewport().GetVisibleRect().Encloses(card)), $"the cards are large enough to be read, not {cards[0].Size}");
            for (int number = 0; number < cards.Length; number++)
            {
                Check(cards.Skip(number + 1).All(other => cards[number].Intersection(other).Area <= cards[number].Area * 0.36f), $"no card hides much of the one at {cards[number]}");
                Check(signs[number].Size.X >= 24 && !cards.Skip(number + 1).Any(other => signs[number].Intersects(other)), $"no card hides the numbers and signs of the one at {cards[number]}");
            }
        }

        await SeeEveryBanner(view);
        await Photograph($"{size}big-battle");
        await ClickOnEveryBanner(view);
        await Choose("Automatic");
        await RunUntil(view, () => view.Battle.IsOver || view.Battle.Tick > 14 * Battle.TicksPerSecond);
        Check(view.Battle.Squads.Any(squad => squad.IsActive && view.BannerOf(squad)?.Bar is not null), "after some blows bars show who is hurt");
        await SeeEveryBanner(view);
        await Photograph($"{size}big-melee");
        await ClickOnEveryBanner(view);
        await RunUntil(view, () => view.Battle.IsOver);
        await WaitUntil(() => main.CurrentBattle is null);
        await Choose("Continue");
    }

    /// <summary>A banner is drawn over everybody. So a click on it means its squad, whoever stands behind it.</summary>
    private async Task ClickOnEveryBanner(BattleView view)
    {
        foreach (BattleSquad squad in view.Battle.Squads.Where(squad => squad.Side == view.Side && squad.IsActive))
        {
            // The bar below changes with who is selected, and then the banners move for a moment.
            await SeeEveryBanner(view);
            await Click(view.BannerOf(squad)!.Value.Cloth.GetCenter());
            Check(view.SelectedSquads.SequenceEqual([squad.Index]), $"a click on the banner of {squad.Unit.Name} selects that squad, and not {string.Join(", ", view.SelectedSquads.Select(index => view.Battle.Squads[index].Unit.Name))}");
        }
    }

    /// <summary>Whoever looks at a few people from close by still sees to which side they belong, also when the rest of their squad is out of sight.</summary>
    private static void CheckBannersCloseBy(BattleView view)
    {
        // Heads are higher than feet.
        Rect2 seen = view.FreeArea().GrowSide(Side.Top, -200);
        BattleSquad[] close = [.. view.Battle.Squads.Where(squad => squad.Figures.Any(figure => figure.IsAlive && seen.HasPoint(view.ToScreen(figure.Position))))];
        Check(close.Length > 0 && Array.TrueForAll(close, squad => view.BannerOf(squad) is { } banner && view.FreeArea().Encloses(banner.Flag)), "every squad of which somebody is seen has its banner in sight");
    }

    /// <summary>
    /// Words that stay above a squad for a long time hide nobody's banner. Where one is in their way, they stand a little higher or lower.
    /// </summary>
    /// <param name="isMeant">About whom they are. Squads beside each other can share them. Nothing else may be written above anybody.</param>
    private static void CheckWords(BattleView view, string words, Func<BattleSquad, bool> isMeant)
    {
        Rect2[] read = [.. view.Battle.Squads.Where(isMeant).Select(squad => view.ReadAt(squad, words)).OfType<Rect2>()];
        Check(read.Length > 0 && read.Length == view.Battle.Squads.Count(isMeant), $"\"{words}\" can be read of {view.Battle.Squads.Count(isMeant)} squads, not of {read.Length}");
        Check(view.Written.All(read.Contains) && view.Battle.Squads.Where(squad => !isMeant(squad)).All(squad => view.ReadAt(squad, words) is null), $"\"{words}\" stands above nobody else, and nothing else is written");
        foreach (Rect2 plate in view.Written)
        {
            BattleSquad? hidden = view.Battle.Squads.FirstOrDefault(squad => view.BannerOf(squad) is { } banner && banner.Flag.Intersects(plate));
            Check(hidden is null, $"\"{words}\" at {plate} hides no banner, but that of {hidden?.Unit.Name}");
        }
    }

    /// <summary>The room that a line of text about a squad takes up.</summary>
    private static Rect2 LineOf(BattleView view, BattleSquad squad, int line, float half) => new(view.PlaceAbove(squad, line, half) - new Vector2(half, 12), 2 * half, 13);

    /// <summary>Banners give way to each other within a moment, also while the battle is paused.</summary>
    private async Task SeeEveryBanner(BattleView view)
    {
        ulong start = Time.GetTicksMsec();
        while (HiddenBanner(view) is not null && Time.GetTicksMsec() - start < 5000)
        {
            await NextFrames();
        }

        Check(HiddenBanner(view) is null, $"no banner hides another one, but in tick {view.Battle.Tick} there is {HiddenBanner(view)}");
    }

    /// <summary>A banner that another one or its bar hides, and which one does it, or null if all can be seen.</summary>
    private static string? HiddenBanner(BattleView view)
    {
        (BattleSquad Squad, SquadBanners.Shown Banner)[] all =
            [.. view.Battle.Squads.Where(squad => view.BannerOf(squad) is not null).Select(squad => (squad, view.BannerOf(squad)!.Value))];
        foreach ((BattleSquad squad, SquadBanners.Shown banner) in all)
        {
            foreach ((BattleSquad other, SquadBanners.Shown before) in all.Where(one => one.Squad != squad))
            {
                if (banner.Flag.Intersection(before.Flag).Area > 0.2f * banner.Flag.Area || before.Bar is { } bar && bar.Intersects(banner.Flag))
                {
                    return $"{squad.Unit.Name} at {banner.Flag} behind {other.Unit.Name} at {before.Flag}, on the field {view.FreeArea()}";
                }
            }
        }

        return null;
    }
}
