using Covenant.Content;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>What the player sees of a castle whose lord lives in peace, until that lord joins them.</summary>
internal sealed partial class SmokeTest
{
    /// <summary>
    /// The panel, the note at the mouse and the list at the left say what the lord wants. Nobody can attack the castle. When the last thing is done,
    /// the lord joins the player, who reads of it.
    /// </summary>
    /// <param name="pictures">What the names of the pictures begin with.</param>
    private async Task WinALordOver(string pictures)
    {
        GameContent content = NewGame("Order").Content;
        FactionDef[] factions = [.. content.ReadyMadeFactions().Take(2)];
        MapFile map = MapEditor.Blank("Castle", 48) with
        {
            Starts = [new MapStart(factions[0], 8, 8, content.StartingArmyOf(factions[0])), new MapStart(factions[1], 32, 32, content.StartingArmyOf(factions[1]))],
            Sites =
            [
                new MapSite("home", "base:capital", "Capital", 8, 8, 0, []), new MapSite("other", "base:capital", "Capital", 32, 32, 0, []),
                new MapSite("castle", "base:castle", "Castle", 15, 8, 0, []), new MapSite("lair", "base:bandit-camp", "Bandit camp", 19, 8, 0, [new SquadSpec("base:goblin")]),
                new MapSite("village", "base:village", "Village", 15, 13, 0, []),
            ],
        };
        GameSession session = GameSession.OnMap(content, map, start: 0, seed: 1, content.Rules.Difficulties.First(level => level.IsFair));
        main.StartSession(session);
        await WaitUntil(() => main.IsPlayersTurn);
        Campaign campaign = session.Truth;
        Site Find(string id) => campaign.State.Sites.Single(site => site.Id == id);
        (Site castle, Site lair, Site village) = (Find("castle"), Find("lair"), Find("village"));
        Army army = session.HumanArmies.Single();
        const string Goal = "Win a lord over: Castle";

        await ClickOn(castle.Position);
        Check(main.Place?.Id == castle.Id && main.PlacePanel.Words.Contains("0 of 2 done.\nStill to do: beat those in Bandit camp, and take Village.", StringComparison.Ordinal),
            $"the panel says what the lord wants, not \"{main.PlacePanel.Words}\"");
        Check(main.GetViewport().GetVisibleRect().Encloses(main.PlacePanel.GetGlobalRect()), "all that the panel says of the castle is on the screen");
        await MoveMouse(main.World.PlaceOnScreen(castle.Position, above: 28), by: Vector2.One, held: 0);
        await WaitUntil(() => main.World.HoverNote is not null);
        Check(main.World.HoverNote is { Title: "Its lord lives in peace", Detail: "0 of 2 done." }, $"the note at the mouse says it in short, not \"{main.World.HoverNote}\"");
        Check(main.World.DangerAt(castle.Position) == Danger.None, "nobody has to fear a lord who lives in peace");
        await Photograph($"{pictures}castle-at-peace");
        Check(RowOf(Goal) is { Kind: TurnRowKind.Goal } row && row.Hint.Contains("Still to do: beat those in Bandit camp, and take Village.", StringComparison.Ordinal), $"the list names the lord, not only {RowsInTheList()}");

        // An army that goes there stops beside it.
        await ClickOnArmy(army.Position);
        await ClickOn(castle.Position, above: 10, MouseButton.Right);
        Check(main.World.Plan is { EndsAtGate: true } && main.Message.EndsWith("Its lord lives in peace, so your army stops beside it.", StringComparison.Ordinal), $"an army can only visit the lord, not \"{main.Message}\"");

        // One of two things is done, and the lord has something for the player.
        Arrange(session, () =>
        {
            campaign.State.Players[session.HumanPlayer].Cleared.Add(lair.Id);
            campaign.State.Players[session.HumanPlayer].Debts.Add(new Debt(lair.Id, campaign.State.Turn));
            lair.Guards.Clear();
            army.Position = campaign.Map.Grid.Offset(castle.Position, new GridPoint(-3, 0));
        });
        await ClickOn(castle.Position);
        Check(main.PlacePanel.Words.Contains("Its lord has a reward for you, because you have beaten those in Bandit camp.", StringComparison.Ordinal), $"the panel says that a reward waits, not \"{main.PlacePanel.Words}\"");
        Check(RowOf("A reward waits: Castle") is not null, $"so does the list, not only {RowsInTheList()}");
        await Photograph($"{pictures}castle-owes-a-reward");
        await ClickOnArmy(army.Position);
        await ClickOn(castle.Position, above: 10, MouseButton.Right);
        await ClickOn(castle.Position, above: 10, MouseButton.Right);
        await WaitUntil(() => main.Dialog.Visible);
        Check(WordsInDialog().Any(text => text.Contains("For beating those in Bandit camp you get ", StringComparison.Ordinal)) && campaign.IsAtPeace(castle), $"the lord thanks the army, not \"{string.Join(" | ", WordsInDialog())}\"");
        await Photograph($"{pictures}castle-reward");
        await Choose("Continue");
        Check(RowOf("A reward waits: Castle") is null, "nobody gets the same reward twice");

        // The army stands beside the village that is left.
        Arrange(session, () => army.Position = StepsFrom(campaign, village.Position).First());
        await ClickOn(village.Position);
        Check(RowOf(Goal)!.Hint.Contains("1 of 2 done.\nStill to do: take Village.", StringComparison.Ordinal), $"what is done is not to do any more: \"{RowOf(Goal)!.Hint}\"");
        await ClickOnArmy(army.Position);
        await SendTo(village.Position);
        await WaitUntil(() => castle.Owner == session.HumanPlayer && main.Dialog.Visible);
        Check(main.Message.Contains("The land around Castle is safe. Its lord joins you with everybody who defends it.", StringComparison.Ordinal), $"the top line says who joins, not \"{main.Message}\"");
        Check(ButtonsNamed("Keep").Any() && main.FindChildren("*", nameof(Button), recursive: true, owned: false).OfType<Button>().Any(button => button.Text.StartsWith("Raze", StringComparison.Ordinal)),
            "whoever takes a village can keep it or raze it");
        await Photograph($"{pictures}village-taken");
        await Choose("Keep");
        Check(village.Ruins == 0, "whoever keeps a village leaves it as it is");
        Check(RowOf(Goal) is null, "nothing is left to do for this lord");
        await ClickOn(castle.Position);
        Check(main.PlacePanel.Cards.Count() == castle.Defenders().Count && castle.Home.Count > 0 && !main.PlacePanel.Words.Contains("lives in peace", StringComparison.Ordinal), $"the panel shows who defends it for the player, not \"{main.PlacePanel.Words}\"");
        await Photograph($"{pictures}castle-joined");
        await ImproveACastle(session, castle, pictures);
        await LetThemRide(session, castle, pictures);
        await SufferARaid(session, castle, village, pictures);
    }

