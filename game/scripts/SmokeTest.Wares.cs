using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

internal sealed partial class SmokeTest
{
    /// <summary>
    /// A merchant sells weapons and armour for whole squads. The window says who would take them, one click buys them, and the
    /// list at the left tells who puts them on when the turn ends.
    /// </summary>
    /// <param name="pictures">What the names of the pictures begin with.</param>
    private async Task BuyASet(string pictures)
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        await WaitUntil(() => main.IsPlayersTurn);
        CampaignState state = session.Truth.State;
        Player player = state.Players[session.HumanPlayer];
        Site capital = session.HumanPlaces.Single();
        Army army = session.HumanArmies.Single();
        Traveller merchant = state.Travellers.First(traveller => traveller.Kind == TravellerKind.Merchant && traveller.Artifact is not null);
        Traveller band = state.Travellers.First(traveller => traveller.Kind == TravellerKind.Mercenaries);
        Kit great = new(2, WeaponShape.Sword, Grip.BothHands);
        Arrange(session, () =>
        {
            GiveGold(session, 500);
            capital.Buildings.AddRange(["base:warriors-hall-2", "base:weaponsmith"]);
            army.Squads.RemoveRange(1, army.Squads.Count - 1);
            army.Squads.AddRange(((string[])["base:light-infantry", "base:heavy-infantry", "base:heavy-cavalry", "base:archer"]).Select(unit => Squad.Fresh(session.Content, state.TakeId(), unit, level: 1)));
            army.Position = StepsFrom(session.Truth, capital.Position).First();
            foreach (Traveller guest in (Traveller[])[merchant, band])
            {
                (guest.Host, guest.Site, guest.Goal, guest.Position, guest.Until) = (session.HumanPlayer, capital.Id, null, capital.Position, state.Turn + 3);
            }

            merchant.Sets.Clear();
            band.Squads.Clear();
            merchant.Sets.AddRange([great, new Kit(2, WeaponShape.Spear, Grip.Shield, Blessing: 2)]);
            band.Squads.AddRange(((string[])["base:bandit", "base:goblin", "base:wolf-rider"]).Select(unit => Squad.Fresh(session.Content, state.TakeId(), unit, level: 1)));
        });

        // Nobody is there yet who could take them.
        await LookAt(capital);
        await Choose("Travellers");
        Button[] sets = Sets();
        Check(sets.Length == 2 && Array.TrueForAll(sets, set => set.Disabled) && EndsWith(sets[0], " 50 gold Great swords, for an army that stands here") && EndsWith(sets[1], " 70 gold Enchanted +2, spears and shields, for an army that stands here"),
            $"without an army the merchant sells no sets, and says why: \"{string.Join(" | ", sets.Select(set => set.Text))}\"");
        await Press(Key.Escape);

        // Whoever comes to a merchant sees at once what there is for whom, and that there is a workshop as well. Infantry who have shields
        // would have to change for great swords, so those are for the riders. They never fight with spears either, so the window names what
        // they would really get.
        await SendTo(capital.Position);
        await WaitUntil(() => main.Dialog.Visible);
        sets = Sets();
        (string riders, string heavy) = (TitleOf("base:heavy-cavalry"), TitleOf("base:heavy-infantry"));
        Check(Array.TrueForAll(sets, set => !set.Disabled) && EndsWith(sets[0], $"For your {riders}, or great swords for infantry") && EndsWith(sets[1], $"Enchanted +2, swords and shields, for your {heavy}")
            && WordsInDialog().Any(words => words.Contains("better weapons and better trade.", StringComparison.Ordinal) && words.Contains(" The Weaponsmith can equip your army, up to +1.", StringComparison.Ordinal)),
            $"the window says who would take a set, and that riders keep their lances, not \"{string.Join(" | ", sets.Select(set => set.Text).Concat(WordsInDialog()))}\"");
        await ScrollTo(sets[0]);
        await RestMouseOn(sets[0]);
        await Photograph(pictures + "wares");
        await Click(CenterOf(sets[0]));
        NewSet bought = session.View.NewSetsOf(session.HumanPlayer).Single();
        Check(player.Gold == 500 - 50 && bought.Set == great && session.View.FindSquad(bought.Squad)!.Unit == "base:heavy-cavalry" && merchant.Sets.Count == 1 && main.Message == $"Bought: weapons and armour, +2. Your {riders} puts them on when the turn ends.",
            $"a click buys it for whoever gains the most: \"{main.Message}\"");
        Check(main.TurnList.Rows.Any(row => row.Text == $"New weapons +2: {riders}"), "and the list tells it until the turn ends");
        await Photograph(pictures + "ware-bought");
        Check(main.World.Plates.All(plate => main.World.FreeArea().Encloses(plate)), "the line at the top has grown, and the plate over the town has made room for it");

        // The other one is still for the infantry, who do not have to change how they fight, and it is too dear by now.
        GiveGold(session, 49);
        session.RenewView();
        await LookAt(capital);
        await Choose("Travellers");
        Button left = Sets().Single();
        Check(left.Disabled && EndsWith(left, $"Enchanted +2, swords and shields, for your {heavy}"), $"the other set is for the same squad as before, not \"{left.Text}\"");
        await Photograph(pictures + "ware-too-dear");
        await Press(Key.Escape);

        // An army that has marched too far hears of the workshop as well, but only if it could pay for it.
        foreach ((int gold, bool isEnough) in ((int, bool)[])[(49, true), (2, false)])
        {
            Arrange(session, () =>
            {
                GiveGold(session, gold);
                army.Squads.ForEach(squad => squad.Movement = 0);
            });
            await LookAt(capital);
            await Choose("Travellers");
            Check(WordsInDialog().Any(words => words.Contains("The Weaponsmith can equip your army next turn, up to +1.", StringComparison.Ordinal)) == isEnough, $"with {gold} gold the workshop {(isEnough ? "can" : "cannot")} do something in the next turn: \"{string.Join(" | ", WordsInDialog())}\"");
            await Press(Key.Escape);
        }

        Button[] Sets() => [.. ButtonsNamed("Weapons and armour, +2")];

        static bool EndsWith(Button button, string words) => button.Text.Replace('\n', ' ').EndsWith(words, StringComparison.Ordinal);
    }
}
