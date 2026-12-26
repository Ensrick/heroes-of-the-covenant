using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

internal sealed partial class SmokeTest
{
    /// <summary>Everybody who takes better weapons and armour, together with a lord and a creature, who do not.</summary>
    private static readonly string[] ManySquads =
    [
        "base:light-infantry", "base:light-infantry", "base:heavy-infantry", "base:heavy-infantry", "base:archer", "base:archer",
        "base:skirmisher", "base:light-cavalry", "base:heavy-cavalry", "base:ranger", "base:lion",
    ];

    /// <summary>
    /// The workshops of a town equip the largest army with two clicks. Whoever wants to can choose single squads and how the
    /// infantry fights, and everybody can see what it costs, what it is good for, and why somebody gets nothing.
    /// </summary>
    /// <param name="pictures">What the names of the pictures begin with.</param>
    private async Task EquipAnArmy(string pictures)
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        await WaitUntil(() => main.IsPlayersTurn);
        Site capital = session.HumanPlaces.Single();
        Army army = session.HumanArmies.Single();
        Player player = session.Truth.State.Players[session.HumanPlayer];
        const string ToBuild = "Better weapons and armour";
        const string Hall = "Warriors' guildhall II";

        // Without a workshop there is no button for it, and the list knows what to build. A third of the army are
        // archers, so better armour helps it the most, and that needs a larger hall first.
        Arrange(session, () =>
        {
            army.Position = StepsFrom(session.Truth, capital.Position).First();
            GiveGold(session, 5000);
        });
        await LookAt(capital);
        Check(!ButtonsNamed("Equip").Any() && !SmithRows().Any() && main.TurnList.Rows[^1].Text == ToBuild && main.TurnList.Rows[^1].Detail == $"Build: {Hall}",
            $"the last goal in the list is the hall that a workshop needs: \"{string.Join(" | ", main.TurnList.Rows.Select(row => $"{row.Text}: {row.Detail}"))}\"");
        main.TurnList.Rows[^1].Pressed!();
        await NextFrames();
        Check(main.TownScreen.Town == capital && ButtonNamed(Hall) is { Disabled: false }, "a click opens the town where the hall can be built");
        await Photograph(pictures + "smiths-to-build");
        await Choose(Hall);
        await Press(Key.Escape);
        Check(main.TurnList.Rows.Single(row => row.Text == ToBuild).Detail == $"{Hall}: 6 turns left", $"the list knows that it is under way, not only \"{main.TurnList.Rows[^1].Detail}\"");
        LetItStand(session, capital);
        await LookAt(capital);
        Check(main.TurnList.Rows.Single(row => row.Text == ToBuild).Detail == "Build: Armourer", $"after the hall comes the workshop, not \"{main.TurnList.Rows[^1].Detail}\"");
        main.TurnList.Rows.Single(row => row.Text == ToBuild).Pressed!();
        await NextFrames();
        await Choose("Armourer");
        await Press(Key.Escape);
        LetItStand(session, capital);
        await Choose("Enter town");
        Check(ButtonNamed("Equip") is { Disabled: true } locked && locked.TooltipText.StartsWith("Bring an army here to equip it.", StringComparison.Ordinal), "with it comes the button, which says what is missing");
        await Photograph(pictures + "smiths-town");
        await Press(Key.Escape);
        Check(!main.TurnList.Rows.Any(row => row.Text == ToBuild), "and the list has done its work");

        // An army comes home and hears of it on the plate over the town. By now there is a workshop for everything.
        Arrange(session, () =>
        {
            capital.Buildings.AddRange(["base:weaponsmith", "base:thieves-hall-2", "base:bowyer", "base:fletcher"]);
            army.Squads.RemoveRange(1, army.Squads.Count - 1);
            army.Squads.AddRange(ManySquads.Select((unit, number) => Squad.Fresh(session.Content, session.Truth.State.TakeId(), unit, level: 1 + (number % 3))));
        });
        await LookAt(capital.Position);
        await SendTo(capital.Position);
        await WaitUntil(() => !main.World.IsMarching);
        Check(main.World.Answer is { } arrived && arrived.Detail.Contains("4 workshops can equip your army", StringComparison.Ordinal), $"the map says what the workshops can do, not \"{main.World.Answer}\"");

