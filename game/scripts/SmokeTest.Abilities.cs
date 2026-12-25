using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>What champions can do beside fighting and casting, as a player reads, uses and sees it.</summary>
internal sealed partial class SmokeTest
{
    private const string Hiding = "Hide";
    private const string HeavyBlows = "Heavy Blows";
    private const string StandTogether = "Stand Together";

    /// <summary>
    /// All abilities in one battle: both orders of somebody who leads, hiding on both sides, and what helps those around a champion by
    /// itself. Before that, what the cards of champions say about them.
    /// </summary>
    /// <param name="pictures">Put before the names of the pictures.</param>
    private async Task UseAbilities(string pictures)
    {
        await ReadWhatChampionsCanDo(pictures);
        GameSession session = await WalkIntoBattle($"{pictures}abilities-world");
        CampaignState state = session.Truth.State;
        List<Squad> army = session.HumanArmies.Single().Squads;
        List<Squad> guards = session.Truth.SiteAt(state.Pending!.Target)!.Guards;
        Arrange(session, () =>
        {
            army.RemoveRange(1, army.Count - 1);
            Add(army, level: 4, "base:light-infantry", "base:light-infantry", "base:rogue", "base:mage");
            guards.Clear();
            Add(guards, level: 1, "base:rogue", "base:light-infantry", "base:light-infantry", "base:archer");
        });

        // As somebody chose it in an earlier battle. So nobody uses anything up before it is seen here.
        Settings.ChampionsActAlone = false;
        await Choose("Fight");
        BattleView view = main.CurrentBattle!;
        Settings.BattleSpeed = 1;
        BattleSquad[] ours = [.. view.Battle.Squads.Where(squad => squad.Side == view.Side)];
        BattleSquad leader = ours.Single(squad => squad.SquadId == army[0].Id);
        BattleSquad rogue = ours.Single(squad => squad.Unit.Id == "base:rogue");
        BattleSquad hider = view.Battle.Squads.Single(squad => squad.Side != view.Side && squad.Unit.Id == "base:rogue");
        Check(ours.Where(squad => squad.Abilities.Count + squad.Spells.Count > 0).All(squad => !squad.CastsAlone) && hider.CastsAlone, "a battle begins with the choice of the last one, and only for the player");

        await SelectByCard(view, leader);
        Check(Find<Label>(main.Actions).Any(label => label.Text == leader.Unit.Name), "the bar names whoever has the abilities, and says nothing of mana that nobody has");
        BattleSquad[] reached = await SeeWhomItHelps(view, leader, $"{pictures}ability-reach");
        await UseWithAClick(view, leader, reached);
        await HideOnBothSides(view, rogue, hider, pictures);
        await FightAsAnExample(view, leader, ours, pictures);

        // What was chosen in an earlier battle is for whoever leads by hand. Captains need what they counted on.
        await Choose("Automatic");
        Check(ours.Where(squad => squad.IsActive).All(squad => squad.CastsAlone), "captains who take over use what champions can do");
        await Choose("Automatic");
        Check(ours.Where(squad => squad.IsActive).All(squad => squad.CastsAlone == (squad.Abilities.Count + squad.Spells.Count == 0)) && !Settings.ChampionsActAlone, "and then the champions wait for the player again");
        await Press(Key.A);
        await Press(Key.C);
        Check(Settings.ChampionsActAlone, "the switch is remembered for the next battle");
        Settings.BattleSpeed = Settings.FastestSpeed;
        await Choose("Automatic");
        await RunUntil(view, () => view.Battle.IsOver);
        await WaitUntil(() => main.CurrentBattle is null);
        await Choose("Continue");

        void Add(List<Squad> squads, int level, params string[] units) =>
            squads.AddRange(units.Select(unit => Squad.Fresh(session.Content, state.TakeId(), unit, level)));
    }

    /// <summary>The explanation of a champion names all abilities, and all of it can be read, also with the largest text.</summary>
    private async Task ReadWhatChampionsCanDo(string pictures)
    {
        GameSession session = NewGame("Order");
        List<Squad> army = session.HumanArmies.Single().Squads;
        Arrange(session, () => army.AddRange(((string[])["base:rogue", "base:mage"]).Select(unit => Squad.Fresh(session.Content, session.Truth.State.TakeId(), unit, level: 1))));
        main.StartSession(session);
        await NextFrames();
        foreach ((int number, Squad squad) in army.Index().Where(one => session.Content.Units[one.Item.Unit].Role == UnitRole.Champion))
        {
            UnitDef unit = session.Content.Units[squad.Unit];
            SquadCard card = main.Squads.ElementAt(number);
            await RestMouseOn(card);
            Check(session.Content.AbilitiesOf(unit) is { Count: > 0 } all && all.All(ability => card.TooltipText.Contains(ability.Name)), $"the card of a {unit.Name} names every ability, not \"{card.TooltipText}\"");
            CheckAllOfItIsSeen(unit.Name);
            await Photograph($"{pictures}abilities-of-{unit.Id.Split(':')[1]}");
        }

        await MoveMouse(main.GetViewport().GetVisibleRect().GetCenter(), by: Vector2.One, held: 0);
    }

