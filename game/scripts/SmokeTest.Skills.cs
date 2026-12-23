using System.Collections.Frozen;
using Covenant.Core.Balance;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

// What champions learn: how the player hears of it, and how they decide.
internal sealed partial class SmokeTest
{
    /// <summary>
    /// The lord can learn two skills, and a mage beside them one. The list says so, and nothing else does or waits for it. The
    /// player looks, puts it off, and then chooses for the lord.
    /// </summary>
    /// <param name="pictures">What the names of the pictures begin with.</param>
    private async Task ChooseSkills(string pictures)
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        await NextFrames();
        Check(!main.TurnList.Rows.Any(row => row.Kind == TurnRowKind.Skill), "nobody can learn anything on the first day");

        Player player = session.Truth.State.Players[session.HumanPlayer];
        List<Squad> squads = session.HumanArmies.Single().Squads;
        Squad lord = squads.Single(squad => squad.Id == player.Lord);
        Squad mage = Squad.Fresh(session.Content, session.Truth.State.TakeId(), "base:mage", level: 2);
        Arrange(session, () =>
        {
            (lord.Level, lord.Specialization, mage.Specialization) = (3, "base:logistics", "base:healing");
            squads.Insert(squads.IndexOf(lord) + 1, mage);
            squads.Add(Squad.Fresh(session.Content, session.Truth.State.TakeId(), "base:archer", level: 1));
            player.Gold = 0;
        });
        await Press(Key.S);
        await NextFrames();
        const string Both = "Choose skills: 2 champions";
        Check(main.TurnList.Rows.Count(row => row.Kind == TurnRowKind.Skill && row.Text == Both) == 1, $"the list says who can learn, not \"{string.Join(" | ", main.TurnList.Rows.Select(row => row.Text))}\"");
        Check(ButtonNamed("End turn (Space)").ThemeTypeVariation == Widgets.UsualButton, "a choice can wait, so nothing but the end of the turn is left to do");
        Check(main.TurnList.Visible, "the list stays in sight above an army with two rows of squads, even with the largest text");
        Check(Find<Button>(main.TurnList).Any(button => button.Text == Both && button.IsVisibleInTree()), "even folded away, the list says that somebody can choose a skill");
        await Photograph(pictures + "can-learn");

        // The plus on the card opens the window, and leaves the squad where it is.
        await ClickOnPlus(squads.IndexOf(lord));
        Check(IsAskedAbout("Captain, level 3") && CardOf(lord).ButtonPressed, "the plus on a card asks what the champion shall learn, and nobody stays behind for it");
        ChoiceButton[] offered = [.. Find<Button>(main.Dialog).OfType<ChoiceButton>()];
        Check(offered.Length == session.Content.Skills.Count && offered.All(button => !button.Disabled && button.LeastWidth <= button.Size.X), "every skill is there to choose, and its words fit");
        await Photograph(pictures + "choose-skill");
        await Choose("Later");
        Check(!main.Dialog.Visible && session.View.ChoicesLeft(lord) == 2 && main.TurnList.Rows.Any(row => row.Text == Both), "whoever puts it off keeps the choice");

        await ClickOnPlus(squads.IndexOf(lord));
        await Choose("Archery 1");
        Check(lord.Skills is ["base:archery"] && IsAskedAbout("Captain, level 3") && ButtonsNamed("Archery 2").Any(), "after one choice the next one follows");
        await Choose("Logistics 2 (specialization)");
        Check(IsAskedAbout("Mage, level 2") && ButtonNamed("Archery 1").Text.EndsWith("the Captain here knows it already", StringComparison.Ordinal), $"the next champion follows, and reads what the army would not gain, not \"{ButtonNamed("Archery 1").Text}\"");
        Check(ButtonNamed("Archery 1") is ChoiceButton { State: ChoiceState.NotNow, Disabled: false } && ButtonNamed("Protection 1") is ChoiceButton { State: ChoiceState.Now }, "what brings the army nothing is less bright, and can still be chosen");
        await Photograph(pictures + "choose-second-skill");