        // It only stays for a while, so this does not wait until the captains have looked at everything around.
        await NextFrames();
        Check(main.World.Plates is [{ } plate] && !main.World.Panels().Any(panel => panel.Intersects(plate)), $"no panel hides any of it: {string.Join(", ", main.World.Plates)}");
        await SavePicture(pictures + "smiths-arrived");
        await WaitUntil(() => main.World.Answer is null);
        await LookAt(capital);
        Check(SmithRows().Single() is { } row && row.Text == $"Equip: {capital.Name}" && row.Hint.StartsWith("10 squads here could get better weapons, armour, aim and shots for the gold that you have.", StringComparison.Ordinal), $"the list leads to them, not \"{string.Join(" | ", main.TurnList.Rows.Select(row => row.Text))}\"");
        await Photograph(pictures + "smiths-place");

        // The first click shows whom they equip and for how much, and the second one does it.
        await ClickEquip();
        KitOffer[] offers = Offers();
        int price = offers.Sum(offer => offer.Price);
        string all = $"Equip all 10 squads: {EffectText.Gold(price)} gold";
        Check(offers.Length == 10 && WordsInDialog().First() == $"Equip: {capital.Name}" && OnScreen(all) && ButtonNamed("Archer, level 2").Text.Contains($"everything +1: {Offer("base:archer").Price} gold", StringComparison.Ordinal),
            $"the window has a price for everybody and for all together, not \"{string.Join(" | ", Find<Button>(main.Dialog.Panel).Select(button => button.Text))}\"");
        Check(!Find<Button>(main.Dialog.Panel).Any(button => button.Text.StartsWith(NameOf("base:lion"), StringComparison.Ordinal)), "nobody shows who takes no weapons");
        await Photograph(pictures + "smiths");
        await Click(CenterOf(ButtonNamed(all)));
        Check(!main.Dialog.Visible && player.Gold == 5000 - 100 - 75 - price && army.Squads.Count(squad => squad.Kit?.Craft == 1) == 10 && Offers().Length == 0 && main.Message == "10 squads have better weapons, armour, aim and shots now, +1.",
            $"two clicks equip an army for {price} gold: \"{main.Message}\", {player.Gold} gold left");
        Check(!SmithRows().Any(), "afterwards the list does not lead there any more");
        await Photograph(pictures + "smiths-done");
        await ClickEquip();
        Check(ButtonNamed("Archer, level 2") is { Disabled: true } done && done.Text.Contains("everything +1, the best here", StringComparison.Ordinal), "and the window says that nothing is better here");
        await Press(Key.Escape);

        // With a better weaponsmith and little gold, the player sees whom it is enough for and who is too dear.
        int infantry = 0;
        Arrange(session, () =>
        {
            capital.Buildings.Add("base:weaponsmith-2");
            Rest(army);
            Squad heavy = army.Squads.First(squad => squad.Unit == "base:heavy-infantry");
            infantry = heavy.Id;
            GiveGold(session, 3 * session.Truth.StepPriceOf(army.Squads[1], GearKind.Weapon));
        });
        await LookAt(capital);
        await ClickEquip();
        IReadOnlyList<KitOffer> paid = CampaignView.Affordable(Offers(), player.Gold);
        Check(paid.Count is > 0 and < 10 && OnScreen($"Equip {paid.Count} of 10 squads: {paid.Sum(offer => offer.Price)} gold") && Find<Button>(main.Dialog.Panel).OfType<ChoiceButton>().Any(button => button.Disabled) && WordsInDialog().Any(words => words.Contains("Here work: Weaponsmith up to +2, Armourer up to +1, Bowyer up to +1, Fletcher up to +1.", StringComparison.Ordinal) && words.Contains($"Your gold is enough for {SmithText.NamesOf(session.Content, paid)}.", StringComparison.Ordinal)),
            "with little gold the first ones are equipped, and those who are too dear are locked");
        await Photograph(pictures + "smiths-too-dear");

        // Only their weapons can still get better, so the card says nothing else.
        Check(Find<Button>(main.Dialog.Panel).Any(button => button.Text.Contains("\nweapons +2: ", StringComparison.Ordinal)), "a card names what gets better, and nothing else");

