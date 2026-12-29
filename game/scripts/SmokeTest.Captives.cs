using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

internal sealed partial class SmokeTest
{
    /// <summary>A squad and then a champion wait in a strong lair. Both join the army, however large it is.</summary>
    /// <param name="pictures">What the names of the pictures begin with.</param>
    private async Task FreeCaptives(string pictures)
    {
        GameSession session = NewGame("Order");
        main.StartSession(session);
        Site lair = session.Truth.State.Sites.First(site => session.View.PlaceOf(site) is { Kind: PlaceKind.Lair, Tier: 3 });
        await FreeWhoeverIsIn(session, lair, pictures + "freed-squad");
        Check(session.HumanArmies.Count() == 1, "the squad has joined the army that has freed it");
        await Choose("Continue");
        await SeeInTheList(session, lair);
        await Photograph(pictures + "freed-news");

        PlaceDef keep = session.Content.Places.Values.Where(place => place is { Kind: PlaceKind.Lair, Tier: 4 }).MinBy(place => place.Id, StringComparer.Ordinal)!;
        Arrange(session, () =>
        {
            (lair.Place, lair.Name, lair.Owner, lair.EmptyUntil) = (keep.Id, keep.Name, Player.Nobody, null);
            List<Squad> squads = session.HumanArmies.Single().Squads;
            while (squads.Count < 20)
            {
                squads.Add(Squad.Fresh(session.Content, session.Truth.State.TakeId(), "base:light-infantry", level: 5));
            }
        });
        await FreeWhoeverIsIn(session, lair, pictures + "freed-champion");
        Check(session.HumanArmies.Count() == 1, "the champion joins an army of twenty squads as well");
        await Choose("Continue");
        await SeeInTheList(session, lair);

        // The list forgets them when the turn ends, but the journal does not.
        string[] freed = [.. session.View.State.Players[session.HumanPlayer].Chronicle.Entries.Where(entry => entry.Battle is null).Select(entry => ChronicleText.Tell(session, entry))];
        Check(freed.Length == 2 && freed.All(line => line.StartsWith("You freed a captive at ", StringComparison.Ordinal)),
            $"the journal remembers whom the player has freed, not \"{string.Join(" | ", freed)}\"");
    }

    /// <summary>Puts a strong army of the player next to the lair and wins there. The window after the battle stays open.</summary>
    private async Task FreeWhoeverIsIn(GameSession session, Site lair, string picture)
    {
        CampaignState state = session.Truth.State;
        Army army = session.HumanArmies.Single();
        Arrange(session, () =>
        {
            Squad[] rested = [.. army.Squads.Select(squad => Squad.Fresh(session.Content, squad.Id, squad.Unit, level: 5))];
            army.Squads.Clear();
            army.Squads.AddRange(rested);
            army.Position = StepsFrom(session.Truth, lair.Position).First();
            state.Artifacts.Clear();

            // Not everybody holds somebody captive, so others come until some do.
            do
            {
                lair.Guards.Clear();
                lair.Guards.Add(Squad.Fresh(session.Content, state.TakeId(), "base:cave-troll", level: 3));
            }
            while (session.Truth.CaptiveOf(lair) is null);
        });
        SquadSpec captive = session.Truth.CaptiveOf(lair)!;
        UnitDef unit = session.Content.Units[captive.Unit];
        await ClickOn(lair.Position, with: MouseButton.Right);
        await ClickOn(lair.Position, above: -32, MouseButton.Right);
        await WaitUntil(() => main.Dialog.Visible);
        int fighters = CardsInDialog();
        Check(!WordsInDialog().Any(text => text.Contains("captive", StringComparison.OrdinalIgnoreCase) || text.Contains(session.Content.TitleOf(unit, owner: null), StringComparison.Ordinal)),
            $"nobody knows of a captive before the battle, not \"{string.Join(" | ", WordsInDialog())}\"");

        await Choose("Automatic");
        string who = unit.Figures == 1 ? "a captive" : "a captive squad";
        string own = session.HumanArmies.Last().Squads[^1].Specialization is { } skill ? $" Specialization: {session.Content.Skills[skill].Name}." : string.Empty;
        Check(own.Length > 0 == (unit.Role == UnitRole.Champion), $"a champion has a specialization and nobody else does, not \"{own}\"");
        Check(SaidInDialog($"You free {who}: {OnCard(session.HumanArmies.Last().Squads[^1])}.{own} They join your army."), $"the window after the battle says who joins, not \"{string.Join(" | ", WordsInDialog())}\"");
        string line = Themes.ForRecruit(session.Content, unit, people: null, session.View.State.Players[session.HumanPlayer].Faction, lair.Id);
        Check(line.Length > 0 && SaidInDialog(line), $"and what one sees of them, not \"{string.Join(" | ", WordsInDialog())}\"");
        Check(CardsInDialog() == fighters + 1, "and shows them");
        await Photograph(picture);
    }

    /// <summary>The list at the left tells it until the turn ends, and leads there.</summary>
    private async Task SeeInTheList(GameSession session, Site lair)
    {
        Squad freed = session.HumanArmies.Last().Squads[^1];
        string news = $"Freed at {lair.Name}: {TitleOf(freed)}";
        await NextFrames();
        TurnRow row = main.TurnList.Rows.LastOrDefault(row => row.Kind == TurnRowKind.News) ?? throw new InvalidOperationException("Expected news of whom the player has freed.");
        Check(row.Text == news && row.Pressed is not null, $"the list says \"{news}\" and leads there, not \"{row.Text}\"");
    }
}