    /// <summary>The panel of a castle has a button that says what a larger one brings, and then how long it takes. Nobody has to go on with it.</summary>
    private async Task ImproveACastle(GameSession session, Site castle, string pictures)
    {
        Campaign campaign = session.Truth;
        GrowthDef growth = campaign.GrowthOf(castle)!;
        PlaceDef larger = session.Content.Places[growth.Into];
        Arrange(session, () => campaign.GiveGold(session.HumanPlayer, growth.Price + 100));
        await ClickOn(castle.Position);
        await Choose("Improve");
        Check(WordsInDialog().Any(text => text.Contains($"{larger.Home!.Count} squads defend it, not {session.Content.Places[castle.Place].Home!.Count}.", StringComparison.Ordinal)), $"the game says what it brings, not \"{string.Join(" | ", WordsInDialog())}\"");
        await Photograph($"{pictures}castle-improve");
        await Choose($"Improve: {EffectText.Gold(growth.Price)} gold");
        string left = $"Improving: {growth.Turns} turns left";
        Check(castle.UnderWay.Count == 1 && ButtonsNamed(left).Any() && campaign.State.Players[session.HumanPlayer].Gold == 100, $"the castle is being improved, and the button says how long it takes: \"{main.Message}\"");
        await Photograph($"{pictures}castle-improving");
        await Choose(left);
        await Choose("Call it off");
        Check(castle.UnderWay.Count == 0 && campaign.State.Players[session.HumanPlayer].Gold == growth.Price + 100, "whoever calls it off at once gets everything back");
    }

