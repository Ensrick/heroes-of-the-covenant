using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

internal sealed partial class SmokeTest
{
    /// <summary>
    /// Where a temple stands beside the smiths, the same two clicks have an army equipped and consecrated. Whoever has less gold can ask
    /// only one of them, today or both one after the other, and everybody can see what is what.
    /// </summary>
    /// <param name="pictures">What the names of the pictures begin with.</param>
    private async Task ConsecrateAnArmy(string pictures)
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

        // One reads on the temple what it is good for besides spells.
        await LookAt(capital);
        await Choose("Enter town");
        await Choose(session.Content.Districts["base:temple-district"].Name);
        Button temple = ButtonNamed("Town temple");
        IReadOnlyList<string> lines = BuildingText.Of(session.View, capital, session.Content.Buildings["base:town-temple"]);
        Check(lines.Contains("Consecrates weapons, up to +1") && temple.TooltipText.Contains("up to +1. Every + is +4% damage of Order, -5% harm from spells", StringComparison.Ordinal),
            $"the temple says that it consecrates, not \"{string.Join(" | ", lines)}\" and \"{temple.TooltipText}\"");
        await Photograph(pictures + "temple-to-build");
        await Press(Key.Escape);
        Arrange(session, () => capital.Buildings.AddRange(["base:warriors-hall-2", "base:thieves-hall-2", "base:weaponsmith", "base:armourer", "base:bowyer", "base:fletcher", "base:town-temple"]));

        // An army comes home and hears of both.
        await LookAt(capital.Position);
        await SendTo(capital.Position);
        await WaitUntil(() => !main.World.IsMarching);
        Check(main.World.Answer is { } arrived && arrived.Detail.Contains("Workshops and temple can equip your army", StringComparison.Ordinal), $"the map says who works there, not \"{main.World.Answer}\"");
        await SavePicture(pictures + "temple-arrived");
        await WaitUntil(() => main.World.Answer is null);

        // The window does both at once for whoever wants everything.
        await LookAt(capital);
        await ClickEquip();
        int price = Prices(session.View.EquipOffersAt(capital));
        string all = $"Equip all 10 squads: {EffectText.Gold(price)} gold";
        string card = ButtonNamed("Heavy Infantry, level 3").Text;
        Check(AllWorkshops.Append("Temple").All(name => ButtonNamed(name).ButtonPressed) && ButtonsNamed(all).Any() && card.Contains(" gold\neverything +1, consecrated +1\nshields, weapon by lot", StringComparison.Ordinal)
            && WordsInDialog().Any(words => words.EndsWith("Fletcher up to +1, temple up to +1.", StringComparison.Ordinal))
            && ButtonNamed("Temple").TooltipText.StartsWith("Temple, up to +1: with every + your squads do 4% more damage of Order, and spells hurt 5% less.\n", StringComparison.Ordinal),
            $"the window says what both of them do and what it costs together, not \"{card}\" and \"{string.Join(" | ", WordsInDialog())}\"");
        await Photograph(pictures + "temple-and-smiths");
        await ScrollTo(ButtonNamed("Heavy Infantry, level 3"));
        await RestMouseOn(ButtonNamed("Heavy Infantry, level 3"));
        await Photograph(pictures + "temple-hint");

        // With large text the explanation lies above the buttons at the top, until the mouse goes away.
        await MoveMouse(new Vector2(60, 60), by: Vector2.One, held: 0);

        // The temple alone is cheaper, and changes nothing about how anybody fights.
        foreach (string workshop in AllWorkshops)
        {
            await Choose(workshop);
        }

        int alone = Prices(session.View.TempleOffersAt(capital));
        Check(alone < price / 2 && ButtonsNamed($"Consecrate all 10 squads: {alone} gold").Any() && !ButtonsNamed("Both hands").Any() && ButtonNamed("Archer, level 2").Text.Contains("\nconsecrated +1: ", StringComparison.Ordinal),
            $"one can ask only the temple, for {alone} gold, not \"{string.Join(" | ", Find<Button>(main.Dialog.Panel).Select(button => button.Text))}\"");
        await Photograph(pictures + "temple-only");
        await Click(CenterOf(ButtonNamed($"Consecrate all 10 squads: {alone} gold")));
        Check(!main.Dialog.Visible && player.Gold == 5000 - alone && army.Squads.Count(squad => squad.Kit is { Craft: 0, Blessing: 1 }) == 10 && main.Message == "10 squads are consecrated +1 now.",
            $"the temple consecrates everybody for {alone} gold: \"{main.Message}\", {player.Gold} gold left");

