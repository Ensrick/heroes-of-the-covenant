using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

internal sealed partial class SmokeTest
{
    /// <summary>
    /// Where an Enchanter works beside the smiths, the same two clicks have an army equipped and its things enchanted. Whoever has less gold can ask
    /// only one of them, today or both one after the other, and everybody can see what is what.
    /// </summary>
    /// <param name="pictures">What the names of the pictures begin with.</param>
    private async Task EnchantAnArmy(string pictures)
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        await WaitUntil(() => main.IsPlayersTurn);
        Site capital = session.HumanPlaces.Single();
        Army army = session.HumanArmies.Single();
        Player player = session.Truth.State.Players[session.HumanPlayer];
        Arrange(session, () =>
        {
            army.Position = StepsFrom(session.Truth, capital.Position).First();
            GiveGold(session, 5000);
            army.Squads.RemoveRange(1, army.Squads.Count - 1);
            army.Squads.AddRange(ManySquads.Select((unit, number) => Squad.Fresh(session.Content, session.Truth.State.TakeId(), unit, level: 1 + (number % 3))));
        });

        // One reads in the guild of the mages what the Enchanter is good for, and what it waits for. The temple says no word about weapons.
        Check(!BuildingText.Of(session.View, capital, session.Content.Buildings["base:town-temple"]).Any(line => line.Contains("weapons", StringComparison.Ordinal)), "the temple has nothing to do with weapons");
        await LookAt(capital);
        await Choose("Enter town");
        await Choose(session.Content.Districts["base:mages-guild"].Name);
        Button enchanter = ButtonNamed("Enchanter");
        IReadOnlyList<string> lines = BuildingText.Of(session.View, capital, session.Content.Buildings["base:enchanter"]);
        Check(lines.Contains("Enchants weapons and armour, up to +1") && enchanter.TooltipText.Contains(" Every + is +12% damage of Order, -15% harm from spells\nWhat it takes: ", StringComparison.Ordinal),
            $"the Enchanter says what it does and what it needs, not \"{string.Join(" | ", lines)}\" and \"{enchanter.TooltipText}\"");
        Check(enchanter.TooltipText.Contains("\nInstead of the Bowyer: Weaponsmith, Armourer or Fletcher\n", StringComparison.Ordinal), $"any one workshop is enough, and it says so: \"{enchanter.TooltipText}\"");
        await Photograph(pictures + "enchanter-to-build");
        await Press(Key.Escape);

        // Whoever builds one of the workshops needs no other one, also if another one would be cheaper.
        string[] before = [.. capital.Buildings];
        Arrange(session, () => capital.Buildings.AddRange(["base:warriors-hall-2", "base:thieves-hall-2", "base:mages-tower", "base:mages-tower-2"]));
        BuildingDef toEnchant = session.Content.Buildings["base:enchanter"];
        Check(WayText.First(session.View, capital, toEnchant) == "First: Bowyer", $"with both guildhalls the way leads over the cheapest workshop, not \"{WayText.First(session.View, capital, toEnchant)}\"");
        BuildingDef smith = session.Content.Buildings["base:weaponsmith"];
        Check(session.Execute(new ConstructBuilding(capital.Id, smith.Id)).IsDone, "the Weaponsmith is under way");
        string way = WayText.Explain(session.View, capital, toEnchant);
        Check(WayText.First(session.View, capital, toEnchant).StartsWith("First: Weaponsmith (", StringComparison.Ordinal) && !way.Contains("Bowyer", StringComparison.Ordinal)
            && way.StartsWith($"What it takes: {toEnchant.Price} gold, at least {ConstructionText.Turns(smith.Turns + toEnchant.Turns)}\n", StringComparison.Ordinal),
            $"the way counts on the workshop that is under way, not \"{way}\"");
        Arrange(session, () =>
        {
            capital.UnderWay.Clear();
            capital.Buildings.Clear();
            capital.Buildings.AddRange(before);
            GiveGold(session, 5000);
        });
        Arrange(session, () => capital.Buildings.AddRange(["base:warriors-hall-2", "base:thieves-hall-2", "base:weaponsmith", "base:armourer", "base:bowyer", "base:fletcher", "base:mages-tower", "base:mages-tower-2", "base:enchanter"]));