    /// <summary>
    /// When an enemy comes into the land of the castle, its riders see to that while the others have their turn, and the player reads of it. The map says
    /// who they are, and nobody can order them.
    /// </summary>
    private async Task LetThemRide(GameSession session, Site castle, string pictures)
    {
        Campaign campaign = session.Truth;
        int all = castle.Riders.Count;
        Check(all > 0 && main.PlacePanel.Words.Contains($"{EffectText.Rooms(all)} of riders protect the land around it by themselves.", StringComparison.Ordinal), $"the panel says who rides out, not \"{main.PlacePanel.Words}\"");
        Army band = new()
        {
            Id = campaign.State.TakeId(), Owner = Player.Nobody, Position = campaign.Map.Grid.Offset(castle.Position, new GridPoint(0, -5)),
            Squads = [Squad.Fresh(session.Content, campaign.State.TakeId(), "base:goblin", level: 1)],
        };
        Arrange(session, () => campaign.State.Armies.Add(band));
        await EndTurn();
        Check(campaign.FindArmy(band.Id) is null && main.TurnList.Rows.Any(row => row.Detail.StartsWith("Riders from your castle", StringComparison.Ordinal)), $"the riders have beaten the enemy, and the list says so: {RowsInTheList()}");
        await Photograph($"{pictures}castle-riders-won");

        // They may be home again already.
        Army riders = campaign.RidersOutside(castle) ?? new Army { Id = campaign.State.TakeId(), Owner = castle.Owner, Position = castle.Position, Castle = castle.Id, Squads = [.. castle.Riders] };
        Arrange(session, () =>
        {
            castle.Riders.Clear();
            campaign.State.Armies.Remove(riders);
            riders.Position = campaign.Map.Grid.Offset(castle.Position, new GridPoint(0, -3));
            campaign.State.Armies.Add(riders);
        });
        await ClickOnArmy(riders.Position);
        Check(main.Message.StartsWith("Riders from Castle.", StringComparison.Ordinal) && main.World.Selected?.Id != riders.Id, $"a click says who they are, and does not select them: \"{main.Message}\"");
        await MoveMouse(main.World.ArmyOnScreen(riders.Position), by: Vector2.One, held: 0);
        await WaitUntil(() => main.World.HoverNote is not null);
        Check(main.World.HoverNote is { Title: "Your riders" }, $"so does the note at the mouse, not \"{main.World.HoverNote}\"");
        await Photograph($"{pictures}castle-riders");
        await ClickOnArmy(session.HumanArmies.Single().Position);
        await ClickOnArmy(riders.Position, MouseButton.Right);
        Check(main.World.Plan is null && main.Message.StartsWith("These riders protect the land", StringComparison.Ordinal), $"nobody can join them, not \"{main.Message}\"");
        await ClickOn(castle.Position);
        Check(main.PlacePanel.Words.Contains("of them are outside now", StringComparison.Ordinal), $"the panel says that they are outside, not \"{main.PlacePanel.Words}\"");
    }

    /// <summary>Marauders hold the castle now, and their raiders stand before a village. The player reads what they have done, and sees who carries the gold away.</summary>
    private async Task SufferARaid(GameSession session, Site castle, Site village, string pictures)
    {
        Campaign campaign = session.Truth;
        Army raiders = new()
        {
            Id = campaign.State.TakeId(), Owner = Player.Nobody, Castle = castle.Id, Position = StepsFrom(campaign, village.Position).First(),
            Squads = [Squad.Fresh(session.Content, campaign.State.TakeId(), "base:goblin", level: 1)],
        };
        Arrange(session, () =>
        {
            campaign.State.Armies.RemoveAll(army => army.Castle == castle.Id);
            castle.Home.Clear();
            castle.Riders.Clear();
            (castle.Owner, castle.RidersBack) = (Player.Nobody, null);
            castle.Guards.Add(Squad.Fresh(session.Content, campaign.State.TakeId(), "base:goblin", level: 1));
            village.Guards.Clear();
            village.Home.Clear();
            village.HomeBack = campaign.State.Turn + 50;
            Army ours = campaign.State.Armies.Single(army => army.Owner == session.HumanPlayer);
            ours.Position = campaign.Map.Grid.Offset(session.HumanPlaces.First(site => campaign.PlaceOf(site).Kind == PlaceKind.Town).Position, new GridPoint(0, 2));
            campaign.State.Armies.Add(raiders);
        });
        await EndTurn();
        string news = $"Pillaged: {village.Name}";
        Check(RowOf(news) is { } row && row.Hint.Contains("Raiders have pillaged", StringComparison.Ordinal), $"the list says who was here: {RowsInTheList()}");
        Check(village.Owner == session.HumanPlayer && raiders.Booty > 0, "the village is still the player's, and the raiders have taken gold");
        if (campaign.FindArmy(raiders.Id) is null)
        {
            // Their castle is so close that they are home again already. Nobody sees so few of them from far away.
            Arrange(session, () =>
            {
                raiders.Position = StepsFrom(campaign, village.Position).First();
                campaign.State.Armies.Add(raiders);
            });
        }

        await ClickOn(village.Position);
        Check(main.PlacePanel.Words.Contains("Damaged: it makes nothing but food", StringComparison.Ordinal), $"the panel of the village says what is left, not \"{main.PlacePanel.Words}\"");
        await Photograph($"{pictures}village-pillaged");
        await ClickOnArmy(raiders.Position);
        Check(main.Message.Contains($"They carry {EffectText.Gold(raiders.Booty)} gold away.", StringComparison.Ordinal), $"a click on the raiders says what they carry, not \"{main.Message}\"");
        await Photograph($"{pictures}raiders");
        await BesiegeACastle(session, castle, pictures);
        await PillageACastle(session, castle, pictures);
    }

