using Covenant.Core.Balance;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>Races that learn at their own pace, and races that carry the elements of their faith in them. Both are in the pack of the page about packs.</summary>
internal sealed partial class SmokeTest
{
    /// <summary>
    /// A people of Stilters, Elves and Humans has beaten somebody. The window after the battle names everybody who has learned another
    /// amount than the others. The game of the scene before it is still there.
    /// </summary>
    private async Task LearnAtTheirOwnPace(string size)
    {
        GameSession session = main.Session!;
        Campaign campaign = session.Truth;
        CampaignState state = campaign.State;
        Army army = session.HumanArmies.Single();
        int lord = state.Players[session.HumanPlayer].Lord!.Value;

        // Whoever waits outside learns nothing, so all six have to be on the field at once.
        Site lair = state.Sites.Where(site => site.Owner == Player.Nobody && campaign.PlaceOf(site) is { Kind: PlaceKind.Lair, Slots: >= 6 } && StepsFrom(campaign, site.Position).Any())
            .MinBy(site => campaign.Map.Grid.Distance(site.Position, army.Position))!;
        Arrange(session, () =>
        {
            string leader = army.Squads.Single(squad => squad.Id == lord).Unit;
            army.Squads.Clear();
            army.Squads.Add(Squad.Fresh(session.Content, lord, leader, level: 10));
            army.Squads.AddRange(((string[])["base:mage", "base:light-infantry", "base:elf-archer", "marsh:stiltfolk-light-infantry-low", "marsh:stiltfolk-archer"])
                .Select(unit => Squad.Fresh(session.Content, state.TakeId(), unit, level: 10)));
            army.Position = StepsFrom(campaign, lair.Position).First();

            // Whatever they could find there would stand in the same window.
            state.Artifacts.Clear();
            do
            {
                lair.Guards.Clear();
                lair.Guards.AddRange(Enumerable.Range(0, 3).Select(_ => Squad.Fresh(session.Content, state.TakeId(), "base:ogre", level: 2)));
            }
            while (campaign.SetOf(lair) is not null || campaign.CaptiveOf(lair) is not null);
        });
        await ClickOn(lair.Position, with: MouseButton.Right);
        await ClickOn(lair.Position, above: -32, MouseButton.Right);
        await WaitUntil(() => main.Dialog.Visible);
        await Choose("Automatic");
        Check(army.Squads.Count == 6, $"all of them are left, not only {army.Squads.Count}");
        int[] learned = [.. army.Squads.Select(squad => squad.Experience - Combat.ExperienceFor(session.Content.Rules, 10))];
        (int leading, int casting, int human, int elf, int low, int archer) = (learned[0], learned[1], learned[2], learned[3], learned[4], learned[5]);
        Check(
            casting >= 50 && human == elf && low == archer && Math.Abs((casting * 0.8) - human) <= 1 && Math.Abs((casting * 0.64) - low) <= 1 && Math.Abs((casting * 1.25) - leading) <= 1,
            $"Stilters keep 64% where others keep 80%, and champions learn as ever, not {string.Join(", ", learned)}");
        string expected = $"Experience, shared by 6: {human} each, {low} for Stilter troops, {casting} for champions, {leading} for your lord.";
        Label line = Find<Label>(main.Dialog).Single(label => label.Text.StartsWith("Experience", StringComparison.Ordinal) || label.Text.Contains("\nExperience", StringComparison.Ordinal));
        Check(line.Text.Split('\n').Contains(expected), $"the window names everybody who has learned another amount: \"{expected}\", not \"{line.Text}\"");
        await ScrollTo(line);
        await Photograph($"{size}experience-of-each-race");
        SquadCard card = main.Dialog.FindChildren("*", "Button", recursive: true, owned: false).OfType<SquadCard>().First(own => own.TooltipText.StartsWith("Low Stilter Light Infantry", StringComparison.Ordinal));
        Check(card.TooltipText.Contains("% health, learns 20% less than others\n", StringComparison.Ordinal) && card.TooltipText.Contains($"\nLearned {low} experience, ", StringComparison.Ordinal),
            $"and the card says why, not \"{card.TooltipText}\"");
        if (size.Length > 0)
        {
            Window window = main.GetTree().Root;
            Vector2I usual = window.Size;
            window.Size = LeastScreen;
            await WithTheLargestText(async () =>
            {
                await ScrollTo(line);
                await Photograph("largest-experience-of-each-race");
                Rect2 screen = main.GetViewport().GetVisibleRect();
                Check(screen.Encloses(line.GetGlobalRect()), $"all of the line is on the screen {screen}, not at {line.GetGlobalRect()}");
                await RestMouseOn(card);
                await Photograph("largest-learns-slowly");
                Check(screen.Encloses(OpenExplanation()), $"and all of the card, not at {OpenExplanation()}");
                await MoveMouse(main.Dialog.Panel.GetGlobalRect().Position + new Vector2(3, 3), by: Vector2.One, held: 0);
            });
            window.Size = usual;
            await NextFrames();
        }

        await Choose("Continue");
        CheckWordsAboutEachRace(session, army);
    }

