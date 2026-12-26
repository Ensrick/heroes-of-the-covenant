using System.Collections.Frozen;
using Covenant.Content;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>A race that would rather be drawn than show the pictures of others.</summary>
internal sealed partial class SmokeTest
{
    /// <summary>
    /// Such a race leads the player, in a pack that has pictures of their captain. Everything that shows the captain draws one of its
    /// people: the window before a game, the map, the cards and the battle. The captain of the rival fights against them in the pictures.
    /// </summary>
    /// <param name="folder">Content with pictures of units in it.</param>
    private async Task LeadThoseWhoAreDrawn(string folder)
    {
        const string Drawn = "base:dwarf";
        const string Captain = "base:captain";
        string own = GameSession.ContentFolder;
        GameSession.ContentFolder = folder;
        GameContent content = GameSession.LoadContent();
        content = content with { Races = content.Races.Values.Select(race => race.Id == Drawn ? race with { Pictures = PictureUse.Own } : race).ToFrozenDictionary(race => race.Id) };
        MapFile map = GameSession.LoadMaps(content)[0];
        GameSession.ContentFolder = own;
        FactionDef usual = map.Starts.Single(start => start.Faction.Name == "Order").Faction;
        FactionDef drawn = usual with { Races = [Drawn, Drawn, .. usual.Races.Skip(2)] };
        Check(IsPicturedBefore(usual) && !IsPicturedBefore(drawn), "the window before a game shows a captain in pictures, but not one of a race that is drawn");
        GameSession session = NewGame("Order", content, map with { Starts = [.. map.Starts.Select(start => start.Faction == usual ? start with { Faction = drawn } : start)] });
        main.StartSession(session);
        await WaitUntil(() => main.IsPlayersTurn);
        Army ours = session.HumanArmies.Single();
        Army rival = RivalOf(session);
        Check(ours.Squads[0].Unit == Captain, "a captain leads the army");
        await WaitUntil(() => main.World.Pictured.Drawn > 0 && !IsOnTheMap());
        await ClickOnArmy(ours.Position);
        await WaitUntil(() => main.Squads.Any());
        Check(!main.Squads.Any(card => card.HasStill), "the map draws them, and so do the cards of the army");

        // The rival comes alone, and not at home, or the game would be over after the battle.
        Arrange(session, () =>
        {
            rival.Squads.RemoveRange(1, rival.Squads.Count - 1);
            rival.Squads[0] = Squad.Fresh(content, rival.Squads[0].Id, Captain, level: 1);
            rival.Position = StepsFrom(session.Truth, ours.Position).First();
        });
        main.World.QueueRedraw();
        await WaitUntil(() => IsOnTheMap() && main.World.Pictured.IsReady);
        await Photograph("drawn-captain-map");
        await SendToArmy(rival.Position);
        await WaitUntil(() => main.Dialog.Visible);
        SquadCard[] cards = [.. Find<Button>(main.Dialog).OfType<SquadCard>()];
        Check(cards.Length > ours.Squads.Count && cards.Count(card => card.HasStill) == 1, "before a battle only the captain of the rival has a picture");
        await Photograph("drawn-captain-meets");
        await Choose("Fight");
        BattleView view = main.CurrentBattle!;
        await WaitUntil(() => view.HasSprites);
        BattleFigure[] captains = [.. ((int[])[view.Side, 1 - view.Side]).Select(side => view.Battle.Squads.First(squad => squad.Side == side && squad.Unit.Id == Captain).Figures[0])];
        await WaitUntil(() => view.AppearanceOf(captains[0]) is not null && view.AppearanceOf(captains[1])?.Picture is not null);
        Check(view.AppearanceOf(captains[0])!.Value.Picture is null && view.SpritePlayers.Count() == 1, "and so it is in the battle");
        await Photograph("drawn-captain-fights");
        await Choose("Automatic");
        await RunUntil(view, () => view.Battle.IsOver);
        await WaitUntil(() => main.CurrentBattle is null);
        await Choose("Continue");

        bool IsOnTheMap() => main.World.Pictured.Sprites.Any(sprites => sprites.Unit == Captain);

        bool IsPicturedBefore(FactionDef faction)
        {
            using Stills stills = new();
            FactionScene scene = new(content, stills);
            scene.Show(faction, content.StartingArmyOf(faction));
            Still? still = scene.Figures[0].GetChildren().OfType<Portrait>().Single().Person.Still;
            scene.Free();
            return still is not null;
        }
    }
}
