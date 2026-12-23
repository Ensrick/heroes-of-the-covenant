using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Game;

/// <summary>What a battle or a march has changed for the player, the most important first: places, then armies, then what to do now.</summary>
internal static class BattleNews
{
    /// <summary>A line for every place that the player has just taken, with what it brings. Nobody has to have fought there.</summary>
    public static IEnumerable<string> Taken(GameSession session, IEnumerable<CampaignEvent> events)
    {
        foreach (SiteTaken taken in events.OfType<SiteTaken>().Where(taken => taken.To == session.HumanPlayer))
        {
            Site site = session.View.State.Sites.Single(site => site.Id == taken.Site);
            PlaceDef place = session.View.PlaceOf(site);

            // Nobody owns a lair for long. Whoever walks through one that is empty has not won anything.
            if (place.Kind != PlaceKind.Lair)
            {
                string brings = Brings(session.View, site);
                yield return brings.Length > 0 ? $"{site.Name} is yours: {brings}."
                    : place.Raw is { } raw && session.View.MarketOf(site) is { } market ? $"{site.Name} is yours. {market.Name} gets its {raw.Name}."
                    : $"{site.Name} is yours.";
            }
        }
    }

    /// <summary>What the player has won or lost, for the first lines of the window after a battle.</summary>
    /// <param name="ours">Those who fought for the player.</param>
    /// <param name="paid">What <see cref="Brings"/> said before the battle about the place where it was, if that was the player's.</param>
    public static IEnumerable<string> Describe(GameSession session, IReadOnlyList<CampaignEvent> events, Fighters ours, Fighters theirs, string paid)
    {
        BattleResolved battle = events.OfType<BattleResolved>().Single();
        Dictionary<int, SquadLeft> left = battle.Left.ToDictionary(squad => squad.Squad);
        int result = ResultOf(session, battle);
        bool isOurAttack = battle.Attacker == session.HumanPlayer;
        int others = isOurAttack ? battle.Defender : battle.Attacker;
        Site? site = session.View.SiteAt(battle.Target);
        bool isOurs = site?.Owner == session.HumanPlayer;
        bool wasOurs = events.OfType<SiteTaken>().Any(taken => taken.Site == site?.Id && taken.From == session.HumanPlayer);
        (int ourSquads, int ourLeft) = Count(ours);
        (int theirSquads, int theirLeft) = Count(theirs);
        string[] taken = [.. Taken(session, events)];
        (bool IsTrue, string Text)[] lines =
        [
            .. taken.Select(place => (true, place)),
            (isOurs && taken.Length == 0 && isOurAttack, $"{site?.Name} is empty now."),
            (isOurs && !isOurAttack, $"{site?.Name} is still yours."),
            (result == 0 && (ourLeft == 0 || theirLeft == 0), "Nobody is left on the field."),
            (result == 0 && ourLeft > 0 && theirLeft > 0, "Nobody was hurt for a minute, so "
                + (isOurAttack ? "your army withdrew. It can go on in the next turn." : $"{session.NameOf(others)} withdrew.")),
            (wasOurs, paid.Length == 0 ? $"{site?.Name} is lost." : $"{site?.Name} is lost. It brought you {paid}."),
            (result < 0 && ourLeft == 0, "Nobody of your side came back."),
            (result < 0 && ourLeft > 0, (ourLeft == ourSquads ? "Your army got away, nobody is lost." : $"Your army got away with {ourLeft} of {ourSquads} squads.")
                + (isOurAttack ? string.Empty : " Whoever has beaten it rests until their next turn.")),
            (result > 0 && theirLeft > 0, $"{session.NameOf(others)} got away with {(theirLeft == theirSquads ? "the whole army" : $"{theirLeft} of {theirSquads} squads")}."
                + (isOurAttack ? " Your army can go on in the next turn." : string.Empty)),
            (result > 0 && taken.Length == 0 && !isOurs && theirLeft == 0, others == Player.Nobody ? "The creatures are all dead." : $"The army of {session.NameOf(others)} is destroyed."),
        ];
        return lines.Where(line => line.IsTrue).Select(line => line.Text);

        (int All, int Left) Count(Fighters side) => (side.Squads.Count, side.Squads.Count(fighter => left[fighter.Before.Squad].Figures > 0));
    }

    /// <summary>One thing that helps after a defeat, the most urgent one. Empty after anything else.</summary>
    public static string WhatNow(GameSession session, BattleResolved battle)
    {
        PlayerView view = session.View;
        return ResultOf(session, battle) >= 0 ? string.Empty
            : view.State.Players[session.HumanPlayer].Lord is null && view.ChampionsOf(session.HumanPlayer).Count > 0 ? "Choose another champion to lead you."
            : !session.HumanArmies.Any() ? "Recruit a new army in one of your towns."
            : "Rest at a place of yours, where wounds heal faster, and recruit more.";
    }

    /// <summary>What a place gives its owner, like "15 gold, 5 crystal per turn and 2 fame". Empty if that is nothing.</summary>
    public static string Brings(PlayerView view, Site site)
    {
        PlaceDef place = view.PlaceOf(site);
        string pays = EffectText.Amounts(view.IncomeOf(site), view.YieldsOf(site));
        string[] all = [pays.Length == 0 ? string.Empty : $"{pays} per turn", place.Fame > 0 ? $"{place.Fame} fame" : string.Empty];
        return string.Join(" and ", all.Where(part => part.Length > 0));
    }

    /// <summary>1 if the player has won, -1 if they have lost, and 0 if nobody has.</summary>
    private static int ResultOf(GameSession session, BattleResolved battle) => battle.Outcome is not (BattleOutcome.AttackerWins or BattleOutcome.DefenderWins) ? 0
        : (battle.Outcome == BattleOutcome.AttackerWins) == (battle.Attacker == session.HumanPlayer) ? 1 : -1;
}