    /// <summary>While the mouse rests on the button the field shows how far it reaches, and whom it would help now.</summary>
    /// <returns>Those whom it would help.</returns>
    private async Task<BattleSquad[]> SeeWhomItHelps(BattleView view, BattleSquad leader, string picture)
    {
        ActionButton button = SkillNamed(StandTogether);
        BattleSquad[] reached = [.. view.Battle.ReachedBy(leader, AbilityOf(leader, StandTogether))];
        await RestMouseOn(button);
        Check(reached.Length > 1 && Array.TrueForAll(reached, squad => view.LightOn(squad) is not null), $"everybody whom it would help lights up, and those are {reached.Length}");
        Check(button.TooltipText.Contains($"Now it would help {EffectText.Rooms(reached.Length)}."), $"the explanation says how many it would help, not \"{button.TooltipText}\"");
        CheckAllOfItIsSeen(StandTogether);
        Check(ActionBar.HasRoomForName(button) && ActionBar.HasRoomForName(SkillNamed(HeavyBlows)), $"the buttons have room for the whole names, and one of them is {button.Size.X} wide");
        await Photograph(picture);
        return reached;
    }

    private async Task UseWithAClick(BattleView view, BattleSquad leader, BattleSquad[] reached)
    {
        ActionButton button = SkillNamed(StandTogether);
        SquadOrder order = leader.Order;
        await Click(button.GetGlobalRect().GetCenter());
        await NextFrames();
        Check(reached.All(squad => squad.Voices.Any(voice => voice.Ability.Name == StandTogether)) && leader.Order == order, "a click on the button is enough, and the champion keeps the order");
        Check(button is { Disabled: true, IsOn: true } && button.TooltipText.Contains("It is used up."), $"it is there once in a battle, and the button says so, not \"{button.TooltipText}\"");
        await MoveMouse(EmptiestSpot(view), Vector2.One, 0);
    }

    /// <summary>The player sees who of their own side hides, and for how long. Of an enemy nothing is left but the card, which says so.</summary>
    private async Task HideOnBothSides(BattleView view, BattleSquad rogue, BattleSquad hider, string pictures)
    {
        await SelectByCard(view, rogue);
        await RestMouseOn(SkillNamed(Hiding));
        CheckAllOfItIsSeen(Hiding);
        await Photograph($"{pictures}hide-explained");
        await MoveMouse(EmptiestSpot(view), Vector2.One, 0);
        await PressDigitOf(rogue, Hiding);
        Check(rogue.IsHidden && view.IsInSight(rogue) && view.BannerOf(rogue) is not null, "a digit is enough, and the player still sees who of their own side hides");
        Check(view.Battle.Give(new AbilityCall(hider.Side, hider.Index, NumberOf(hider, Hiding))), "a rival can hide too");
        await Press(Key.Space);
        await WaitUntil(() => view.Notice == $"A {hider.Unit.Name} of the enemy has hidden.");
        Check(view.Effects.Tellings.Any(telling => telling.Text == Hiding && telling.Squad == rogue) && !view.Effects.Tellings.Any(telling => telling.Squad == hider), "it says above the own champion what they have done, and nothing where an enemy went into hiding");
        await Photograph($"{pictures}abilities-used");

        int tick = view.Battle.Tick;
        await RunUntil(view, () => view.Battle.Tick > tick + Battle.TicksPerSecond);
        Check(hider.IsHidden && !view.IsInSight(hider) && view.BannerOf(hider) is null, "nothing on the field shows where an enemy is who hides");
        Control card = main.Cards.Theirs.CardOf(hider);
        await RestMouseOn(card);
        Check(card.TooltipText.EndsWith("Hidden. Nobody sees where they are.", StringComparison.Ordinal) && view.Pointed is null && view.LightOn(hider) is null, $"their card says that they hide and points at nobody, not \"{card.TooltipText}\"");
        CheckAllOfItIsSeen("the card of a hidden enemy");
        await Photograph($"{pictures}enemy-hidden");
        SquadOrder order = rogue.Order;
        await Click(card.GetGlobalRect().GetCenter(), MouseButton.Right);
        Check(rogue.Order == order, "nobody can be sent against somebody whom nobody sees");
        await MoveMouse(EmptiestSpot(view), Vector2.One, 0);
    }

