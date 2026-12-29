using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>What champions steal and damage at places of others, as a player reads and does it.</summary>
internal sealed partial class SmokeTest
{
    private string Rogue => TitleOf("base:rogue");

    private string Send => $"Send the {Rogue}";

    /// <summary>
    /// Somebody alone at a village of a rival steals there, comes back to damage it, and is caught the third time. Then the same at a
    /// town where everything is against them, and at a lair. At the end a town of the player is damaged, and a rival sends thieves.
    /// </summary>
    /// <param name="pictures">What the names of the pictures begin with.</param>
    private async Task DoDeeds(string pictures)
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        await NextFrames();
        CampaignState state = session.Truth.State;
        DeedRules rules = session.Content.Rules.Deeds!;
        (Player us, Player them) = (state.Players[session.HumanPlayer], state.Players[1 - session.HumanPlayer]);
        Site village = state.Sites.First(site => session.Truth.PlaceOf(site).Kind == PlaceKind.Village);
        Army army = new() { Id = state.TakeId(), Owner = session.HumanPlayer, Position = TwoTilesFrom(village), Squads = [] };
        Arrange(session, () =>
        {
            village.Owner = 1 - session.HumanPlayer;
            village.Guards.Clear();
            village.Guards.Add(NewSquad("base:light-infantry"));
            army.Squads.Add(Thief(village, isCaught: false));
            state.Armies.Add(army);
        });
        await ClickOn(village.Position);
        Check(main.TurnList.Rows.Any(row => row.Text == $"{EffectText.One(Rogue)} is near {village.Name}" && row.Hint.Contains("The odds are 9 in 10.")), $"the list says that there is something to steal, not \"{string.Join(" | ", main.TurnList.Rows.Select(row => row.Text))}\"");
        Check(ButtonNamed(Send) is { Disabled: false } button && button.TooltipText.Contains("9 in 10"), "the panel of the village has a button for it, which says how likely it is");
        await Photograph($"{pictures}deeds-near");

        ulong before = state.Hash();
        int gold = session.Truth.StealableAt(village);
        await Choose(Send);
        CheckTheWindow(village, $"The odds are 9 in 10. If somebody catches them, they lose half of their health. Afterwards they cannot walk on today, and the whole realm is on watch for {rules.Watch} turns.", $"Steal {gold} gold", "Sabotage");
        await RestMouseOn(ButtonNamed("Sabotage"));
        CheckAllOfItIsSeen("Sabotage");
        await Photograph($"{pictures}deeds-window");
        await PutTheMouseAway();
        await Choose("Not now");
        Check(!main.Dialog.Visible && state.Hash() == before, "whoever only looks has done nothing");

        (int ours, int theirs) = (us.Gold, them.Gold);
        await Choose(Send);
        await Choose($"Steal {gold} gold");
        Check((us.Gold, them.Gold) == (ours + gold, Math.Max(0, theirs - gold)) && main.Message == $"Your {Rogue} brings {gold} gold from {village.Name}.", $"the gold is there at once, and the top line says so, not \"{main.Message}\"");
        Check(ButtonNamed(Send) is { Disabled: true, TooltipText: "Everybody there is on watch. Wait until that is over." }, $"the button says why nobody can go again, not \"{ButtonNamed(Send).TooltipText}\"");
        CheckThePanel($"On watch until turn {state.Turn + rules.Watch - 1}. No deed can be done here.");
        Check(!main.TurnList.Rows.Any(row => row.Text.Contains($" {Rogue} is near ", StringComparison.Ordinal)), "nothing is left to do there");
        await RestMouseOn(ButtonNamed(Send));
        await Photograph($"{pictures}stolen");
        await PutTheMouseAway();

        // As if everybody had forgotten it.
        Arrange(session, () => ComeAgain(village, isCaught: false));
        await ClickOn(village.Position);
        await Choose(Send);
        await Choose("Sabotage");
        Check(village.Rests == rules.SabotagedTurns && main.Message == $"{village.Name} makes nothing but food for {rules.SabotagedTurns} turns.", $"the village is damaged, and the top line says so, not \"{main.Message}\"");
        CheckThePanel($"Damaged: it makes nothing but food, and nobody joins or builds here. {rules.SabotagedTurns} turns to go.");
        await Photograph($"{pictures}damaged");

        Arrange(session, () => ComeAgain(village, isCaught: true));
        (int health, ours) = (army.Squads[0].FigureHealth[0], us.Gold);
        await ClickOn(village.Position);
        await Choose(Send);
        await Choose($"Steal {gold} gold");
        Check(army.Squads[0].FigureHealth[0] == health - (health / 2) && us.Gold == ours && main.Message == $"Your {Rogue} was caught at {village.Name} and has lost half of their health.", $"whoever is caught brings nothing home, and the top line says so, not \"{main.Message}\"");