    /// <summary>
    /// The gate of the castle is shut, so an army that goes there stops beside it, and the player is asked whether to besiege it. The list and the panel
    /// say when the equipment is ready. The player has to agree before the army gives it up.
    /// </summary>
    private async Task BesiegeACastle(GameSession session, Site castle, string pictures)
    {
        Campaign campaign = session.Truth;
        Army army = session.HumanArmies.Single();
        SiegeRules rules = session.Content.Rules.Sieges!;
        GridPoint away = campaign.Map.Grid.Offset(castle.Position, new GridPoint(0, 3));
        Arrange(session, () =>
        {
            campaign.State.Armies.RemoveAll(other => other.Owner == Player.Nobody);
            army.Position = away;
            campaign.GiveGold(session.HumanPlayer, rules.Price + 100);
        });
        await ClickOn(castle.Position);
        Check(main.PlacePanel.Words.Contains($"Its gate is shut. Nobody can attack it without siege equipment, which takes an army beside it {EffectText.Gold(rules.Price)} gold", StringComparison.Ordinal),
            $"the panel says what an attack takes, not \"{main.PlacePanel.Words}\"");
        Check(main.GetViewport().GetVisibleRect().Encloses(main.PlacePanel.GetGlobalRect()), "all that the panel says of a castle with a shut gate is on the screen");
        await ClickOnArmy(army.Position);
        await ClickOn(castle.Position, with: MouseButton.Right);
        await Photograph($"{pictures}castle-shut");
        await ClickOn(castle.Position, with: MouseButton.Right);
        await WaitUntil(() => !main.IsArriving && main.Dialog.Visible);
        Check(campaign.State.Pending is null && campaign.Map.Grid.AreAdjacent(army.Position, castle.Position), "the army stops beside the castle, and no battle begins");
        await Photograph($"{pictures}castle-siege");
        await Choose($"Besiege: {EffectText.Gold(rules.Price)} gold");
        Check(castle.Siege?.Player == session.HumanPlayer && campaign.State.Players[session.HumanPlayer].Gold == 100, "the siege has begun, and the equipment is paid for");
        Check(RowOf("Siege: Castle") is { Kind: TurnRowKind.UnderWay } row && row.Detail == $"Siege equipment in {ConstructionText.Turns(rules.Turns)}", $"the list says when it is ready: {RowsInTheList()}");
        await ClickOnArmy(army.Position);
        await SendTo(away);
        Check(main.Dialog.Visible && ButtonsNamed("Stay").Any(), "the game asks before the siege is given up");
        await Choose("Stay");
        Check(castle.Siege is not null, "whoever stays keeps the equipment");
        Arrange(session, () => castle.Siege = castle.Siege! with { Ready = campaign.State.Turn });
        await ClickOn(castle.Position);
        Check(RowOf("Attack: Castle") is { Kind: TurnRowKind.Order }, $"the list says that the army can attack now: {RowsInTheList()}");
        Check(main.PlacePanel.Words.Contains("the siege equipment is ready", StringComparison.Ordinal), $"so does the panel, not \"{main.PlacePanel.Words}\"");
        await Photograph($"{pictures}castle-besieged");
    }

    /// <summary>The window after the battle for a castle has buttons to pillage and to raze it. The top line says what has come of it.</summary>
    private async Task PillageACastle(GameSession session, Site castle, string pictures)
    {
        Campaign campaign = session.Truth;
        Army army = session.HumanArmies.Single();
        await ClickOnArmy(army.Position);
        await SendTo(castle.Position);
        await Choose("Fight");
        BattleView view = main.CurrentBattle!;
        await Choose("Automatic");
        await RunUntil(view, () => view.Battle.IsOver);
        await Press(Key.Space);
        await WaitUntil(() => main.CurrentBattle is null && main.Dialog.Visible);
        (int gold, int spoils, int turns) = (campaign.State.Players[session.HumanPlayer].Gold, campaign.SpoilsAt(castle), session.Content.Rules.Raids!.PillagedTurns);
        string pillage = $"Pillage: {EffectText.Gold(spoils)} gold";
        Check(castle.Owner == session.HumanPlayer && ButtonsNamed(pillage).Any(), $"the window after the battle offers to pillage the castle, and not only {string.Join(" | ", WordsInDialog())}");
        await Photograph($"{pictures}castle-taken");
        await Choose(pillage);
        Check(campaign.State.Players[session.HumanPlayer].Gold == gold + spoils && castle.Ruins == turns, "the gold belongs to the player, and the castle is damaged");
        Check(main.Message == $"You have pillaged Castle and taken {EffectText.Gold(spoils)} gold. It takes {turns} turns to repair it.", $"the top line says so, not \"{main.Message}\"");
    }
}
