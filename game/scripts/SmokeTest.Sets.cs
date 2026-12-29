using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

internal sealed partial class SmokeTest
{
    /// <summary>
    /// An army finds weapons and armour for a whole squad. Somebody takes them by themselves, one click gives them to others, and
    /// another one gives them back. When the turn has ended they wear them, and everybody can see it.
    /// </summary>
    /// <param name="pictures">What the names of the pictures begin with.</param>
    private async Task FindASet(string pictures)
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        Army army = session.HumanArmies.Single();
        PlaceDef den = session.Content.Places.Values.Where(place => place is { Kind: PlaceKind.Lair, Tier: 1 }).MinBy(place => place.Id, StringComparer.Ordinal)!;
        PlaceDef keep = session.Content.Places.Values.Where(place => place is { Kind: PlaceKind.Lair, Tier: 4 }).MinBy(place => place.Id, StringComparer.Ordinal)!;
        Site lair = session.Truth.State.Sites.First(site => session.View.PlaceOf(site) is { Kind: PlaceKind.Lair, Tier: 1 });
        Arrange(session, () => army.Squads.RemoveRange(1, army.Squads.Count - 1));
        await FindWhatIsIn(session, lair, den, ["base:archer", "base:light-infantry", "base:heavy-infantry", "base:heavy-cavalry"], isEnchanted: false, pictures + "set-found");
        SetPicker picker = PickerInDialog();
        NewSet set = session.View.NewSetsOf(session.HumanPlayer).Single();
        string taker = NameOf(set);
        Check(CardsIn(picker).Length > 1 && CardsIn(picker).Count(card => card.ButtonPressed) == 1 && CardsIn(picker).All(card => !card.Disabled), "one of the squads that could take them is lit");
        Check(WordsIn(picker).Any(words => words.StartsWith($"{taker}, from the end of this turn: ", StringComparison.Ordinal) && words.Contains("+15% damage of blows", StringComparison.Ordinal)),
            $"and the window says what it gets, not \"{string.Join(" | ", WordsIn(picker))}\"");

        // Whoever has no choice between shields and both hands does not say what they carry now, but that it is nothing special.
        Check(HintOf("base:archer").Contains("\nNow: plain weapons and armour\nWith these: +10 armour, +15% damage of blows, +10% range, +8% hit, +15% damage of shots, +25% shots", StringComparison.Ordinal) && HintOf("base:heavy-infantry").Contains("\nNow: swords and shields (", StringComparison.Ordinal),
            $"the cards say what the squads have now, not \"{string.Join(" | ", CardsIn(picker).Select(card => card.TooltipText))}\"");

        // One click, and somebody else has them.
        await Click(CenterOf(CardsIn(picker).First(card => !card.ButtonPressed)));
        NewSet given = session.View.NewSetsOf(session.HumanPlayer).Single();
        Check(given.Squad != set.Squad && main.Dialog.Visible && WordsIn(picker).Any(words => words.StartsWith($"{NameOf(given)}, from ", StringComparison.Ordinal)), "a click on another card gives them to that squad");
        await Photograph(pictures + "set-given");
        await Choose("Continue");
        TurnRow row = RowOfSet();
        Check(row.Text == $"New weapons +1: {NameOf(given)}", $"the list says who puts them on, not \"{row.Text}\"");
        await Photograph(pictures + "set-news");

        row.Pressed!();
        await NextFrames();
        await Photograph(pictures + "set-window");
        await Click(CenterOf(CardsIn(PickerInDialog()).Single(card => card.TooltipText.StartsWith($"{WithKind(session.View.FindSquad(set.Squad)!)}, ", StringComparison.Ordinal))));
        Check(session.View.NewSetsOf(session.HumanPlayer).Single() == set, "the same window gives them back");
        await Press(Key.Escape);
        Check(!main.Dialog.Visible && RowOfSet().Text == $"New weapons +1: {taker}", "and the list follows");
        await RestAndEndTurn(session);
        Check(session.View.NewSetsOf(session.HumanPlayer).Count == 0 && session.View.FindSquad(set.Squad)!.Kit?.Craft == 1, "they put them on when the turn ends");

        // The best of all, for somebody who has none yet, and it is enchanted. If they fit those best who have the
        // others already, the player gives them away.
        await FindWhatIsIn(session, lair, keep, [], isEnchanted: true, pictures + "set-of-masters");
        Check(WordsIn(PickerInDialog()).Any(words => words.Contains(", +36% damage of Order, -45% harm from spells", StringComparison.Ordinal)), $"the window says what the magic does, not \"{string.Join(" | ", WordsIn(PickerInDialog()))}\"");