        // A pack can bring a skill that helps the champion alone in another way. Then it does not matter who else knows it.
        SkillDef calm = new("mod:calm", "Calm", Mana: 30);
        CampaignView other = new(session.Content with { Skills = new[] { calm }.ToFrozenDictionary(skill => skill.Id) }, session.View.Map, session.View.State);
        List<Squad> two = [Squad.Fresh(other.Content, 1, "base:captain", level: 2), Squad.Fresh(other.Content, 2, "base:mage", level: 2)];
        two[0].Skills.Add(calm.Id);
        string offer = SkillText.Offer(other, new Army { Id = 0, Owner = session.HumanPlayer, Position = default, Squads = two }, two[1], calm, out bool helps);
        Check(helps && offer == "Calm 1\n+30 mana\nfor the Mage alone", $"mana is for whoever learns it, not \"{offer}\"");
        await Press(Key.Escape);
        Check(main.Message == "Your Captain knows Logistics 2 now.", $"the top line says what has been learned, not \"{main.Message}\"");
        const string Best = "Skills: Archery 1, Healing 1, Logistics 2";
        Check(Find<Label>(main).Any(label => label.Text == Best || label.TooltipText.StartsWith(Best + "\n", StringComparison.Ordinal)), "the panel of the army counts the best of each skill");
        SquadCard card = CardOf(lord);
        Check(card.TooltipText.Contains("\nSkills: Archery 1, Logistics 2 (specialization)\n", StringComparison.Ordinal) && !card.TooltipText.Contains("Can learn", StringComparison.Ordinal), $"the card says what they know, not \"{card.TooltipText}\"");
        await RestMouseOn(card);
        await Photograph(pictures + "champion");

        // Ending the turn asks nothing about it. The last choice is still open afterwards, and in a saved game too.
        Arrange(session, () => player.Gold = 1000);
        await Press(Key.Space);
        await WaitUntil(() => main.IsPlayersTurn);
        await SaveAndLoad();
        await NextFrames();
        const string One = "Choose a skill: Mage";
        Check(main.TurnList.Rows.Any(row => row.Text == One) && main.Session!.View.ChoicesLeft(mage) == 1, "a choice waits from turn to turn");
        if (ButtonsNamed(One).Any())
        {
            Button row = ButtonsNamed(One).First();
            GD.Print($"DIAG before: row {row.GetGlobalRect()} list {main.TurnList.GetGlobalRect()} area {main.TurnList.FreeArea()} hover {main.GetViewport().GuiGetHoveredControl()} panels {string.Join(" / ", main.Panels.Select(panel => $"{panel.GetType().Name} {panel.GetGlobalRect()}"))}");
            string Path(Control? control) => control is null ? "none" : $"{control.GetPath()} #{control.GetInstanceId()} {(control as Button)?.Text}";
            GD.Print($"DIAG hover {Path(main.GetViewport().GuiGetHoveredControl())} row #{row.GetInstanceId()} arriving {main.IsArriving} dragging {main.GetViewport().GuiIsDragging()} disabled {row.Disabled} paused {main.GetTree().Paused} windows {string.Join(" / ", main.GetTree().Root.FindChildren("*", nameof(Window), recursive: true, owned: false).OfType<Window>().Where(window => window.Visible).Select(window => $"{window.GetPath()} {window.Position} {window.Size}"))}");
            row.GuiInput += input => GD.Print($"DIAG row input {input.AsText()}");
            row.ButtonDown += () => GD.Print("DIAG row down");
            row.ButtonUp += () => GD.Print("DIAG row up");
            row.Pressed += () => GD.Print("DIAG row pressed");
            for (int frame = 0; frame < 8; frame++)
            {
                await main.ToSignal(main.GetTree(), SceneTree.SignalName.ProcessFrame);
                GD.Print($"DIAG frame {frame}: same {GodotObject.IsInstanceValid(row) && row.IsInsideTree()} area {main.TurnList.FreeArea()}");
            }

            await Pick(One);
            GD.Print($"DIAG after: dialog {main.Dialog.Visible} words {string.Join(" | ", WordsInDialog())} message {main.Message} same {GodotObject.IsInstanceValid(row) && row.IsInsideTree()} hover {main.GetViewport().GuiGetHoveredControl()} rows {string.Join(" | ", main.TurnList.Rows.Select(each => each.Text))}");
            Check(IsAskedAbout("Mage, level 2"), $"the row in the list leads to the choice, not to \"{string.Join(" | ", WordsInDialog())}\", with \"{main.Message}\" above");
            await Press(Key.Escape);
        }