        // They stay for the rest of the turn anyway, so the workshops can still work for them.
        await ClickEquip();
        Check(!ButtonsNamed("Temple").Any() && AllWorkshops.All(name => ButtonNamed(name).ButtonPressed) && ButtonsNamed($"Equip all 10 squads: {EffectText.Gold(price - alone)} gold").Any(), "and the workshops work for the same squads on the same day");
        await Click(CenterOf(ButtonNamed($"Equip all 10 squads: {EffectText.Gold(price - alone)} gold")));
        Check(player.Gold == 5000 - price && army.Squads.Count(squad => squad.Kit is { Craft: 1, Blessing: 1 }) == 10, $"both together cost as much as at once, {price} gold and not {5000 - player.Gold}");
        Check(main.Squads.Count(squad => squad.Visible && squad.TooltipText.Contains(", well made +1, consecrated +1 (", StringComparison.Ordinal)) == 10, "the cards say what everybody carries");
        await Photograph(pictures + "temple-done");
        await ClickEquip();
        Check(ButtonNamed("Archer, level 2") is { Disabled: true } done && done.Text.Contains("everything +1, consecrated +1, the best here", StringComparison.Ordinal), "and nothing here is better");
        await Press(Key.Escape);

        // Most players take what the window offers first: everybody gets both with one click, and one line tells of it.
        Arrange(session, () => army.Squads.ForEach(squad => (squad.Kit, squad.StaysToday, squad.Movement) = (null, false, 700)));
        Arrange(session, () => GiveGold(session, 5000));
        await LookAt(capital);
        await ClickEquip();
        await Click(CenterOf(ButtonNamed(all)));
        Check(!main.Dialog.Visible && player.Gold == 5000 - price && army.Squads.Count(squad => squad.Kit is { Craft: 1, Blessing: 1 }) == 10
            && main.Message == "10 squads have better weapons, armour, aim and shots now, +1. 10 squads are consecrated +1 now.",
            $"one click gives everybody both for {price} gold: \"{main.Message}\", {player.Gold} gold left");
        await Photograph(pictures + "temple-both-done");

        // One squad for itself, and then so little gold that it is only enough for one of those who work there.
        Arrange(session, () => army.Squads.ForEach(squad => (squad.Kit, squad.StaysToday, squad.Movement) = (null, false, 700)));
        await LookAt(capital);
        await ClickEquip();
        await ScrollTo(ButtonNamed("Archer, level 2"));
        await Click(CenterOf(ButtonNamed("Archer, level 2")));
        Check(main.Dialog.Visible && main.Message == "Archer: weapons and armour, well made +1, consecrated +1.", $"one squad can have both, too: \"{main.Message}\"");
        await Press(Key.Escape);
        int little = session.View.SmithOffersAt(capital, kinds: GearKinds.Weapon).Where(offer => offer.Refusal is null).Min(offer => offer.Price);
        Arrange(session, () => GiveGold(session, little));
        await LookAt(capital);
        await ClickEquip();
        Check(ButtonNamed("Weaponsmith").ButtonPressed && !AllWorkshops.Skip(1).Append("Temple").Any(name => ButtonNamed(name).ButtonPressed) && ButtonsNamed($"Equip 1 of 9 squads: {little} gold").Any(), "the window begins with what the player can pay");
        await Photograph(pictures + "temple-little-gold");
        await Press(Key.Escape);

        static int Prices(IEnumerable<KitOffer> offers) => offers.Sum(offer => offer.Price);

        async Task ClickEquip()
        {
            await Choose("Equip");
            Check(main.Dialog.Visible, "the button opens the window of smiths and temple");
        }
    }
}
