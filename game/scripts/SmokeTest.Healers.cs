using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

internal sealed partial class SmokeTest
{
    /// <summary>
    /// Healers heal an army that comes home. That takes two clicks, and everybody can see what it costs and why it is not possible now.
    /// They do nothing for the dead, see <see cref="LoseAHeroInAVictory"/>.
    /// </summary>
    /// <param name="pictures">What the names of the pictures begin with.</param>
    private async Task HaveHealersHelp(string pictures)
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        await WaitUntil(() => main.IsPlayersTurn);
        CampaignState state = session.Truth.State;
        Player player = state.Players[session.HumanPlayer];
        Site capital = session.HumanPlaces.Single();
        Army army = session.HumanArmies.Single();
        Check(!ButtonsNamed("Healers").Any(), "nobody speaks of healers before there are any");

        // Healers need the tower. Their card says what they are good for.
        Arrange(session, () =>
        {
            capital.Buildings.AddRange(["base:mages-tower", "base:weaponsmith"]);
            GiveGold(session, 300);
        });
        await LookAt(capital);
        await Choose("Enter town");
        await Choose("Mages' guild");
        IReadOnlyList<string> lines = BuildingText.Of(session.View, capital, session.Content.Buildings["base:healers"]);
        Check(main.TownScreen.Town == capital && lines.Contains("Heals armies here, 30% in a turn") && !lines.Contains(FallenText.Returns) && ButtonNamed("Healers").TooltipText.Contains("for 10% of what the wounds are worth.\nThey do nothing for the dead.", StringComparison.Ordinal),
            $"the card in the town says what healers do, not \"{string.Join(" | ", lines)}\"");
        await RestMouseOn(ButtonNamed("Healers"));
        await Photograph(pictures + "healers-to-build");
        await Choose("Healers");
        await Press(Key.Escape);
        Check(main.TownScreen.Town is null && capital.UnderWay.Exists(work => work.Building == "base:healers"), "healers are being built, and the player is back on the map");
        LetItStand(session, capital);

        // An army with half of its health comes home, and hears of the healers on the plate over the town.
        Arrange(session, () =>
        {
            army.Position = StepsFrom(session.Truth, capital.Position).First();
            GiveGold(session, 5000);
            army.Squads.Clear();
            army.Squads.AddRange(ManySquads.Select(unit => Squad.Fresh(session.Content, state.TakeId(), unit, level: 1)));
            foreach (Squad squad in army.Squads)
            {
                squad.FigureHealth.RemoveRange(0, squad.FigureHealth.Count / 2);
                squad.FigureHealth[0] /= squad.FigureHealth.Count == 1 ? 2 : 1;
            }
        });
        await LookAt(capital.Position);
        await SendTo(capital.Position);
        await WaitUntil(() => !main.World.IsMarching);
        int price = session.View.HealingOfferAt(capital).Price;
        Check(main.World.Answer is { } arrived && arrived.Detail.Contains($"Healers can heal your army for {EffectText.Gold(price)} gold", StringComparison.Ordinal), $"the map says what the healers can do, not \"{main.World.Answer}\"");
        await SavePicture(pictures + "healers-arrived");
        await WaitUntil(() => main.World.Answer is null);
        await LookAt(capital);
        Check(main.TurnList.Rows.Single(row => row.Text == $"Heal: {capital.Name}").Detail == $"For {EffectText.Gold(price)} gold", "the list leads to them too");
        await Photograph(pictures + "healers-place");

        // Whoever cannot pay for it reads what it costs.
        Arrange(session, () => GiveGold(session, price - 1));
        await LookAt(capital);
        await Choose("Healers");
        Check(WordsInDialog().Any(words => words.EndsWith($" need it now, for {EffectText.Gold(price)} gold.", StringComparison.Ordinal)) && !Find<Button>(main.Dialog.Panel).Any(button => button.Text.StartsWith("Heal ", StringComparison.Ordinal)),
            $"the window says what is missing to heal the army: \"{string.Join(" | ", WordsInDialog())}\"");
        await Photograph(pictures + "healers-too-dear");
        await Press(Key.Escape);
        Arrange(session, () => GiveGold(session, 5000));

        // Where a rogue has damaged something, there are no healers today.
        Arrange(session, () => capital.IsResting = true);
        await LookAt(capital);
        Check(ButtonNamed("Healers") is { Disabled: true, TooltipText: "This place is damaged. Healers can help nobody here today." } && !main.TurnList.Rows.Any(row => row.Text.StartsWith("Heal: ", StringComparison.Ordinal)),
            "healers can do nothing at a damaged place, and the button says why");
        Arrange(session, () => capital.IsResting = false);
        await LookAt(capital);

