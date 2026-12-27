using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>Mages of one army who come from different towns: what their cards say, and what each of them can cast.</summary>
internal sealed partial class SmokeTest
{
    private const string MageId = "base:mage";

    /// <param name="pictures">What the names of the pictures begin with.</param>
    private async Task LearnInALibrary(string pictures)
    {
        GameSession session = NewGame("Order");
        (Site capital, Site other) = TakeASecondTown(session);
        Arrange(session, () => GiveGold(session, 5000));
        Army army = session.HumanArmies.Single();

        // Outside of the walls nobody finds a town by standing there.
        Campaign campaign = session.Truth;
        Arrange(session, () => army.Position = campaign.Map.Grid.TilesWithin(capital.Position, 4 * Torus.StraightStep).First(tile => campaign.Map.TerrainAt(tile).IsPassable && campaign.SiteAt(tile) is null && campaign.ArmyAt(tile) is null));
        Squad[] mages = AddMages(session, capital, other, null);
        main.StartSession(session);
        await NextFrames();
        bool isShort = main.Dialog.IsCrowded;
        (string Picture, int Spells, string Words)[] expected =
        [
            ("with-a-library", 3, isShort ? $"Knows 3 of 6 spells. Learns in {capital.Name}" : $"Knows 3 of 6 spells, from {capital.Name}, and learns what you build there"),
            ("without-a-library", 1, isShort ? $"Knows 1 of 6 spells. Learns in {other.Name}" : $"Knows 1 of 6 spells, from {other.Name}, and learns what you build there"),
            ("without-a-town", 1, isShort ? "Knows 1 of 6 spells. Needs a town to learn" : "Knows 1 of 6 spells. The first town of yours where they end a turn teaches them more, and only that one"),
        ];
        foreach ((Squad mage, (string picture, int spells, string words)) in mages.Zip(expected))
        {
            SquadCard card = main.Squads.ElementAt(army.Squads.IndexOf(mage));
            await RestMouseOn(card);
            Check(session.View.SpellsOf(session.HumanPlayer, mage).Count == spells && card.TooltipText.Contains(words, StringComparison.Ordinal), $"the card of a mage says \"{words}\", not \"{card.TooltipText}\"");
            CheckAllOfItIsSeen($"a mage {picture}");
            await Photograph($"{pictures}mage-{picture}");
        }

        // Before anybody pays, the card of a recruit says what they would know here.
        await LookAt(capital);
        await Choose("Recruit");
        Button offer = ButtonNamed(session.Content.Units[MageId].Name);
        await RestMouseOn(offer);
        Check(offer.TooltipText.Contains("Knows 3 of 6 spells here with 240 mana", StringComparison.Ordinal), $"the card of a recruit says what they would know, not \"{offer.TooltipText}\"");
        CheckAllOfItIsSeen("a mage for hire");
        await Photograph($"{pictures}mage-for-hire");
        await Choose("Back");
        await CastWhatEachOfThemKnows(pictures);
    }

    /// <summary>In battle the bar shows the spells of the mage who is selected, and nobody can cast what only the other one knows.</summary>
    private async Task CastWhatEachOfThemKnows(string pictures)
    {
        Squad[] mages = [];
        GameSession session = await WalkIntoBattle($"{pictures}two-mages-world", before: session =>
        {
            (Site capital, Site other) = TakeASecondTown(session);
            mages = AddMages(session, capital, other);
        });
        // Nobody casts while the pictures are taken.
        (bool actAlone, double speed) = (Settings.ChampionsActAlone, Settings.BattleSpeed);
        Settings.ChampionsActAlone = false;
        await Choose("Fight");
        BattleView view = main.CurrentBattle!;
        BattleSquad[] casters = [.. mages.Select(mage => view.Battle.Squads.Single(squad => squad.SquadId == mage.Id))];
        (BattleSquad learned, BattleSquad other) = (casters[0], casters[1]);
        SpellDef known = learned.Spells.First(spell => !other.Spells.Contains(spell));
        Check((learned.Spells.Count, other.Spells.Count) == (3, 1) && learned.Mana == other.Mana + 60, $"each mage has the spells and the mana of their own town, not {learned.Spells.Count} and {other.Spells.Count}");

        await SelectByCard(view, learned);
        Check(learned.Spells.All(spell => ActionNamed(spell.Name) is not null), "the bar shows all spells of the mage from the town with the library");
        await Photograph($"{pictures}two-mages-with-a-library");
        await SelectByCard(view, other);
        Check(other.Spells.All(spell => ActionNamed(spell.Name) is not null) && ActionNamed(known.Name) is null, $"the bar does not offer {known.Name} to a mage who has never learned it");
        await Photograph($"{pictures}two-mages-without-a-library");
        Check(!view.Battle.Give(new BattleCommand(view.Side, other.Index, SquadOrder.Cast(other.Spells.Count, other.Index))), "nor can they be told to cast it");
        await Choose("Automatic");
        Settings.BattleSpeed = Settings.FastestSpeed;
        await RunUntil(view, () => view.Battle.IsOver);
        await WaitUntil(() => main.CurrentBattle is null);
        await Choose("Continue");
        (Settings.ChampionsActAlone, Settings.BattleSpeed) = (actAlone, speed);
    }

    /// <summary>The capital gets a tower and a library, and the player another town that has neither.</summary>
    private static (Site Capital, Site Other) TakeASecondTown(GameSession session)
    {
        Site capital = session.HumanPlaces.Single();
        Site other = session.Truth.State.Sites.First(site => site.Owner == Player.Nobody && session.Truth.PlaceOf(site).HasGuilds);
        Arrange(session, () =>
        {
            capital.Buildings.AddRange(["base:mages-tower", "base:library"]);
            other.Owner = session.HumanPlayer;
        });
        return (capital, other);
    }

    /// <summary>One mage for each of these towns, in the first army of the player, who know what stands there. Null is for somebody who has no town yet.</summary>
    private static Squad[] AddMages(GameSession session, params Site?[] towns)
    {
        List<Squad> army = session.HumanArmies.First().Squads;
        Squad[] mages = [.. towns.Select(town =>
        {
            Squad mage = Squad.Fresh(session.Content, session.Truth.State.TakeId(), MageId, level: 1);
            mage.HomeTown = town?.Id;
            mage.Taught.AddRange(town?.Buildings.Where(building => session.Content.Teaches(session.Content.Buildings[building])) ?? []);
            mage.Mana = session.Truth.FullMana(session.HumanPlayer, mage);
            return mage;
        })];
        Arrange(session, () => army.AddRange(mages));
        return mages;
    }
}