        // One squad after the other, and with both hands instead of shields.
        GiveGold(session, 5000);
        session.RenewView();
        await Choose("Both hands");
        Squad chosen = session.Truth.FindSquad(infantry)!;
        Check(ButtonNamed("Both hands").ButtonPressed && NamedInDialog(chosen).Text.Contains("\nboth hands, weapon by lot", StringComparison.Ordinal), $"infantry can change how it fights, not only \"{NamedInDialog(chosen).Text}\"");
        Check(chosen.Kit is { Grip: Grip.Shield } && NamedInDialog(chosen).GetChildren().OfType<Portrait>().Single().Person.Look is { Great: true, Shield: ShieldShape.None }, "and its figure shows it, although it still has its shields");
        await ScrollTo(NamedInDialog(chosen));
        await RestMouseOn(NamedInDialog(chosen));
        Check(NamedInDialog(chosen).TooltipText.Contains("Which weapons they get is drawn by lot, from ", StringComparison.Ordinal), $"it says from what they draw, not \"{NamedInDialog(chosen).TooltipText}\"");
        await Photograph(pictures + "smiths-both-hands");
        int before = player.Gold;
        int one = session.View.SmithOfferFor(chosen, capital, Grip.BothHands).Price;
        await Click(CenterOf(NamedInDialog(chosen)));
        Check(main.Dialog.Visible && chosen.Kit is { Craft: 2, Grip: Grip.BothHands } && player.Gold == before - one && chosen.Movement == 0 && ButtonNamed("Both hands").ButtonPressed,
            $"one more click equips one squad, and the window stays for the next: {chosen.Kit}, {before - player.Gold} gold");
        await Press(Key.Escape);
        Check(!main.Dialog.Visible && main.Message.StartsWith("Heavy Infantry: ", StringComparison.Ordinal) && main.Message.EndsWith(", weapons +2, armour +1.", StringComparison.Ordinal), $"the message says what they have got, not \"{main.Message}\"");
        await Photograph(pictures + "smiths-one-done");

        // Where a rogue has damaged something, nobody works for the army today.
        Arrange(session, () =>
        {
            Rest(army);
            capital.IsResting = true;
        });
        await LookAt(capital);
        Check(ButtonNamed("Equip") is { Disabled: true } closed && closed.TooltipText.StartsWith("This place is damaged. Nobody can be equipped here today.\nWeaponsmith: ", StringComparison.Ordinal) && !SmithRows().Any(),
            $"nobody is equipped at a damaged place, and the button says why, not \"{ButtonNamed("Equip").TooltipText}\"");
        Arrange(session, () => capital.IsResting = false);

        // Whoever has marched too far has to wait for the next turn.
        Arrange(session, () => army.Squads.ForEach(squad => (squad.Movement, squad.StaysToday) = (0, false)));
        await LookAt(capital);
        Check(!SmithRows().Any(), "nobody is led to workshops that cannot do anything today");
        await ClickEquip();
        Check(!Find<Button>(main.Dialog.Panel).Any(button => button.Text.StartsWith("Equip ", StringComparison.Ordinal)) && ButtonNamed("Ranger, level 1").Text.Contains("tired until next turn", StringComparison.Ordinal), "the window says why nobody can be equipped now");
        await Photograph(pictures + "smiths-too-tired");
        await Press(Key.Escape);

        KitOffer[] Offers() => [.. session.View.SmithOffersAt(capital).Where(offer => offer.Refusal is null)];

        KitOffer Offer(string unit) => Offers().First(offer => offer.Squad.Unit == unit);

        IEnumerable<TurnRow> SmithRows() => main.TurnList.Rows.Where(row => row.Text.StartsWith("Equip: ", StringComparison.Ordinal));

        // The first heavy infantry in the window is the first one in the army too.
        Button NamedInDialog(Squad squad) => ButtonsNamed($"{session.Content.Units[squad.Unit].Name}, level {squad.Level}").First();

        // The button and everything on it is in sight without the wheel of the mouse.
        bool OnScreen(string text) => ButtonsNamed(text).SingleOrDefault() is { } button && main.Dialog.Panel.GetGlobalRect().Grow(1).Encloses(button.GetGlobalRect()) && main.GetViewport().GetVisibleRect().Encloses(button.GetGlobalRect());

        void Rest(Army tired) => tired.Squads.ForEach(squad => squad.Movement = Squad.Fresh(session.Content, 0, squad.Unit, squad.Level).Movement);

        async Task ClickEquip()
        {
            await Choose("Equip");
            Check(main.Dialog.Visible, "the button opens the window of the workshops");
        }
    }
}
