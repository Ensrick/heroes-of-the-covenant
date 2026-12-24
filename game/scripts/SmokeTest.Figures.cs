using System.Collections.Frozen;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>Figures that change with the armour of their squad, and a creature that takes some.</summary>
internal sealed partial class SmokeTest
{
    /// <summary>
    /// An armourer makes better armour for a squad. His window shows what the pack has for it before anybody pays, and once it is
    /// theirs, the card and the map show it as well. After that a creature and a champion have some, which none of the open set takes.
    /// </summary>
    private async Task WearBetterArmour()
    {
        const string Giant = "base:giant";
        const string Captain = "base:captain";
        GameContent content = GameSession.LoadContent();
        content = content with
        {
            Units = content.Units.Values.Select(unit => unit.Id is Giant or Captain ? unit with { Arms = new ArmsDef(Hands: unit.Id == Giant) } : unit).ToFrozenDictionary(unit => unit.Id),
        };
        GameSession session = NewGame("Order", content, GameSession.LoadMaps(content)[0]);
        main.StartSession(session);
        await WaitUntil(() => main.IsPlayersTurn);
        CampaignState state = session.Truth.State;
        Site capital = session.HumanPlaces.Single();
        Army first = session.HumanArmies.Single();
        Squad light = Squad.Fresh(content, state.TakeId(), "base:light-infantry", level: 1);
        Army army = new() { Id = state.TakeId(), Owner = session.HumanPlayer, Position = capital.Position, Squads = [light] };
        Arrange(session, () =>
        {
            first.Position = StepsFrom(session.Truth, capital.Position).First();
            state.Armies.Add(army);
            capital.Buildings.AddRange(["base:armourer", "base:armourer-2"]);
            state.Players[session.HumanPlayer].Gold = 5000;
        });
        await ClickOnArmy(capital.Position);
        Check(main.World.Selected?.Id == army.Id, "a click selects the squad that has just been recruited");
        await WaitUntil(() => CardOf(light).HasStill && main.World.Pictured.IsReady);
        Texture2D before = CardOf(light).Still!.Texture;
        Check(!OnTheMap(), "nobody on the map has better armour yet");
        await Photograph("pictures-armour-before");

        await Choose("Equip");
        await WaitUntil(() => InTheWindow(light).Person.Still is not null);
        Texture2D offered = InTheWindow(light).Person.Still!.Texture;
        Check(offered != before && CardOf(light).Still?.Texture == before, "the window shows what they would look like, and their card what they look like");
        await Photograph("pictures-armour-offer");
        await Click(CenterOf(Find<Button>(main.Dialog.Panel).Single(button => button.Text.StartsWith("Equip 1 squad: ", StringComparison.Ordinal))));
        Check(!main.Dialog.Visible && light.Kit == new Kit(0, Armour: TestSheets.BetterArmour), $"one click makes the armour, and nothing else: {light.Kit}");
        await WaitUntil(() => CardOf(light).Still?.Texture == offered && OnTheMap() && main.World.Pictured.IsReady);
        await Photograph("pictures-armour-after");

        // Somebody who is neither infantry nor drawn like any of them, with a weapon that no race has.
        UnitDef unit = content.Units[Giant];
        Squad giant = Squad.Fresh(content, state.TakeId(), Giant, level: 1);
        Arrange(session, () =>
        {
            army.Squads.Add(giant);
            capital.Buildings.Add("base:weaponsmith");
        });
        await ClickOnArmy(capital.Position);
        await Choose("Equip");
        await Choose("Both hands");
        Check(WordsInDialog().Contains("They get:"), "where not only infantry can choose how to fight, the window does not speak of infantry");
        Check(InTheWindow(giant).Person.Look is { Great: true, Shield: ShieldShape.None, Weapon: WeaponShape.Club }, "a creature that takes better things is shown with them");
        Check(ButtonNamed($"{unit.Name}, level 1").Text.EndsWith("\nboth hands", StringComparison.Ordinal), $"it keeps its kind of weapon, so nothing is drawn by lot: \"{ButtonNamed($"{unit.Name}, level 1").Text}\"");
        await Photograph("creature-with-arms");
        await Click(CenterOf(InTheWindow(giant).GetParent<Button>()));
        Check(giant.Kit == new Kit(1, Grip: Grip.BothHands, Armour: 2), $"and it gets them like everybody else: {giant.Kit}");
        await Press(Key.Escape);
        string card = CardOf(giant).TooltipText;
        Check(card.Contains($"One swing hits up to {unit.Melee.Sweep!.Targets} ", StringComparison.Ordinal) && card.Contains("Break out when ", StringComparison.Ordinal) && card.Contains("Carries: great club for both hands, weapons +1, armour +2", StringComparison.Ordinal),
            $"its card says what it carries, and still how it swings and how it breaks out, not only \"{card}\"");

        // A champion with better armour wears it, too, where the player chooses who leads, and where healers bring somebody back.
        Squad captain = first.Squads.First(squad => squad.Unit == Captain);
        Arrange(session, () => (captain.Kit, state.Players[session.HumanPlayer].Lord) = (new Kit(0, Armour: TestSheets.BetterArmour), null));
        await ClickOnArmy(capital.Position);
        await Pick("Choose a lord");
        string name = $"{content.Units[Captain].Name}, level {captain.Level}";
        Check(ButtonNamed(name).TooltipText.Contains("armour +2", StringComparison.Ordinal), "the window that asks who should lead shows them with what they have");
        await Press(Key.Escape);
        Arrange(session, () =>
        {
            first.Squads.Remove(captain);
            captain.FigureHealth.Clear();
            state.Players[session.HumanPlayer].Fallen.Add(new FallenHero(1, captain));
            capital.Buildings.AddRange(["base:mages-tower", "base:healers"]);
        });
        await ClickOnArmy(capital.Position);
        await Choose("Healers");
        Check(ButtonNamed(name).TooltipText.Contains("armour +2", StringComparison.Ordinal), "and so does that of the healers");
        await Press(Key.Escape);

        SquadCard CardOf(Squad squad) => main.Squads.ElementAt(army.Squads.IndexOf(squad));

        Portrait InTheWindow(Squad squad) => ButtonNamed($"{content.Units[squad.Unit].Name}, level {squad.Level}").GetChildren().OfType<Portrait>().Single();

        bool OnTheMap() => main.World.Pictured.Sprites.Any(sprites => sprites.Armour == TestSheets.BetterArmour);
    }
}