        // An army comes home and hears of both.
        await LookAt(capital.Position);
        await SendTo(capital.Position);
        await WaitUntil(() => !main.World.IsMarching);
        Check(main.World.Answer is { } arrived && arrived.Detail.Contains("Workshops and Enchanter can equip your army", StringComparison.Ordinal), $"the map says who works there, not \"{main.World.Answer}\"");
        await SavePicture(pictures + "enchanter-arrived");
        await WaitUntil(() => main.World.Answer is null);

        // The window does both at once for whoever wants everything.
        await LookAt(capital);
        await ClickEquip();
        int price = Prices(session.View.EquipOffersAt(capital));
        string all = $"Equip all 10 squads: {EffectText.Gold(price)} gold";
        (string heavy, string archers) = (OnCard("base:heavy-infantry", 3), OnCard("base:archer", 2));
        string card = ButtonNamed(heavy).Text;
        Check(AllWorkshops.Append("Enchanter").All(name => ButtonNamed(name).ButtonPressed) && ButtonsNamed(all).Any() && card.Contains(" gold\neverything +1, enchanted +1\nshields, weapon by lot", StringComparison.Ordinal)
            && WordsInDialog().Any(words => words.EndsWith("Fletcher up to +1, Enchanter up to +1.", StringComparison.Ordinal))
            && ButtonNamed("Enchanter").TooltipText.StartsWith("Enchanter, up to +1: with every + your squads do 12% more damage of Order and suffer 15% less harm from spells.\n", StringComparison.Ordinal),
            $"the window says what both of them do and what it costs together, not \"{card}\" and \"{string.Join(" | ", WordsInDialog())}\"");
        await Photograph(pictures + "enchanter-and-smiths");
        await ScrollTo(ButtonNamed(heavy));
        await RestMouseOn(ButtonNamed(heavy));
        await Photograph(pictures + "enchanter-hint");

        // With large text the explanation lies above the buttons at the top, until the mouse goes away.
        await MoveMouse(new Vector2(60, 60), by: Vector2.One, held: 0);

        // The Enchanter alone is cheaper, and changes nothing about how anybody fights.
        foreach (string workshop in AllWorkshops)
        {
            await Choose(workshop);
        }

        int alone = Prices(session.View.EnchantOffersAt(capital));
        Check(alone < price / 2 && ButtonsNamed($"Enchant all 10 squads: {alone} gold").Any() && !ButtonsNamed("Both hands").Any() && ButtonNamed(archers).Text.Contains("\nenchanted +1: ", StringComparison.Ordinal),
            $"one can ask only the Enchanter, for {alone} gold, not \"{string.Join(" | ", Find<Button>(main.Dialog.Panel).Select(button => button.Text))}\"");
        await Photograph(pictures + "enchanter-only");
        await Click(CenterOf(ButtonNamed($"Enchant all 10 squads: {alone} gold")));
        Check(!main.Dialog.Visible && player.Gold == 5000 - alone && army.Squads.Count(squad => squad.Kit is { Craft: 0, Blessing: 1 }) == 10 && main.Message == "10 squads are enchanted +1 now.",
            $"the Enchanter works for everybody for {alone} gold: \"{main.Message}\", {player.Gold} gold left");

        // They stay for the rest of the turn anyway, so the workshops can still work for them.
        await ClickEquip();
        Check(!ButtonsNamed("Enchanter").Any() && AllWorkshops.All(name => ButtonNamed(name).ButtonPressed) && ButtonsNamed($"Equip all 10 squads: {EffectText.Gold(price - alone)} gold").Any(), "and the workshops work for the same squads on the same day");
        await Click(CenterOf(ButtonNamed($"Equip all 10 squads: {EffectText.Gold(price - alone)} gold")));
        Check(player.Gold == 5000 - price && army.Squads.Count(squad => squad.Kit is { Craft: 1, Blessing: 1 }) == 10, $"both together cost as much as at once, {price} gold and not {5000 - player.Gold}");
        Check(main.Squads.Count(squad => squad.Visible && squad.TooltipText.Contains(", well made +1, enchanted +1 (", StringComparison.Ordinal)) == 10, "the cards say what everybody carries");
        await Photograph(pictures + "enchanter-done");
        await ClickEquip();
        Check(ButtonNamed(archers) is { Disabled: true } done && done.Text.Contains("everything +1, enchanted +1, the best here", StringComparison.Ordinal), "and nothing here is better");
        await Press(Key.Escape);