        // Whoever wears the first one keeps it, so that one can see both.
        if (session.View.NewSetsOf(session.HumanPlayer).Single().Squad == set.Squad)
        {
            await Click(CenterOf(CardsIn(PickerInDialog()).First(card => !card.ButtonPressed)));
        }

        await Choose("Continue");

        // Its name is the longest that a set can have, and the window has to show all of it.
        RowOfSet().Pressed!();
        await NextFrames();
        await Photograph(pictures + "set-window-enchanted");
        CheckAllOfItShows();
        await Press(Key.Escape);
        await RestAndEndTurn(session);
        await ClickOn(army.Position);
        await NextFrames();
        Check(army.Squads.Exists(squad => squad.Kit is { Craft: 3, Blessing: 3 }), "the best ones are +3");
        SquadCard[] cards = [.. main.Squads.Where(card => card.Visible)];
        Check(cards.Any(card => card.TooltipText.Contains(", masterly made +3, enchanted +3 (", StringComparison.Ordinal)) && cards.Any(card => card.TooltipText.Contains(", well made +1 (", StringComparison.Ordinal)),
            $"the cards of the army say what everybody wears, not \"{string.Join(" | ", cards.Select(card => card.TooltipText))}\"");
        await Photograph(pictures + "set-worn");
        Check(session.View.State.Players[session.HumanPlayer].Chronicle.Entries.Count(entry => ChronicleText.Tell(session, entry).StartsWith("You found weapons and armour for a whole squad at ", StringComparison.Ordinal)) == 2,
            "the journal remembers both");

        // One sees it in battle, and it counts there.
        Arrange(session, () =>
        {
            (lair.Place, lair.Name, lair.Owner, lair.EmptyUntil) = (den.Id, den.Name, Player.Nobody, null);

            // Not everybody has room in a den, and whoever stands at the end of the army would have to wait.
            Squad[] line = [.. army.Squads.OrderByDescending(squad => squad.Kit?.Craft ?? 0)];
            army.Squads.Clear();
            army.Squads.AddRange(line);
        });
        await MeetTheGuards(session, lair, hasSet: false);
        await Choose("Fight");
        BattleView view = main.CurrentBattle!;
        Squad best = army.Squads.First(squad => squad.Kit?.Craft == 3);
        UnitDef unit = session.Content.Units[best.Unit];
        BattleSquad fighting = view.Battle.Squads.Single(squad => squad.SquadId == best.Id);
        int usual = SquadChange.Sum(session.Content.KitChangesOf(unit, session.FactionOf(session.HumanPlayer), best.Kit! with { Craft = 0 })).Armour;
        Check(fighting.MagicAgainst(view.Battle.Squads.First(squad => squad.Side != fighting.Side), shoots: false) == 3600, "their weapons do damage of Order");
        Check(view.Known[best.Id].Kit == best.Kit && fighting.Armour >= Math.Min(Combat.MostArmour, unit.Armour + usual + (3 * session.Content.Rules.Equipment.EveryStep!.Armour)), $"{unit.Name} have the armour that they wear, not only {fighting.Armour}");
        await Photograph(pictures + "set-battle");

        string NameOf(NewSet set) => TitleOf(session.View.FindSquad(set.Squad)!);

        string HintOf(string unit) => CardsIn(picker).Single(card => card.TooltipText.StartsWith($"{WithKind(unit)}, ", StringComparison.Ordinal)).TooltipText;