    /// <summary>What helps those around a champion by itself is said by their cards. Some of it is there from the beginning, some only while the champion fights.</summary>
    private async Task FightAsAnExample(BattleView view, BattleSquad leader, BattleSquad[] ours, string pictures)
    {
        await SeeHelp("Ward", "less damage from shots and spells");
        await Press(Key.A);
        BattleSquad target = view.Battle.Squads.Where(squad => squad.Side != view.Side && squad.IsActive && view.IsInSight(squad)).MinBy(squad => squad.Centre.SquaredDistanceTo(leader.Centre))!;
        await Click(view.BannerOf(target)!.Value.Cloth.GetCenter(), MouseButton.Right);
        await RunUntil(view, () => view.Battle.IsOver || (leader.Figures[0].Victim >= 0 && view.Battle.HurdleFor(leader, NumberOf(leader, HeavyBlows)) == AbilityHurdle.None));
        await SelectByCard(view, leader);
        await PressDigitOf(leader, HeavyBlows);
        Check(leader.Voices.Any(voice => voice.Ability.Name == HeavyBlows) && SkillNamed(HeavyBlows).IsOn, "blows are heavy at once");
        int tick = view.Battle.Tick;
        await RunUntil(view, () => view.Battle.IsOver || view.Battle.Tick > tick + Battle.TicksPerSecond);
        await Photograph($"{pictures}heavy-blows");
        await SeeHelp("Leads From the Front", "damage");

        async Task SeeHelp(string name, string words)
        {
            await RunUntil(view, () => view.Battle.IsOver || FindHelped() is not null);
            BattleSquad helped = FindHelped() ?? throw new InvalidOperationException($"Expected that {name} helps somebody.");
            Control card = main.Cards.Ours.CardOf(helped);
            await RestMouseOn(card);
            Check(card.TooltipText.Split('\n').Any(line => line.StartsWith($"{name}: ", StringComparison.Ordinal) && line.Contains(words)), $"the card says what helps them now, not \"{card.TooltipText}\"");
            CheckAllOfItIsSeen(name);
            await Photograph($"{pictures}{name.ToLowerInvariant().Replace(' ', '-')}");
            await MoveMouse(EmptiestSpot(view), Vector2.One, 0);

            BattleSquad? FindHelped() => Array.Find(ours, squad => squad.IsActive && squad.Abilities.Count + squad.Spells.Count == 0 && squad.Auras.Any(aura => aura.Ability.Name == name));
        }
    }

    /// <summary>Champions who cast in an older saved game have no mana any more, and the player is told once why.</summary>
    private async Task OpenAGameFromBefore()
    {
        GameSession before = NewGame("Order");
        main.StartSession(before);
        await NextFrames();
        Squad leader = before.HumanArmies.Single().Squads[0];
        Arrange(before, () => leader.Mana = 90);
        await Press(Key.F5);
        await Press(Key.F9);
        await NextFrames();
        string name = before.Content.Units[leader.Unit].Name;
        Check(WordsInDialog().Contains($"No {name} of yours casts spells any more. They have abilities instead, and their cards say which."), $"the player reads why the mana is gone, not \"{string.Join("\", \"", WordsInDialog())}\"");
        Check(main.Session != before && main.Session!.HumanArmies.Single().Squads[0].Mana == 0, "and it is gone");
        await Photograph("no-mana-any-more");
        await Choose("Continue");
        string[] speaking = [.. Find<Control>(main).Where(control => control.IsVisibleInTree()).Select(control => control.TooltipText).Where(text => text.Contains("mana", StringComparison.OrdinalIgnoreCase)).Distinct()];
        Check(speaking.Length == 0, $"nothing speaks of mana to a player who has nobody who casts, not \"{string.Join("\", \"", speaking)}\"");
        await SaveAndLoad();
        Check(!main.Dialog.Visible, "the next time nobody says it again");
    }

    private async Task SelectByCard(BattleView view, BattleSquad squad)
    {
        await Click(main.Cards.Ours.CardOf(squad).GetGlobalRect().GetCenter());
        await NextFrames();
        Check(view.Champion == squad && view.SelectedSquads.SequenceEqual([squad.Index]), $"a click on the card of a {squad.Unit.Name} shows what they can do");
    }

    /// <summary>The digits count through the abilities and then through the spells.</summary>
    private Task PressDigitOf(BattleSquad champion, string ability)
    {
        int number = NumberOf(champion, ability);
        Check(SkillNamed(ability).TooltipText.StartsWith($"({number + 1}) {ability}\n", StringComparison.Ordinal), $"the button of {ability} names its digit, not \"{SkillNamed(ability).TooltipText}\"");
        return Press(Key.Key1 + number);
    }

    private ActionButton SkillNamed(string ability) => ActionNamed(ability) ?? throw new InvalidOperationException($"Expected a button for {ability}.");

    private static int NumberOf(BattleSquad champion, string ability) => champion.Abilities.Index().First(one => one.Item.Name == ability).Index;

    private static AbilityDef AbilityOf(BattleSquad champion, string ability) => champion.Abilities[NumberOf(champion, ability)];

    private void CheckAllOfItIsSeen(string about)
    {
        (Rect2 explanation, Rect2 screen) = (OpenExplanation(), main.GetViewport().GetVisibleRect());
        Check(screen.Encloses(explanation), $"all that is said about {about} can be read, but it is at {explanation} on {screen}");
    }
}