        // Most players take what the window offers first: everybody gets both with one click, and one line tells of it.
        Arrange(session, () => army.Squads.ForEach(squad => (squad.Kit, squad.StaysToday, squad.Movement) = (null, false, 700)));
        Arrange(session, () => GiveGold(session, 5000));
        await LookAt(capital);
        await ClickEquip();
        await Click(CenterOf(ButtonNamed(all)));
        Check(!main.Dialog.Visible && player.Gold == 5000 - price && army.Squads.Count(squad => squad.Kit is { Craft: 1, Blessing: 1 }) == 10
            && main.Message == "10 squads have better weapons, armour, aim and shots now, +1. 10 squads are enchanted +1 now.",
            $"one click gives everybody both for {price} gold: \"{main.Message}\", {player.Gold} gold left");
        await Photograph(pictures + "enchanter-both-done");

        // One squad for itself, and then so little gold that it is only enough for one of those who work there.
        Arrange(session, () => army.Squads.ForEach(squad => (squad.Kit, squad.StaysToday, squad.Movement) = (null, false, 700)));
        await LookAt(capital);
        await ClickEquip();
        await ScrollTo(ButtonNamed(archers));
        await Click(CenterOf(ButtonNamed(archers)));
        Check(main.Dialog.Visible && main.Message == $"{TitleOf("base:archer")}: weapons and armour, well made +1, enchanted +1.", $"one squad can have both, too: \"{main.Message}\"");
        await Press(Key.Escape);
        int little = session.View.SmithOffersAt(capital, kinds: GearKinds.Weapon).Where(offer => offer.Refusal is null).Min(offer => offer.Price);
        Arrange(session, () => GiveGold(session, little));
        await LookAt(capital);
        await ClickEquip();
        Check(ButtonNamed("Weaponsmith").ButtonPressed && !AllWorkshops.Skip(1).Append("Enchanter").Any(name => ButtonNamed(name).ButtonPressed) && ButtonsNamed($"Equip 1 of 9 squads: {little} gold").Any(), "the window begins with what the player can pay");
        await Photograph(pictures + "enchanter-little-gold");
        await Press(Key.Escape);

        // Every kind of things goes only as far as the workshop for it. The window says so, and so does every card.
        Arrange(session, () =>
        {
            army.Squads.ForEach(squad => (squad.Kit, squad.StaysToday, squad.Movement) = (null, false, 700));
            capital.Buildings.AddRange(["base:weaponsmith-2", "base:enchanter-2"]);
            GiveGold(session, 5000);
        });
        await LookAt(capital);
        await ClickEquip();
        Button archer = ButtonNamed(archers);
        Check(archer.Text.Contains("enchanted weapons +2, armour +1,\naim +1 and shots +1", StringComparison.Ordinal) && archer.TooltipText.Contains("\nEnchanter: armour, aim and shots only up to +1: the Armourer, the Bowyer and the Fletcher have one step each.", StringComparison.Ordinal)
            && ButtonNamed("Enchanter").TooltipText.Contains("\nArmour, aim and shots only up to +1: the Armourer, the Bowyer and the Fletcher have one step each.", StringComparison.Ordinal),
            $"one sees what goes how far, and why no farther: \"{archer.Text}\", \"{archer.TooltipText}\", \"{ButtonNamed("Enchanter").TooltipText}\"");
        await ScrollTo(archer);
        await RestMouseOn(archer);
        await Photograph(pictures + "enchanter-limits");
        await MoveMouse(new Vector2(60, 60), by: Vector2.One, held: 0);
        await Press(Key.Escape);

        static int Prices(IEnumerable<KitOffer> offers) => offers.Sum(offer => offer.Price);

        async Task ClickEquip()
        {
            await Choose("Equip");
            Check(main.Dialog.Visible, "the button opens the window of smiths and Enchanter");
        }
    }
}