        await GoWhereItIsHard(session, army, pictures);
        await StealFromALair(session, army, pictures);
        await LiveInADamagedTown(session, pictures);
        await HearOfThieves(session, pictures);
        await LeadQuietlyAndHeal(pictures);

        void ComeAgain(Site site, bool isCaught)
        {
            army.Squads.Clear();
            army.Squads.Add(Thief(site, isCaught));
            (them.WatchUntil, site.Rests) = (0, 0);
        }

        Squad Thief(Site site, bool isCaught) => FindAThief(session, site, isCaught, state.Turn);

        Squad NewSquad(string unit) => Squad.Fresh(session.Content, state.TakeId(), unit, level: 1);

        GridPoint TwoTilesFrom(Site site) => FindTwoTilesFrom(session.Truth, site.Position);
    }

    /// <summary>The window names everything that makes it harder, and what would make it easier.</summary>
    private async Task GoWhereItIsHard(GameSession session, Army army, string pictures)
    {
        CampaignState state = session.Truth.State;
        Site capital = state.Sites.First(site => site.Owner == 1 - session.HumanPlayer && session.Truth.PlaceOf(site).Kind == PlaceKind.Town);
        Arrange(session, () =>
        {
            state.Players[capital.Owner].WatchUntil = 0;
            army.Squads.Clear();
            army.Squads.AddRange(((string[])["base:rogue", "base:heavy-infantry"]).Select(unit => Squad.Fresh(session.Content, state.TakeId(), unit, level: 1)));
            army.Position = FindTwoTilesFrom(session.Truth, capital.Position);
            capital.Guards.Add(Squad.Fresh(session.Content, state.TakeId(), "base:ranger", level: 1));
        });
        await ClickOn(capital.Position);
        Check(!main.TurnList.Rows.Any(row => row.Text.Contains($" {Rogue} is near ", StringComparison.Ordinal)), "the list does not lead anybody to where it would go wrong");
        await Choose(Send);
        CheckTheWindow(
            capital,
            "The odds are 1 in 4. It is harder because it is a town, somebody there watches as quietly as they walk and others are with them. Level 3 and level 5 make it easier.",
            $"Steal {session.Truth.StealableAt(capital)} gold", "Sabotage");
        await Photograph($"{pictures}deeds-hard");
        await Choose("Not now");
    }

    private async Task StealFromALair(GameSession session, Army army, string pictures)
    {
        CampaignState state = session.Truth.State;
        Site lair = state.Sites.First(site => session.Truth.PlaceOf(site) is { Kind: PlaceKind.Lair, Tier: < 3 } && site.Owner == Player.Nobody && site.EmptyUntil is null);
        Arrange(session, () =>
        {
            army.Squads.RemoveAt(1);
            army.Position = FindTwoTilesFrom(session.Truth, lair.Position);
        });
        await ClickOn(lair.Position);
        await Choose(Send);
        CheckTheWindow(lair, "those who live there are on watch", "Steal a third of the gold");
        await Photograph($"{pictures}deeds-lair");
        await Choose("Not now");

        // A rival has emptied it. Their whole realm is on watch, but there is nobody left here from whom anybody could steal.
        Arrange(session, () =>
        {
            (lair.Owner, lair.EmptyUntil) = (1 - session.HumanPlayer, state.Turn + 9);
            lair.Guards.Clear();
            state.Players[lair.Owner].WatchUntil = state.Turn + 1;
        });
        await ClickOn(lair.Position);
        Check(main.PlacePanel.Words.Contains("Empty.", StringComparison.Ordinal) && !main.PlacePanel.Words.Contains("On watch", StringComparison.Ordinal), $"nobody is on watch at an empty lair, but the panel says \"{main.PlacePanel.Words}\"");
    }

    /// <summary>The owner reads at the place itself why nothing goes on there.</summary>
    private async Task LiveInADamagedTown(GameSession session, string pictures)
    {
        Site capital = session.HumanPlaces.Single();
        Arrange(session, () => (capital.Rests, capital.IsResting) = (1, true));
        await LookAt(capital);
        CheckThePanel("Damaged: it makes nothing but food, and nobody joins or builds here. 2 turns to go.");
        Check(ButtonNamed("Recruit") is { Disabled: true, TooltipText: DeedText.Damaged }, "nobody can be recruited in a damaged town, and the button says why");
        await Photograph($"{pictures}damaged-own");
        await Choose("Enter town");
        Check(Find<Label>(main.TownScreen).Any(label => label.IsVisibleInTree() && label.Text.StartsWith(DeedText.Damaged, StringComparison.Ordinal)), "the town itself says why nothing is built");
        BuildingCard[] cards = [.. Find<Button>(main.TownScreen).OfType<BuildingCard>()];
        Check(cards.Length > 0 && cards.All(card => card.TooltipText.Contains(DeedText.Damaged, StringComparison.Ordinal) != capital.Buildings.Exists(building => session.Content.Buildings[building].Name == card.Text)),
            "every building says it, too, unless it stands");
        await Photograph($"{pictures}damaged-town");
        await Press(Key.Escape);
    }

    /// <summary>The list says what a rival has done, and who it was only if somebody was caught.</summary>
    private async Task HearOfThieves(GameSession session, string pictures)
    {
        CampaignState state = session.Truth.State;
        Site village = state.Sites.Single(site => site.Id == "north-village");
        Army? thieves = null;
        Arrange(session, () =>
        {
            village.Owner = session.HumanPlayer;
            village.Guards.Clear();
            village.Guards.Add(Squad.Fresh(session.Content, state.TakeId(), "base:light-infantry", level: 1));
        });
        int gold = session.Truth.StealableAt(village);
        int watch = session.Content.Rules.Deeds!.Watch;
        string who = $"{EffectText.One(TitleOf("base:rogue", 1 - session.HumanPlayer))} of Chaos";
        await HearOf(isCaught: false, $"Stolen from {village.Name}", $"{gold} gold, on watch for {watch} turns", $"Somebody has stolen {gold} gold at {village.Name}.", "robbed");
        await HearOf(isCaught: true, $"Caught at {village.Name}", $"{who}, on watch for {watch} turns", $"{who} was caught at {village.Name}.", "thief-caught");

        async Task HearOf(bool isCaught, string news, string detail, string whole, string picture)
        {
            Arrange(session, () =>
            {
                state.Players[session.HumanPlayer].WatchUntil = 0;
                state.Armies.RemoveAll(army => army == thieves);

                // The rival may play in this turn or in the next one, depending on who began.
                Squad thief = FindAThief(session, village, isCaught, state.Turn, state.Turn + 1);
                thieves = new Army { Id = state.TakeId(), Owner = 1 - session.HumanPlayer, Position = FindTwoTilesFrom(session.Truth, village.Position), Squads = [thief] };
                state.Armies.Add(thieves);
            });
            await RestAndEndTurn(session);
            whole = $"{whole} Everybody is on watch for {watch} turns.";
            Check(main.Message.Contains(whole, StringComparison.Ordinal), $"the top line says \"{whole}\", not \"{main.Message}\"");
            Check(main.TurnList.Rows.Any(row => row.Text == news && row.Detail == detail && row.Hint == $"{whole}\n{DeedText.WhatHelps(session.Content.Rules.Deeds!)}"), $"the list says \"{news}\", not \"{string.Join(" | ", main.TurnList.Rows.Select(row => row.Text))}\"");
            await LookAt(village);

            // Beside large text the list is folded away.
            string? folded = Find<Button>(main.TurnList).FirstOrDefault(button => button.IsVisibleInTree() && button.Text.StartsWith("To do: ", StringComparison.Ordinal))?.Text;
            if (folded is not null)
            {
                await Choose(folded);
            }

            // In a small window there is only room for an army in sight and for how to win, until the player asks for the rest.
            if (RowOf(news) is null && Find<Button>(main.TurnList).FirstOrDefault(button => button.IsVisibleInTree() && IsForTheRest(button.Text)) is { } more)
            {
                await Choose(more.Text);
            }

            await Photograph($"{pictures}{picture}");
            Button? row = RowOf(news);
            Check(row is not null, $"the list has room for \"{news}\" beside the place, not only for {string.Join(" | ", Find<Button>(main.TurnList).Where(button => button.IsVisibleInTree()).Select(button => $"{button.Text} at {button.GetGlobalRect()}"))}, {main.TurnList.GetCombinedMinimumSize()} in {main.TurnList.FreeArea()}, with the panel at {main.PlacePanel.GetGlobalRect()} saying \"{main.PlacePanel.Words}\" below \"{main.Message}\" and all of {string.Join(" | ", main.TurnList.Rows.Select(known => $"{known.Text}: {known.Detail}"))}");
            await RestMouseOn(row!);
            CheckAllOfItIsSeen(news);
            await Photograph($"{pictures}{picture}-explained");
            await PutTheMouseAway();
            if (folded is not null)
            {
                await Choose(folded);
            }
        }

        Button? RowOf(string news) => Find<Button>(main.TurnList).SingleOrDefault(button => button.IsVisibleInTree() && button.Text == news);

        static bool IsForTheRest(string text) => text.StartsWith("and ", StringComparison.Ordinal) && text.EndsWith(" more", StringComparison.Ordinal);
    }

    /// <summary>What champions do for their army by themselves: others see it later, and the wounded are better on the next morning.</summary>
    private async Task LeadQuietlyAndHeal(string pictures)
    {
        GameSession session = NewGame("Order");
        Army army = session.HumanArmies.Single();
        Squad hurt = army.Squads[1];
        Arrange(session, () =>
        {
            army.Squads.AddRange(((string[])["base:rogue", "base:mage"]).Select(unit => Squad.Fresh(session.Content, session.Truth.State.TakeId(), unit, level: 1)));
            for (int figure = 0; figure < hurt.FigureHealth.Count; figure++)
            {
                hurt.FigureHealth[figure] /= 4;
            }
        });
        main.StartSession(session);
        await NextFrames();
        Control seenFrom = Find<Control>(main).Single(control => control.IsVisibleInTree() && control.TooltipText.StartsWith("Others see this army from ", StringComparison.Ordinal));
        await RestMouseOn(seenFrom);
        Check(seenFrom.TooltipText.Replace('\n', ' ').Contains($" {EffectText.One(Rogue)} halves that. "), $"the explanation says who leads the army so quietly, not \"{seenFrom.TooltipText}\"");
        CheckAllOfItIsSeen("how far others see the army");
        await Photograph($"{pictures}quiet-march");

        Squad mage = army.Squads[^1];
        int healing = session.Truth.TendingOf(mage);
        SquadCard card = main.Squads.Last();
        Check(healing > 0 && card.TooltipText.Contains(AbilityText.Tending(healing, mage.Mana, main.Dialog.IsCrowded), StringComparison.Ordinal), $"the card of a mage says how much they will heal, not \"{card.TooltipText}\"");
        await PutTheMouseAway();
        await Photograph($"{pictures}wounded");
        int before = hurt.FigureHealth.Sum();
        await RestAndEndTurn(session);
        Check(hurt.FigureHealth.Sum() - before >= Math.Min(healing, before * 3), $"the wounded are better, from {before} to {hurt.FigureHealth.Sum()}");
        await Photograph($"{pictures}tended");
    }

    /// <summary>The dice belong to the champion, so it takes only a few to find one who has luck in all these turns, or in none.</summary>
    private static Squad FindAThief(GameSession session, Site site, bool isCaught, params int[] turns)
    {
        CampaignState state = session.Truth.State;
        Squad thief;
        do
        {
            thief = Squad.Fresh(session.Content, state.TakeId(), "base:rogue", level: 1);
        }
        while (Array.Exists(turns, turn => Rng.ForPurpose(state.Seed, $"deed-{site.Id}-{thief.Id}", turn).Chance(session.Content.Rules.Deeds!.Odds[0]) == isCaught));
        return thief;
    }

    private void CheckTheWindow(Site site, string words, params string[] choices)
    {
        string[] said = [.. WordsInDialog()];
        Check(main.Dialog.Visible && said.Contains($"{OnCard("base:rogue", 1)}, at {site.Name}") && Array.Exists(said, text => text.Contains(words)), $"the window says who goes where, and what counts, not \"{string.Join("\", \"", said)}\"");
        ChoiceButton[] offered = [.. Find<Button>(main.Dialog).OfType<ChoiceButton>()];
        Check(offered.Select(button => button.Text.Split('\n')[0]).SequenceEqual(choices) && Array.TrueForAll(offered, button => !button.Disabled && button.LeastWidth <= button.Size.X), $"it offers {string.Join(" and ", choices)}, and all words fit");
    }

    private void CheckThePanel(string line) =>
        Check(main.PlacePanel.Words.Split('\n').Contains(line), $"the panel says \"{line}\", not \"{main.PlacePanel.Words}\"");

    private Task PutTheMouseAway() => MoveMouse(main.GetViewport().GetVisibleRect().GetCenter(), by: Vector2.One, held: 0);

    /// <summary>A free tile from which a champion can just reach a place.</summary>
    private static GridPoint FindTwoTilesFrom(Campaign campaign, GridPoint place) =>
        campaign.Map.Grid.TilesWithin(place, campaign.Content.Rules.Deeds!.Reach).First(tile => campaign.Map.Grid.StepsBetween(tile, place) == 2
            && campaign.Map.TerrainAt(tile).IsPassable && campaign.SiteAt(tile) is null && campaign.ArmyAt(tile) is null);
}