        // One answer heals everybody. That works once in a turn.
        int before = army.Squads.Sum(squad => squad.FigureHealth.Sum());
        await Choose("Healers");
        string heal = $"Heal {army.Squads.Count} squads: {EffectText.Gold(price)} gold";
        Check(WordsInDialog().First() == $"Healers: {capital.Name}" && ButtonsNamed(heal).Any(), $"the window has a price for all of them, not \"{string.Join(" | ", Find<Button>(main.Dialog.Panel).Select(button => button.Text))}\"");
        await Photograph(pictures + "healers");
        await Choose(heal);
        Check(!main.Dialog.Visible && player.Gold == 5000 - price && army.Squads.Sum(squad => squad.FigureHealth.Sum()) > before && army.Squads.TrueForAll(squad => squad is { HealedToday: true, Movement: 0 }), $"the army is healed and stays: \"{main.Message}\"");
        Check(!main.TurnList.Rows.Any(row => row.Text.StartsWith("Heal: ", StringComparison.Ordinal)) && ButtonNamed("Healers") is { Disabled: true } done && done.TooltipText.StartsWith("They have healed everybody here today.", StringComparison.Ordinal), "after that they can do nothing more today, and the button says so");
        await Photograph(pictures + "healers-done");
        await Choose("Enter town");
        Check(ButtonsNamed("Healers").Any(button => button is not BuildingCard && button.Disabled) && ButtonsNamed("Equip").Any(), "the town has the same buttons");
        await Photograph(pictures + "healers-town");
        await Press(Key.Escape);
        await AskOneTownForEverything(pictures);
    }

    /// <summary>
    /// Healers, the temple and the workshops of one town can all have something to do at once. The list names them in the order in which an
    /// army needs them: whoever is hurt, then whoever is dead, and better weapons last. All of it can be read, and at a damaged place none
    /// of them does anything.
    /// </summary>
    private async Task AskOneTownForEverything(string pictures)
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        await WaitUntil(() => main.IsPlayersTurn);
        CampaignState state = session.Truth.State;
        Player player = state.Players[session.HumanPlayer];
        Site capital = session.HumanPlaces.Single();
        Army army = session.HumanArmies.Single();
        Arrange(session, () =>
        {
            capital.Buildings.AddRange(["base:mages-tower", "base:healers", "base:town-temple", "base:weaponsmith", "base:armourer"]);
            army.Position = capital.Position;
            GiveGold(session, 5000);
            army.Squads.ForEach(squad => squad.FigureHealth.RemoveRange(1, squad.FigureHealth.Count - 1));
            Squad hero = Squad.Fresh(session.Content, state.TakeId(), "base:warrior", level: 3);
            hero.FigureHealth.Clear();
            player.Fallen.Add(new FallenHero(1, hero));
        });
        await LookAt(capital);
        string[] wanted = [$"Heal: {capital.Name}", $"Bring back: {TitleOf("base:warrior")}", $"Equip: {capital.Name}"];
        string[] rows = [.. main.TurnList.Rows.Select(row => row.Text)];
        Check(rows.Where(wanted.Contains).SequenceEqual(wanted) && main.TurnList.Rows.Where(row => wanted.Contains(row.Text)).All(row => row.Kind == TurnRowKind.Order), $"the list leads to healers, temple and workshops in this order: \"{string.Join(" | ", rows)}\"");
        int last = Array.FindLastIndex(rows, wanted.Contains);
        Check(main.TurnList.Rows.Skip(last + 1).All(row => row.Kind is TurnRowKind.Goal or TurnRowKind.Victory), $"only what comes later stands below them: \"{string.Join(" | ", rows)}\"");
        await CheckNewsInTheList(wanted[0], $"For {EffectText.Gold(session.View.HealingOfferAt(capital).Price)} gold");
        await CheckNewsInTheList(wanted[1], "Level 3, for 500 gold");
        await ScrollTo(Find<Button>(main.TurnList).Single(button => button.Text == wanted[2]));
        await Photograph(pictures + "town-for-everything");

        string[] doors = ["Healers", "Bring back", "Equip"];
        Check(doors.All(door => ButtonNamed(door) is { Disabled: false }), "the panel of the town has a button for each of them");
        Arrange(session, () => capital.IsResting = true);
        await LookAt(capital);
        Check(doors.All(door => ButtonNamed(door) is { Disabled: true } button && button.TooltipText.StartsWith("This place is damaged. ", StringComparison.Ordinal)) && !main.TurnList.Rows.Any(row => wanted.Contains(row.Text)),
            $"nobody does anything at a damaged place, and every button says why: \"{string.Join(" | ", main.TurnList.Rows.Select(row => row.Text))}\"");
        await Photograph(pictures + "town-damaged");
    }
}