    /// <summary>What the line says of armies that are hard to arrange. A squad of a third people comes from a captured town.</summary>
    private static void CheckWordsAboutEachRace(GameSession session, Army army)
    {
        Arrange(session, () => army.Squads.Add(Squad.Fresh(session.Content, session.Truth.State.TakeId(), "marsh:mudfolk-archer", level: 1)));
        PlayerView view = session.View;
        int[] ids = [.. army.Squads.Select(squad => squad.Id)];
        (int lord, int mage, int human, int low, int archer, int mud) = (ids[0], ids[1], ids[2], ids[4], ids[5], ids[6]);
        CheckLearning(view, "Experience: 64 for your Low Stilter Light Infantry.", new() { [low] = 64 });
        CheckLearning(view, "Experience: 100 for your Mage.", new() { [mage] = 100 });
        CheckLearning(view, "Experience, shared by 3: 64 each, 125 for your lord.", new() { [lord] = 125, [low] = 64, [archer] = 64 });
        CheckLearning(view, "Experience, shared by 3: 64 each, 100 for champions, 125 for your lord.", new() { [lord] = 125, [mage] = 100, [low] = 64 });
        CheckLearning(view, "Experience, shared by 2: 100 each, 125 for your lord.", new() { [lord] = 125, [mage] = 100 });
        CheckLearning(view, "Experience, shared by 2: 72 for Mud troops, 64 for Stilter troops.", new() { [low] = 64, [mud] = 72 });
        CheckLearning(
            view, "Experience, shared by 6: 80 each, 72 for Mud troops, 64 for Stilter troops, 100 for champions, 125 for your lord.",
            new() { [lord] = 125, [mage] = 100, [human] = 80, [low] = 64, [archer] = 64, [mud] = 72 });

        // Little experience is rounded to the same number, and then there is nothing to tell apart.
        CheckLearning(view, "Experience, shared by 3: 1 each.", new() { [human] = 1, [low] = 1, [mage] = 1 });
        CheckLearning(view, "Experience, shared by 3: 2 each, 1 for Stilter and Mud troops.", new() { [human] = 2, [low] = 1, [mud] = 1 });
    }

    /// <summary>Bellfounders strike with the elements of their faith. One reads it before the game, about the whole people and on each card.</summary>
    private async Task CarryTheirFaith(string size)
    {
        await Press(Key.Escape);
        await Choose("New game");
        await Choose("Random world");
        Select(CulturesOf(row: 0), "Belltowers");
        Set(row: 0, "Air", "Earth", "Bellfounder", "Human", "Dwarf");
        await NextFrames();
        string about = Summary().GetChildren().OfType<Label>().First().Text;
        Check(
            about.Contains(
                "\nBellfounder troops do 4% more damage of Air and 4% of Earth by nature.\nYou recruit Bellfounder, Human and Dwarven troops, who keep 80% of their experience.\n", StringComparison.Ordinal),
            $"the window says what they do by nature, not \"{about}\"");
        const string Gift = "\nBy nature: +4% damage of Air, +4% of Earth\n";
        Control[] army = [.. Summary().Explained.Where(figure => figure.TooltipText.StartsWith("Bellfounder ", StringComparison.Ordinal))];
        Check(army.Length > 0 && army.All(figure => figure.TooltipText.Contains(Gift, StringComparison.Ordinal)), "and so does the first army");
        await ScrollTo(Summary().Explained[^1]);
        await Photograph($"{size}faith-in-a-race");
        await Choose("Start");
        await WaitUntil(() => main.IsPlayersTurn);
        await Choose("Recruit");
        string bell = ButtonNamed("Bellfounder Heavy Infantry").TooltipText;
        Check(bell.Contains(Gift, StringComparison.Ordinal), $"each of their cards says it, not \"{bell}\"");
        await RestMouseOn(ButtonNamed("Bellfounder Heavy Infantry"));
        await Photograph($"{size}faith-by-nature");
        await MoveMouse(main.Dialog.Panel.GetGlobalRect().Position + new Vector2(3, 3), by: Vector2.One, held: 0);
        await Choose("Human troops");
        Check(!ButtonNamed("Heavy Infantry").TooltipText.Contains("By nature: ", StringComparison.Ordinal), "and nobody else's does");
        await Choose("Back");

        // A pure faith has its element twice, and whoever serves nobody has no faith. What an Enchanter adds has a line of its own.
        GameSession session = main.Session!;
        (GameContent content, FactionDef faction) = (session.Content, session.FactionOf(session.HumanPlayer)!);
        (FactionDef air, RaceDef race) = (faction with { Faith = "base:air" }, content.Races["marsh:bellfolk"]);
        UnitDef heavy = content.Units["marsh:bellfolk-heavy-infantry"];
        string[] words = [RaceText.GiftOf(content, air, heavy), RaceText.Strikes(content, race, air), RaceText.GiftOf(content, owner: null, heavy)];
        Check(words.SequenceEqual(["+8% damage of Air", "Bellfounder troops do 8% more damage of Air by nature.", string.Empty]), $"a pure faith counts twice, not \"{string.Join(" | ", words)}\"");
        string enchanted = EffectText.Describe(content, heavy, level: 1, default, owner: faction, kit: new Kit(0, Blessing: 2));
        Check(enchanted.Contains(Gift, StringComparison.Ordinal) && enchanted.Contains(", enchanted +2 (", StringComparison.Ordinal) && enchanted.Contains("+12% damage of Air, +12% of Earth, -30% harm from spells)", StringComparison.Ordinal),
            $"both have their own line, not \"{enchanted}\"");
    }
}