        TurnRow RowOfSet() => main.TurnList.Rows.Single(row => row.Text.StartsWith("New weapons ", StringComparison.Ordinal));
    }

    /// <summary>Wins at a lair of this kind that guards a set. The window after the battle stays open.</summary>
    /// <param name="more">Squads that join the army before it.</param>
    /// <param name="isEnchanted">Whether the set is an enchanted one.</param>
    private async Task FindWhatIsIn(GameSession session, Site lair, PlaceDef place, string[] more, bool isEnchanted, string picture)
    {
        Army army = session.HumanArmies.Single();
        Arrange(session, () =>
        {
            army.Squads.AddRange(more.Select(unit => Squad.Fresh(session.Content, session.Truth.State.TakeId(), unit, level: 5)));
            (lair.Place, lair.Name, lair.Owner, lair.EmptyUntil) = (place.Id, place.Name, Player.Nobody, null);
        });
        await MeetTheGuards(session, lair, hasSet: true, isEnchanted);
        Kit set = session.Truth.SetOf(lair)!;
        int fighters = CardsInDialog();
        Check(!WordsInDialog().Any(text => text.Contains("weapons and armour", StringComparison.OrdinalIgnoreCase)), $"nobody knows of it before the battle, not \"{string.Join(" | ", WordsInDialog())}\"");
        await Choose("Automatic");
        Check(SaidInDialog("You find weapons and armour for a whole squad.") && WordsIn(PickerInDialog()).Contains(SetPicker.TitleFor(set)), $"the window after the battle says what the army has found, not \"{string.Join(" | ", WordsInDialog())}\"");
        Check(CardsInDialog() == fighters + CardsIn(PickerInDialog()).Length, "and shows who can take it");
        await Photograph(picture);
    }

    /// <summary>A rested army of the player attacks two wolves, who have something for a squad or have nothing.</summary>
    private async Task MeetTheGuards(GameSession session, Site lair, bool hasSet, bool isEnchanted = false)
    {
        CampaignState state = session.Truth.State;
        Army army = session.HumanArmies.Single();
        Arrange(session, () =>
        {
            foreach ((Squad tired, int number) in army.Squads.Select((squad, number) => (squad, number)).ToArray())
            {
                army.Squads[number] = Squad.Fresh(session.Content, tired.Id, tired.Unit, level: 5);
                army.Squads[number].Kit = tired.Kit;
            }

            army.Position = StepsFrom(session.Truth, lair.Position).First();
            state.Artifacts.Clear();
            do
            {
                lair.Guards.Clear();
                lair.Guards.Add(Squad.Fresh(session.Content, state.TakeId(), "base:wolf", level: 1));
                lair.Guards.Add(Squad.Fresh(session.Content, state.TakeId(), "base:wolf", level: 1));
            }
            while (session.Truth.SetOf(lair) is null == hasSet || session.Truth.SetOf(lair) is { Blessing: > 0 } != isEnchanted || session.Truth.CaptiveOf(lair) is not null);
        });
        await ClickOn(lair.Position, with: MouseButton.Right);
        await ClickOn(lair.Position, above: -32, MouseButton.Right);
        await WaitUntil(() => main.Dialog.Visible);
    }

    /// <summary>Nobody attacks the army meanwhile, and nobody goes hungry.</summary>
    private async Task RestAndEndTurn(GameSession session)
    {
        Arrange(session, () =>
        {
            Player player = session.Truth.State.Players[session.HumanPlayer];
            GiveGold(session, 5000);
            foreach (Army wild in session.Truth.State.Armies.Where(army => army.Owner == Player.Nobody).ToArray())
            {
                session.Truth.State.Armies.Remove(wild);
            }
        });
        int turn = session.Truth.State.Turn;
        while (session.Truth.State.Turn == turn)
        {
            await EndTurn();
            if (main.Dialog.Visible)
            {
                await Choose("Continue");
            }
        }
    }

    /// <summary>What +0, +1, +2 and +3 look like, with shields, with both hands and for whoever shoots.</summary>
    private async Task LookAtBetterWeapons()
    {
        GameContent content = GameSession.LoadContent();
        (UnitDef heavy, FactionDef order) = (content.Units["base:heavy-infantry"], content.Factions["base:order"]);
        foreach ((Kit kit, string expected) in ((Kit, string)[])
        [
            (new Kit(1, WeaponShape.Sword, Grip.Shield), "+10 armour, +15% damage of blows"),
            (new Kit(1, WeaponShape.Axe, Grip.Shield), "axes and shields, +10 armour, +15% damage of blows"),
            (new Kit(2, WeaponShape.Axe, Grip.BothHands), "great axes for both hands, +45% damage of blows"),
            (new Kit(1, WeaponShape.Sword, Grip.Shield, Blessing: 2), "+10 armour, +15% damage of blows, +24% damage of Order, -30% harm from spells"),
            (new Kit(1, WeaponShape.Sword, Grip.Shield, Armour: 0), "+15% damage of blows"),
            (new Kit(0, WeaponShape.Sword, Grip.Shield, Armour: 3), "+30 armour"),
            (new Kit(0, WeaponShape.Sword, Grip.Shield, Blessing: 1), "+12% damage of Order, -15% harm from spells"),
            (new Kit(0, WeaponShape.Sword, Grip.Shield, Blessing: 2, EnchantedArmour: 0, EnchantedBow: 3), "+24% damage of Order"),
        ])
        {
            string words = KitText.Compare(content, heavy, order, before: null, kit);
            Check(words == expected, $"one reads what changes, \"{expected}\" and not \"{words}\"");
        }

        // How well each kind is made shows as soon as they differ, and nobody hears of a bow who has none.
        UnitDef archer = content.Units["base:archer"];
        foreach ((UnitDef unit, Kit kit, string expected) in ((UnitDef, Kit, string)[])
        [
            (heavy, new Kit(2), ", finely made +2"),
            (heavy, new Kit(2, Bow: 0, Arrows: 0), ", finely made +2"),
            (heavy, new Kit(2, Armour: 1), ", weapons +2, armour +1"),
            (archer, new Kit(0, Bow: 1, Arrows: 3, Blessing: 1), ", aim +1, shots +3, enchanted +1"),
            (archer, new Kit(0, Blessing: 2), ", enchanted +2"),
            (archer, new Kit(1, Blessing: 2, EnchantedArmour: 1, EnchantedBow: 0), ", well made +1, enchanted weapons +2, armour +1 and shots +2"),
            (heavy, new Kit(0, EnchantedArmour: 1, EnchantedBow: 2), ", enchanted armour +1"),
        ])
        {
            string made = KitText.HowMade(unit, kit);
            Check(made == expected, $"one reads how things are made, \"{expected}\" and not \"{made}\"");
        }

        // Whoever shoots can get more out of an enchanted bow than out of the sword at their side.
        foreach ((Kit kit, string expected) in ((Kit, string)[])
        [
            (new Kit(0, Blessing: 1), "+12% damage of Order, -15% harm from spells"),
            (new Kit(0, EnchantedBow: 2, EnchantedArrows: 1), "+18% damage of Order with shots"),
            (new Kit(0, Blessing: 1, EnchantedArmour: 0, EnchantedArrows: 0), "+12% damage of Order with blows, +6% damage of Order with shots"),
        ])
        {
            string words = EnchantText.Describe(content, order, archer, kit);
            Check(words == expected, $"one reads what is in blows and what in shots, \"{expected}\" and not \"{words}\"");
        }

        (Color gold, Color red) = (new Color("e3c35b"), new Color("c8503c"));
        LookDef[] looks =
        [
            .. ForBlows.Where(weapon => weapon.HasFamily()).SelectMany((weapon, number) => (LookDef[])
                [new LookDef(Weapon: weapon, Shield: (ShieldShape)(1 + (number % 3)), Helmet: true), new LookDef(Weapon: weapon, Great: true, Helmet: true)]),
            new LookDef(Weapon: WeaponShape.Dagger, Shot: WeaponShape.Bow),
            new LookDef(Weapon: WeaponShape.Dagger, Shot: WeaponShape.Crossbow, Helmet: true),
            new LookDef(Weapon: WeaponShape.Lance, Mount: BodyShape.Horse, Helmet: true),
        ];

        // Whatever is enchanted shines in the colour of an element. All eight of them come up.
        string[] elements = [.. content.Elements.Values.Select(element => element.Color)];
        CanvasLayer above = new() { Layer = 100 };
        above.AddChild(new FigureSheet(
            [
                .. Enumerable.Range(0, 4).Select(craft => new FigureSheet.Row(
                    craft == 0 ? "As usual" : $"{KitText.Made(craft)}, +{craft}",
                    [.. looks.Select(look => (look with { Craft = craft }, new FigurePose { Facing = 0.7f, Shoots = look.Shot != WeaponShape.None }, look.Great ? red : gold))])),
                new FigureSheet.Row(
                    "Enchanted",
                    [.. looks.Select((look, number) => (look with { Blessing = 1, Glow = elements[number % elements.Length] }, new FigurePose { Facing = 0.7f, Shoots = look.Shot != WeaponShape.None }, look.Great ? red : gold))]),
            ],
            1.5f));
        main.AddChild(above);
        await Photograph("figures-better");
        above.QueueFree();
    }

    private SetPicker PickerInDialog() => main.Dialog.FindChildren("*", nameof(PanelContainer), recursive: true, owned: false).OfType<SetPicker>().Single();

    private static SquadCard[] CardsIn(Node part) => [.. part.FindChildren("*", nameof(Button), recursive: true, owned: false).OfType<SquadCard>()];

    private static string[] WordsIn(Node part) => [.. part.FindChildren("*", nameof(Label), recursive: true, owned: false).OfType<Label>().Select(label => label.Text)];

    private static Vector2 CenterOf(Control control) => control.GetGlobalRect().GetCenter();
}
