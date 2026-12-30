using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Game;

/// <summary>What a battle or a march has changed for the player, the most important first: places, then armies, then what to do now.</summary>
internal static class BattleNews
{
    /// <summary>A line for every place that the player has just taken, with what it brings, and one if nobody defends it yet. Nobody has to have fought there.</summary>
    public static IEnumerable<string> Taken(GameSession session, IEnumerable<CampaignEvent> events)
    {
        foreach (SiteTaken taken in events.OfType<SiteTaken>().Where(taken => taken.To == session.HumanPlayer))
        {
            Site site = session.View.State.Sites.Single(site => site.Id == taken.Site);
            PlaceDef place = session.View.PlaceOf(site);

            // Nobody owns a lair for long. Whoever walks through one that is empty has not won anything.
            if (events.OfType<CastleJoined>().Any(joined => joined.Site == site.Id))
            {
                yield return $"The land around {site.Name} is safe. Its lord joins you with everybody who defends it.";
            }
            else if (place.Kind != PlaceKind.Lair)
            {
                string brings = Brings(session.View, site);
                yield return brings.Length > 0 ? $"{site.Name} is yours: {brings}."
                    : place.Raw is { } raw && session.View.MarketOf(site) is { } market ? $"{site.Name} is yours. {market.Name} gets its {raw.Name}."
                    : $"{site.Name} is yours.";
                if (HomeText.AfterConquest(session.View, site) is { Length: > 0 } alone)
                {
                    yield return alone;
                }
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
        bool isLair = site is not null && session.View.PlaceOf(site).Kind == PlaceKind.Lair;
        (int ourSquads, int ourLeft) = Count(ours);
        (int theirSquads, int theirLeft) = Count(theirs);
        string[] taken = [.. Taken(session, events)];
        (bool IsTrue, string Text)[] lines =
        [
            .. taken.Select(place => (true, place)),
            (isOurs && isLair && isOurAttack, $"{site?.Name} is empty now."),
            (isOurs && isLair && isOurAttack, site is null ? string.Empty : ThemeText.At(session.Content, site)),
            (isOurs && !isLair && !isOurAttack, $"{site?.Name} is still yours."),
            (result == 0 && (ourLeft == 0 || theirLeft == 0), "Nobody is left on the field."),
            (result == 0 && ourLeft > 0 && theirLeft > 0, "Nobody was hurt for a minute, so "
                + (isOurAttack ? "your army withdrew. It can go on in the next turn." : $"{session.NameOf(others)} withdrew.")),
            (LostIn(session, events) is not null, paid.Length == 0 ? $"{site?.Name} is lost." : $"{site?.Name} is lost. It brought you {paid}."),
            (result < 0 && ourLeft == 0, "Nobody of your side came back."),
            (result < 0 && ourLeft > 0, $"Your army got away{With(ourLeft, ourSquads)}."
                + (isOurAttack ? string.Empty : " Whoever has beaten it rests until their next turn.")),
            (result > 0 && theirLeft > 0, $"{session.NameOf(others)} got away{With(theirLeft, theirSquads)}."
                + (isOurAttack ? " Your army can go on in the next turn." : string.Empty)),
            (result > 0 && taken.Length == 0 && !isOurs && theirLeft == 0, others == Player.Nobody ? "The creatures are all dead." : $"The army of {session.NameOf(others)} is destroyed."),
        ];
        return lines.Where(line => line.IsTrue).Select(line => line.Text);

        (int All, int Left) Count(Fighters side) => (side.Squads.Count, side.Squads.Count(fighter => left[fighter.Before.Squad].Figures > 0));

        // Squads that got away have lost people, too, so this never says that nobody is lost.
        static string With(int left, int all) => all == 1 ? string.Empty : left == all ? $" with all {all} squads" : $" with {left} of {all} squads";
    }

    /// <summary>One thing that helps after a defeat, or after a victory that has cost the player their lord, the most urgent one. Empty after anything else.</summary>
    /// <param name="ours">Those who fought for the player. That can be guards alone, while the army is somewhere else.</param>
    public static string WhatNow(GameSession session, IReadOnlyList<CampaignEvent> events, Fighters ours)
    {
        PlayerView view = session.View;
        BattleResolved battle = events.OfType<BattleResolved>().Single();
        HashSet<int> fought = [.. ours.Squads.Select(fighter => fighter.Before.Squad)];
        bool isAnybodyLeft = battle.Left.Any(squad => squad.Figures > 0 && fought.Contains(squad.Squad));
        bool hasLostLord = events.OfType<LordFell>().Any(fell => fell.Player == session.HumanPlayer);
        string help = ResultOf(session, battle) >= 0 && !hasLostLord ? string.Empty
            : view.State.Players[session.HumanPlayer].Lord is null && view.ChampionsOf(session.HumanPlayer).Count > 0 ? "Choose another champion to lead you."
            : view.State.Players[session.HumanPlayer].Lord is null && TownOfChampions(session) is not null ? "You need a new lord: recruit a champion in one of your towns."
            : ResultOf(session, battle) >= 0 ? string.Empty
            : !session.HumanArmies.Any() ? "Recruit a new army in one of your towns."
            : !isAnybodyLeft ? LostIn(session, events) is { } lost ? $"Another army can win {lost.Name} back." : "Recruit more before you try that again."
            : !session.HumanPlaces.Any() ? "You have no place left. Take one where your army can rest."
            : "Rest at a place of yours, where wounds heal faster, and recruit more.";
        return hasLostLord && session.HumanArmies.Any() ? $"You have no lord now, and without one your army needs more goods. {help}".TrimEnd() : help;
    }

    public static bool IsChampion(UnitDef unit) => unit.Role == UnitRole.Champion;

    /// <summary>
    /// The town of the player that is closest to having champions join it: one that has the building already, if there is one.
    /// Null if none ever joins them.
    /// </summary>
    public static Site? TownOfChampions(GameSession session) => session.HumanPlaces
        .Where(site => session.View.PlaceOf(site).HasGuilds && session.View.RecruitsAt(site).Any(IsChampion))
        .OrderByDescending(site => session.View.RecruitableTroops(site).Any(IsChampion)).FirstOrDefault();

    /// <summary>What a place gives its owner, like "15 gold, 5 crystal per turn and 2 fame". Empty if that is nothing.</summary>
    public static string Brings(PlayerView view, Site site)
    {
        PlaceDef place = view.PlaceOf(site);
        string pays = EffectText.Amounts(view.IncomeOf(site), view.YieldsOf(site));
        string[] all = [pays.Length == 0 ? string.Empty : $"{pays} per turn", place.Fame > 0 ? $"{place.Fame} fame" : string.Empty];
        return string.Join(" and ", all.Where(part => part.Length > 0));
    }

    /// <summary>The place that a battle has cost the player, or null. A lair is no loss, because nobody owns one for long.</summary>
    public static Site? LostIn(GameSession session, IEnumerable<CampaignEvent> events) => events.OfType<SiteTaken>().Where(taken => taken.From == session.HumanPlayer)
        .Select(taken => session.View.State.Sites.Find(site => site.Id == taken.Site)).FirstOrDefault(site => site is not null && session.View.PlaceOf(site).Kind != PlaceKind.Lair);

    /// <summary>1 if the player has won, -1 if they have lost, and 0 if nobody has.</summary>
    private static int ResultOf(GameSession session, BattleResolved battle) => battle.Outcome is not (BattleOutcome.AttackerWins or BattleOutcome.DefenderWins) ? 0
        : (battle.Outcome == BattleOutcome.AttackerWins) == (battle.Attacker == session.HumanPlayer) ? 1 : -1;
}
