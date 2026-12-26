using System.Collections.Frozen;
using Covenant.Content;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>The lord of a player, for whom a pack can have pictures that show nobody else.</summary>
internal sealed partial class SmokeTest
{
    /// <summary>
    /// In a pack with pictures for captains and others for lords, a captain who leads stands beside one who does not, on both sides:
    /// in the window before a game, on the map, on the cards and in a battle. The lord of the player falls there as a lord. After
    /// that a temple shows them like every other captain, and whoever is chosen to lead looks like a lord from then on, until the end.
    /// </summary>
    /// <param name="folder">Content with pictures of units in it.</param>
    private async Task LeadInPicturesOfLords(string folder)
    {
        const string Captain = "base:captain";
        const int LevelOfTheHeir = 3;
        string own = GameSession.ContentFolder;
        GameSession.ContentFolder = folder;
        GameContent content = GameSession.LoadContent();

        // Lords are as grey as steel here. The rival begins with another champion, and is remembered with that one at the end.
        SpriteDef ofLords = content.Sprites[new SpriteKey("base:light-infantry", Armour: TestSheets.BetterArmour)] with { Armour = null, Lord = true };
        MapFile map = GameSession.LoadMaps(content)[0];
        string[] leaders = [.. map.Starts.Select(start => content.StartingArmyOf(start.Faction).First(squad => content.Units[squad.Unit].Role == UnitRole.Champion).Unit).Append(Captain).Distinct()];
        content = content with { Sprites = content.Sprites.Values.Concat(leaders.Select(unit => ofLords with { Unit = unit })).ToFrozenDictionary(SpriteKey.Of) };
        GameSession.ContentFolder = own;
        Check(LooksOtherThanASecondCaptain(map.Starts.Single(start => start.Faction.Name == "Order").Faction), "the window before a game shows who will lead, and another captain beside them looks different");

        GameSession session = NewGame("Order", content, map);
        main.StartSession(session);
        await WaitUntil(() => main.IsPlayersTurn);
        CampaignState state = session.Truth.State;
        Player player = state.Players[session.HumanPlayer];
        Site capital = session.HumanPlaces.Single();
        Army ours = session.HumanArmies.Single();
        Army rival = RivalOf(session);
        Player other = state.Players[rival.Owner];
        Squad heir = Squad.Fresh(content, state.TakeId(), Captain, LevelOfTheHeir);

        // In the field no wall hides anybody.
        GridPoint field = (await OpenTilesNear(session.Truth, capital.Position)).First();
        Arrange(session, () => ours.Position = field);
        Army second = new()
        {
            Id = state.TakeId(), Owner = session.HumanPlayer, Squads = [heir],
            Position = StepsFrom(session.Truth, ours.Position).First(tile => session.Truth.ArmyAt(tile) is null),
        };
        Arrange(session, () => state.Armies.Add(second));
        main.World.QueueRedraw();
        await WaitUntil(() => ShowsOnTheMap(lords: 1, others: 1));
        await SelectOurs();
        Texture2D asLord = CardOf(ours.Squads.Single(squad => squad.Id == player.Lord)).Still!.Texture;
        await Photograph("lord-beside-captain-map");
        Arrange(session, () =>
        {
            state.Armies.Remove(second);
            ours.Squads.Add(heir);
        });
        await SelectOurs();
        Texture2D usual = CardOf(heir).Still!.Texture;
        Check(usual != asLord && main.Squads.Count(card => card.Still?.Texture == asLord) == 1, "of two captains in one army only the card of the lord shows a lord");
        await Photograph("lord-beside-captain-cards");

        // The rival comes with two of them as well, and not at home, or the game would be over after the battle. The first blow that
        // hits the lord of the player is the last.
        Arrange(session, () =>
        {
            Squad lord = Squad.Fresh(content, IdFor(session, Captain, level: 1, isInjured: false), Captain, level: 1);
            lord.FigureHealth[0] = 40;
            ours.Squads[ours.Squads.FindIndex(squad => squad.Id == player.Lord)] = lord;
            player.Lord = lord.Id;
            Squad rivalLord = Squad.Fresh(content, other.Lord!.Value, Captain, level: 1);
            rival.Squads.Clear();
            rival.Squads.AddRange([rivalLord, Squad.Fresh(content, state.TakeId(), Captain, level: 1)]);
            (rival.HasFled, rival.Position) = (true, StepsFrom(session.Truth, ours.Position).First(tile => session.Truth.ArmyAt(tile) is null));
        });
        main.World.QueueRedraw();
        await WaitUntil(() => ShowsOnTheMap(lords: 2, others: 0));
        await SelectOurs();
        Texture2D?[] army = [.. main.Squads.Select(card => card.Still?.Texture)];
        await SendToArmy(rival.Position);
        await WaitUntil(() => main.Dialog.Visible);
        Texture2D?[] both = CardsInTheWindow();
        Check(both.Count(texture => texture == asLord) == 1 && both.Except(army).Count() == 2, "before a battle one captain of each side looks like a lord, and the other does not");
        await Photograph("lord-beside-captain-meets");
        await Choose("Fight");
        BattleView view = main.CurrentBattle!;
        Battle battle = view.Battle;
        BattleSquad[] captains = [.. battle.Squads.Where(squad => squad.Unit.Id == Captain)];
        BattleSquad hero = captains.Single(squad => squad.SquadId == player.Lord);
        Check(captains.Length == 4 && captains.Count(LooksLikeALord) == 2 && LooksLikeALord(hero) && LooksLikeALord(captains.Single(squad => squad.SquadId == other.Lord)), "in the battle, too, the lords of both sides look like lords, and nobody else");
        await WaitUntil(() => view.HasSprites);
        await Photograph("lord-beside-captain-fights");

        // The lord goes ahead alone.
        foreach (BattleSquad squad in battle.Squads.Where(squad => squad.Side == view.Side))
        {
            battle.Give(new BattleCommand(view.Side, squad.Index, squad == hero ? SquadOrder.AttackSquad(captains.First(captain => captain.Side != view.Side).Index) : SquadOrder.Hold));
        }

        await RunUntil(view, () => battle.IsOver || view.SeenAs(hero.Figures[0]).LiesDead);
        Check(!battle.IsOver && LooksLikeALord(hero), "whoever fell as a lord lies there as one");
        await Photograph("lord-lies-in-battle");
        await Choose("Automatic");
        await RunUntil(view, () => battle.IsOver);
        Check(LooksLikeALord(hero) && !battle.HasLost(view.Side), "and so it is until the battle is won");
        await WaitUntil(() => main.CurrentBattle is null && main.Dialog.Visible);
        Check(player.Lord is null && CardsInTheWindow().Count(texture => texture == asLord) == 1, "the window after it still shows who led");
        await Photograph("lord-lies-in-window");
        await Choose("Continue");

        // Nobody leads now, and so nobody looks like a lord.
        heir = ours.Squads.Single(squad => squad.Id == heir.Id);
        await SelectOurs();
        await WaitUntil(() => ShowsOnTheMap(lords: 0, others: 1));
        Check(CardOf(heir).Still?.Texture == usual, "a captain does not look like a lord because there is none");
        Arrange(session, () =>
        {
            GiveGold(session, 5000);
            capital.Buildings.Add("base:town-temple");
        });
        await LookAt(capital);
        await Choose("Bring back");
        Check(PictureOn(player.Fallen.Single().Hero) == usual, "a temple shows the dead like every other captain, because they come back as one");
        await Press(Key.Escape);
        await SelectOurs();
        await Pick("Choose a lord");
        Check(PictureOn(heir) == usual, "whoever could lead does not look like a lord yet");
        await Choose(NameOn(heir));
        await WaitUntil(() => ShowsOnTheMap(lords: 1, others: 0));
        Check(CardOf(heir).Still?.Texture == asLord, "whoever leads from now on looks like a lord");
        await Photograph("lord-is-chosen");

        // The last picture has the same lord in the middle, and the other one on the ground.
        Arrange(session, () =>
        {
            state.Armies.RemoveAll(one => one.Owner == rival.Owner);
            (other.IsDefeated, other.Lord, state.Winner) = (true, null, session.HumanPlayer);
        });
        await Press(Key.Space);
        await WaitUntil(() => Find<Control>(main.Dialog).OfType<EndPicture>().Any());
        (Still? first, IReadOnlyList<Still?> people, IReadOnlyList<Still?> others) = Find<Control>(main.Dialog).OfType<EndPicture>().Single().Stills;
        Check(first?.Texture == asLord && people.Any(still => still is not null), "the end shows the lord who has won with the same picture as before, and their people in pictures, too");
        Check(others is [{ } fallen] && !both.Contains(fallen.Texture), "and the lord who has lost on the ground");
        await Photograph("lord-at-the-end");

        async Task SelectOurs()
        {
            await ClickOnArmy(ours.Position);
            await WaitUntil(() => main.World.Selected?.Id == ours.Id && main.Squads.Count() == ours.Squads.Count);
        }

        SquadCard CardOf(Squad squad) => main.Squads.ElementAt(ours.Squads.FindIndex(one => one.Id == squad.Id));

        // Until the new pictures are there, the map goes on showing the old ones.
        bool ShowsOnTheMap(int lords, int others) => main.World.Pictured.IsReady && Count(isLord: true) == lords && Count(isLord: false) == others;

        int Count(bool isLord) => main.World.Pictured.Sprites.Count(sprites => sprites.Unit == Captain && sprites.Lord == isLord);

        Texture2D?[] CardsInTheWindow() => [.. Find<Button>(main.Dialog).OfType<SquadCard>().Select(card => card.Still?.Texture)];

        bool LooksLikeALord(BattleSquad squad) => view.SeenAs(squad.Figures[0]).Sprite!.Sprites.Lord;

        string NameOn(Squad squad) => $"{content.Units[squad.Unit].Name}, level {squad.Level}";

        Texture2D? PictureOn(Squad squad) => ButtonNamed(NameOn(squad)).GetChildren().OfType<Portrait>().Single().Person.Still?.Texture;

        bool LooksOtherThanASecondCaptain(FactionDef faction)
        {
            using Stills stills = new();
            FactionScene scene = new(content, stills);
            scene.Show(faction, [.. content.StartingArmyOf(faction), new SquadSpec(Captain)]);
            Texture2D?[] shown = [.. scene.Figures.Take(2).Select(figure => figure.GetChildren().OfType<Portrait>().Single().Person.Still?.Texture)];
            scene.Free();
            return shown is [{ } leads, { } follows] && leads != follows;
        }
    }
}
