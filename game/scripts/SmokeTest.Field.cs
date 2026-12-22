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
        List<(string Name, Brush Ground)> grounds = [];
        List<string> covered = [];
        foreach ((string name, PlaceShape? place, TerrainDef land) in kinds)
        {
            BattleGround field = FieldOf(place, land, seed: 5);
            Brush ground = field.Paint(new Color("4179c4"));
            grounds.Add((name, ground));
            for (int y = 0; y <= FieldSheet.Tiles.Y; y += 4)
            {
                for (int x = 0; x <= FieldSheet.Tiles.X; x += 4)
                {
                    if (ground.Covers(Ground.ToView(x, y), field.Standing))
                    {
                        covered.Add($"{name} {x}, {y}");
                    }
                }
            }

            Check(ground.Mark != FieldOf(place, land, seed: 6).Paint(new Color("4179c4")).Mark, $"two battlefields of the kind {name} are not the same");
        }

        // Where the last picture has room, it shows that two places of a kind look different.
        foreach (PlaceShape place in (PlaceShape[])[PlaceShape.Temple, PlaceShape.Village, PlaceShape.Castle, PlaceShape.Cave, PlaceShape.Fort])
        {
            if (grounds.Count % FieldSheet.OnOne != 0)
            {
                grounds.Add(($"{place}, another one", FieldOf(place, meadow, seed: 7).Paint(new Color("4179c4"))));
            }
        }

        Check(covered.Count == 0, $"nothing beside a field covers any of its tiles, as in {string.Join("; ", covered)}");
        Check(grounds[0].Ground.Mark == FieldOf(kinds[0].Place, kinds[0].Land, seed: 5).Paint(new Color("4179c4")).Mark, "but the same battlefield always is");
        foreach ((int number, (string Name, Brush Ground)[] some) in grounds.Chunk(FieldSheet.OnOne).Index())
        {
            CanvasLayer above = new() { Layer = 100 };
            above.AddChild(new FieldSheet(some));
            main.AddChild(above);
            await Photograph($"battlefields-{number + 1}");
            above.QueueFree();
        }

        // A piece of land of one kind, with some woods and hills farther away.
        BattleGround FieldOf(PlaceShape? place, TerrainDef land, int seed) => new((int)FieldSheet.Tiles.X, (int)FieldSheet.Tiles.Y, (x, y) =>
        {
            uint chance = LandPainter.HashOf(x + (seed * 1000), y);
            TerrainDef there = Math.Abs(x) + Math.Abs(y) > 3 && chance % 6 == 0 && others.Length > 0 ? others[chance / 6 % others.Length] : land;
            return new Land(new Color(there.Color), there.Shape, chance);
        }, place, (HouseShape)(seed % 3));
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

            (last, frames, shown) = (now, frames + (isNext ? 1 : 0), Engine.GetProcessFrames());
            return view.Battle.IsOver || view.Battle.Tick > until;
        });
        Settings.BattleSpeed = before;
        Check(frames > 30, $"enough pictures follow each other, {frames}");
        Check(moved > 0, $"some of those who fight are drawn a little aside, in {frames} pictures");
        (float real, float drawn) = (Closest(place => place.Real), Closest(place => place.Drawn));
        Check(drawn > real, $"on the screen people of different sides are farther apart, {drawn} and not {real}");
        await Photograph("melee");

        // How far the nearest enemy is on the screen, for everybody who has one close by.
        float Closest(Func<(Vector2 Drawn, Vector2 Real), Vector2> which)
        {
            BattleFigure[] alive = [.. figures.Where(figure => figure.IsAlive && !view.Battle.SquadOf(figure.Id).HasEscaped)];
            return alive.Select(one => alive.Where(other => view.Battle.SquadOf(other.Id).Side != view.Battle.SquadOf(one.Id).Side)
                .Select(other => Ground.ToView(which(view.PlaceOf(one)).X, which(view.PlaceOf(one)).Y).DistanceTo(Ground.ToView(which(view.PlaceOf(other)).X, which(view.PlaceOf(other)).Y)))
                .DefaultIfEmpty(1000).Min()).Where(far => far < 90).DefaultIfEmpty(0).Average();
        }
    }

    /// <summary>
    /// As many squads as there can be, on both sides. Each has a banner above it and a card, no card hides much of another one,
    /// and what the player reads there is as large as there is room.
    /// </summary>
    /// <param name="size">Put before the names of the pictures.</param>
    private async Task FightWithEverybody(string size)
    {
        GameSession session = await WalkIntoBattle($"{size}big-battle-world");
        CampaignState state = session.Truth.State;
        List<Squad> army = session.HumanArmies.Single().Squads;
        List<Squad> guards = session.Truth.SiteAt(state.Pending!.Target)!.Guards;
        string[] units = ["base:light-infantry", "base:archer", "base:light-cavalry", "base:bandit"];
        string[] known = [.. units.Where(session.Content.Units.ContainsKey)];
        Arrange(session, () =>
        {
            Fill(army);
            Fill(guards);
        });
        await Choose("Fight");
        BattleView view = main.CurrentBattle!;
        Check(view.Battle.Squads.Count == 2 * session.Content.Rules.ArmyMaximumSquads, "every squad has come");
        await NextFrames();
        foreach (BattleSquad squad in view.Battle.Squads)
        {
            Check(view.BannerOf(squad) is { } banner && view.FreeArea().Encloses(banner.Cloth), $"the banner of {squad.Unit.Name} can be seen");
            foreach (float half in (float[])[9, 60])
            {
                Vector2 mark = view.PlaceAbove(squad, line: 0, half);
                Check(!new Rect2(mark - new Vector2(half, 12), 2 * half, 12).Intersects(view.BannerOf(squad)!.Value.Cloth), $"what is said about {squad.Unit.Name} does not hide its banner");
            }
        }

        BattleSquad lord = view.Battle.Squads.First(squad => squad.Side == view.Side && squad.SquadId == session.View.State.Players[session.HumanPlayer].Lord);
        Check(view.RankOf(lord) == SquadRank.Lord && view.Battle.Squads.Count(squad => view.RankOf(squad) == SquadRank.Lord) == 1, "the banner of the lord has a crown, and no other one");
        foreach (BattleCards side in (BattleCards[])[main.Cards.Ours, main.Cards.Theirs])
        {
            Rect2[] cards = [.. side.Cards.Select(card => card.Box)];
            Check(cards.All(card => card.Size.Y >= 48 && main.GetViewport().GetVisibleRect().Encloses(card)), $"the cards are large enough to be read, not {cards[0].Size}");
            for (int number = 0; number < cards.Length; number++)
            {
                Check(cards.Skip(number + 1).All(other => cards[number].Intersection(other).Area <= cards[number].Area * 0.36f), $"no card hides much of the one at {cards[number]}");
            }
        }

        await Photograph($"{size}big-battle");
        BattleSquad last = view.Battle.Squads.Last(squad => squad.Side == view.Side);
        Check(view.BannerOf(last) is { } flag, "the last squad has a banner too");
        await Click(view.BannerOf(last)!.Value.Cloth.GetCenter());
        Check(view.SelectedSquads.SequenceEqual([last.Index]), "a click on a banner selects that squad");
        await Choose("Automatic");
        await RunUntil(view, () => view.Battle.IsOver || view.Battle.Tick > 14 * Battle.TicksPerSecond);
        await Photograph($"{size}big-melee");
        await RunUntil(view, () => view.Battle.IsOver);
        await WaitUntil(() => main.CurrentBattle is null);
        await Choose("Continue");

        void Fill(List<Squad> squads)
        {
            while (squads.Count < session.Content.Rules.ArmyMaximumSquads)
            {
                squads.Add(Squad.Fresh(session.Content, state.TakeId(), known[squads.Count % known.Length], level: 1 + (squads.Count % 3)));
            }
        }
    }
}
