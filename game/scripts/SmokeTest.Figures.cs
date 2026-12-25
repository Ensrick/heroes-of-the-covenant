using System.Collections.Frozen;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>Figures that change with the armour of their squad, and a creature that takes some.</summary>
internal sealed partial class SmokeTest
{
    /// <summary>
    /// An armourer makes better armour for a squad. His window shows what the pack has for it before anybody pays, like that of a
    /// merchant, and once it is theirs, the card and the map show it as well. So does the town, where a guard has some. After that a
    /// creature and champions have some, which none of the open set takes.
    /// </summary>
    private async Task WearBetterArmour()
    {
        const string Light = "base:light-infantry";
        const string Giant = "base:giant";
        const string Captain = "base:captain";
        GameContent content = GameSession.LoadContent();
        content = content with
        {
            Units = content.Units.Values.Select(unit => unit.Id is Giant or Captain ? unit with { Arms = new ArmsDef(Hands: unit.Id == Giant) } : unit).ToFrozenDictionary(unit => unit.Id),
            Sprites = content.Sprites.Values.Append(content.Sprites[new SpriteKey(Light, Armour: TestSheets.BetterArmour)] with { Unit = Captain }).ToFrozenDictionary(SpriteKey.Of),
        };
        GameSession session = NewGame("Order", content, GameSession.LoadMaps(content)[0]);
        main.StartSession(session);
        await WaitUntil(() => main.IsPlayersTurn);
        CampaignState state = session.Truth.State;
        Site capital = session.HumanPlaces.Single();
        Army first = session.HumanArmies.Single();
        Squad light = Squad.Fresh(content, state.TakeId(), Light, level: 1);
        Squad guard = capital.Guards.First(squad => squad.Unit == Light);
        Traveller merchant = state.Travellers.First(traveller => traveller.Kind == TravellerKind.Merchant);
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
        Check(!OnTheMap(Light), "nobody on the map has better armour yet");
        await Photograph("pictures-armour-before");

        // Somebody sells a set that would do for them, too.
        Arrange(session, () =>
        {
            (merchant.Host, merchant.Site, merchant.Goal, merchant.Position, merchant.Until) = (session.HumanPlayer, capital.Id, null, capital.Position, state.Turn + 3);
            Sell(new Kit(TestSheets.BetterArmour, WeaponShape.Spear, Grip.Shield));
        });
        await ClickOnArmy(capital.Position);
        await Choose("Travellers");
        Texture2D sold = PortraitOn(TheSet()).Person.Still!.Texture;
        Check(sold != before, "the window of a merchant shows what they would look like");
        await ScrollTo(TheSet());
        await Photograph("pictures-armour-for-sale");
        await Press(Key.Escape);

        await Choose("Equip");
        await WaitUntil(() => InTheWindow(light).Person.Still is not null);
        Texture2D offered = InTheWindow(light).Person.Still!.Texture;
        Check(offered == sold && CardOf(light).Still?.Texture == before, "that of the workshops shows the same, and their card what they look like");
        await Photograph("pictures-armour-offer");
        await Click(CenterOf(Find<Button>(main.Dialog.Panel).Single(button => button.Text.StartsWith("Equip 1 squad: ", StringComparison.Ordinal))));
        Check(!main.Dialog.Visible && light.Kit == new Kit(0, Armour: TestSheets.BetterArmour), $"one click makes the armour, and nothing else: {light.Kit}");
        await WaitUntil(() => CardOf(light).Still?.Texture == offered && OnTheMap(Light) && main.World.Pictured.IsReady);
        await Photograph("pictures-armour-after");

        // One of the guards has some as well.
        Check(!main.PlacePanel.Cards.Any(card => card.Still?.Texture == offered), "no guard has better armour yet");
        Arrange(session, () => guard.Kit = new Kit(0, Armour: TestSheets.BetterArmour));
        await ClickOnArmy(capital.Position);
        Check(main.PlacePanel.Cards.Count(card => card.Still?.Texture == offered) == 1, "the panel of a place shows which of its guards has better armour");
        await Choose("Enter town");
        await WaitUntil(() => main.TownScreen.Picture.Stills.Any());
        Check(main.TownScreen.Picture.Stills.Count(still => still.Texture == offered) == 1, "and so does the picture of the town");
        await Photograph("pictures-armour-town");
        await Press(Key.Escape);

        // Somebody who is neither infantry nor drawn like any of them, with a weapon that no race has.
        UnitDef unit = content.Units[Giant];
        Squad giant = Squad.Fresh(content, state.TakeId(), Giant, level: 1);
        Arrange(session, () =>
        {
            army.Squads.Add(giant);
            capital.Buildings.Add("base:weaponsmith");
            Sell(new Kit(3, WeaponShape.Axe, Grip.BothHands));
        });
        await ClickOnArmy(capital.Position);
        await Choose("Travellers");
        Check(TheSet().Text.Replace('\n', ' ').EndsWith($" Great weapons, for your {unit.Name}", StringComparison.Ordinal) && PortraitOn(TheSet()).Person.Look is { Great: true, Weapon: WeaponShape.Club },
            $"a merchant says how somebody would fight who keeps its kind of weapon, not \"{TheSet().Text}\"");
        await Press(Key.Escape);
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

        // A champion with better armour wears it, too, where the player chooses who leads, and where a temple brings somebody back.
        // On the map the crown is over the lord, whatever another captain of the same army wears.
        Squad captain = first.Squads.Single(squad => squad.Id == state.Players[session.HumanPlayer].Lord);
        Squad second = Squad.Fresh(content, state.TakeId(), Captain, level: 1);
        second.Kit = new Kit(0, Armour: TestSheets.BetterArmour);
        Arrange(session, () => first.Squads.Add(second));
        main.World.QueueRedraw();
        await LookAt(capital.Position);
        Check(captain.Unit == Captain && main.World.Pictured.Sprites.Any(sprites => sprites.Unit == Captain) && !OnTheMap(Captain), "the lord is shown with what the lord wears, and not with what another captain has");
        Arrange(session, () =>
        {
            first.Squads.Remove(second);
            captain.Kit = second.Kit;
        });
        main.World.QueueRedraw();
        await LookAt(capital.Position);
        Check(OnTheMap(Captain), "and in better armour once the lord has some");
        Arrange(session, () => state.Players[session.HumanPlayer].Lord = null);
        await ClickOnArmy(capital.Position);
        await Pick("Choose a lord");
        string name = $"{content.Units[Captain].Name}, level {captain.Level}";
        Check(ButtonNamed(name).TooltipText.Contains("armour +2", StringComparison.Ordinal) && PortraitOn(ButtonNamed(name)).Person.Still?.Texture == offered, "the window that asks who should lead shows them with what they have");
        await Press(Key.Escape);
        Arrange(session, () =>
        {
            first.Squads.Remove(captain);
            captain.FigureHealth.Clear();
            state.Players[session.HumanPlayer].Fallen.Add(new FallenHero(1, captain));
            capital.Buildings.Add("base:town-temple");
        });
        await ClickOnArmy(capital.Position);
        await Choose("Bring back");
        Check(ButtonNamed(name).TooltipText.Contains("armour +2", StringComparison.Ordinal) && PortraitOn(ButtonNamed(name)).Person.Still?.Texture == offered, "and so does that of a temple, for the dead");
        await Press(Key.Escape);

        SquadCard CardOf(Squad squad) => main.Squads.ElementAt(army.Squads.IndexOf(squad));

        Portrait InTheWindow(Squad squad) => PortraitOn(ButtonNamed($"{content.Units[squad.Unit].Name}, level {squad.Level}"));

        bool OnTheMap(string unit) => main.World.Pictured.Sprites.Any(sprites => sprites.Unit == unit && sprites.Armour == TestSheets.BetterArmour);

        void Sell(Kit set)
        {
            merchant.Sets.Clear();
            merchant.Sets.Add(set);
        }

        Button TheSet() => ButtonsNamed($"Weapons and armour, +{merchant.Sets.Single().Craft}").Single();

        static Portrait PortraitOn(Button button) => button.GetChildren().OfType<Portrait>().Single();
    }

    /// <summary>A champion who has everybody stand together raises their armour for a moment. Nobody puts anything on for that.</summary>
    private async Task StandTogetherInPictures(BattleView view)
    {
        BattleSquad leader = view.Battle.Squads.First(squad => squad.Side == view.Side && squad.Abilities.Any(ability => ability.Name == StandTogether));
        int number = leader.Abilities.Index().First(ability => ability.Item.Name == StandTogether).Index;

        // Champions may do so by themselves, and it is there only once.
        if (view.Battle.HurdleFor(leader, number) != AbilityHurdle.Used)
        {
            int armour = leader.Armour;
            await SelectByCard(view, leader);
            await UseWithAClick(view, leader, [leader]);
            Check(leader.Armour > armour, "standing together raises their armour");
        }
    }
}