        SquadCard CardOf(Squad squad) => main.Squads.ElementAt(squads.IndexOf(squad));

        async Task ClickOnPlus(int squad)
        {
            await NextFrames();
            SquadCard card = main.Squads.ElementAt(squad);
            await ScrollTo(card);
            await Click(card.GetGlobalRect().Position + card.Plus.GetCenter());
        }

        bool IsAskedAbout(string who) => main.Dialog.Visible && WordsInDialog().Contains($"{who}: choose a skill");
    }

    /// <summary>A battle brings the lord a level, and the window after it says what that means. A new champion says what they are best at.</summary>
    private async Task HearOfSkills()
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        Player player = session.Truth.State.Players[session.HumanPlayer];
        Site capital = session.HumanPlaces.Single();
        UnitDef hero = session.Content.Units["base:warrior"];
        Arrange(session, () =>
        {
            player.Gold = 5000;
            capital.Buildings.AddRange(session.Content.Buildings.Values.Where(building => building.District == hero.District).Select(building => building.Id).Except(capital.Buildings).ToArray());
        });
        await LookAt(capital);
        await Choose("Recruit");
        Check(ButtonNamed(hero.Name).TooltipText.Contains("Comes with a specialization of their own", StringComparison.Ordinal), "the window for recruits says what a champion brings");
        await Choose(hero.Name);
        Squad joined = session.View.ChampionsOf(session.HumanPlayer).Single(squad => squad.Unit == hero.Id);
        string own = session.Content.Skills[joined.Specialization!].Name;
        Check(main.Message == $"New at {capital.Name}: {hero.Name}. Specialization: {own}.", $"the player hears what a new champion is best at, not \"{main.Message}\"");
        await Photograph("champion-joins");

        Army army = session.Truth.ArmyOfLord(session.HumanPlayer)!;
        Army rival = RivalOf(session);
        Meet(session, strong: army, weak: rival);
        Arrange(session, () =>
        {
            army.Squads.Single(squad => squad.Id == player.Lord).Experience = Combat.ExperienceFor(session.Content.Rules, 2) - 1;

            // With another army the rival is still in the game after this battle.
            CampaignState state = session.Truth.State;
            GridPoint free = StepsFrom(session.Truth, capital.Position).First(tile => session.Truth.ArmyAt(tile) is null && session.Truth.SiteAt(tile) is null);
            state.Armies.Add(new Army { Id = state.TakeId(), Owner = rival.Owner, Position = free, Squads = [Squad.Fresh(session.Content, state.TakeId(), "base:light-infantry", level: 1)] });
        });
        await SendToArmy(rival.Position);
        await Choose("Automatic");
        Check(WordsInDialog().SelectMany(words => words.Split('\n')).Any(line => line.StartsWith("Your Captain", StringComparison.Ordinal) && line.EndsWith("can learn a skill.", StringComparison.Ordinal)),
            $"the window after the battle says who can learn, not \"{string.Join(" | ", WordsInDialog())}\"");
        await Photograph("result-learn");
        await Choose("Continue");
        Check(!main.Dialog.Visible, "and asks nothing about it");
    }
}
