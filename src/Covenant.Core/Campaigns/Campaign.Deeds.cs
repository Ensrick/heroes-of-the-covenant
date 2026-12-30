using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Campaigns;

/// <summary>What champions steal and damage at places of others. How likely that works says <see cref="CampaignView.DeedAt"/>.</summary>
public sealed partial class Campaign
{
    private const string Damaged = "refusal.damaged";

    /// <summary>The dice belong to the turn, the place and the champion, so nobody gets others by loading a game.</summary>
    private string? Do(DoDeed order)
    {
        int player = State.ActivePlayer;
        if (FindArmy(order.Army) is not { } army || army.Owner != player || player == Player.Nobody)
        {
            return "refusal.not-your-army";
        }

        if (army.Squads.Find(member => member.Id == order.Squad) is not { } squad || Content.Rules.Deeds is not { } rules
            || AbilitiesOf(squad).FirstOrDefault(known => known.Id == order.Ability) is not { Deed: { } deed } ability)
        {
            return "refusal.no-deed";
        }

        if (State.Sites.Find(place => place.Id == order.Site) is not { } site
            || (site.Owner != player && !State.Players[player].Knowledge.Sites.Exists(seen => seen.Site.Id == site.Id)))
        {
            return "refusal.unknown-place";
        }

        DeedOffer offer = DeedAt(army, squad, ability, site);
        if (offer.Refusal is not null)
        {
            return offer.Refusal;
        }

        bool isCaught = !Rng.ForPurpose(State.Seed, $"deed-{site.Id}-{squad.Id}", State.Turn).Chance(offer.Odds);
        Player? victim = site.Owner == Player.Nobody ? null : State.Players[site.Owner];
        (int gold, int lost) = (0, 0);
        if (isCaught)
        {
            squad.FigureHealth[0] = Math.Max(1, squad.FigureHealth[0] - HarmTo(squad));
        }
        else if (deed == DeedKind.Steal)
        {
            gold = StealableAt(site);
            lost = victim is null ? gold : Math.Min(gold, victim.Gold);
            Earn(player, gold, GoldReason.Theft, to: army);
            if (victim is null)
            {
                (site.Loot, site.IsRobbed) = (site.Loot - lost, true);
            }
            else
            {
                Earn(site.Owner, -lost, GoldReason.Theft, to: null);
            }
        }
        else
        {
            LetWorkStandStill(site, rules.SabotagedTurns - site.Rests);
            LetStudiesStandStill(site, rules.SabotagedTurns - site.Rests);
            site.Rests = rules.SabotagedTurns;
        }

        squad.Movement = 0;
        if (victim is null)
        {
            site.WatchUntil = State.Turn + rules.Watch;
        }
        else
        {
            victim.WatchUntil = State.Turn + rules.Watch;
        }

        _events.Add(new DeedDone(player, squad.Id, squad.Unit, ability.Id, site.Id, site.Owner, isCaught, gold, lost));
        return null;
    }

    /// <summary>What a player gets in this turn has been counted, so every damaged place has one turn less to go.</summary>
    private void Repair(int player)
    {
        foreach (Site site in State.Sites.Where(site => site.Owner == player && site.IsDamaged))
        {
            (site.Rests, site.Ruins) = (Math.Max(0, site.Rests - 1), Math.Max(0, site.Ruins - 1));
        }
    }

    /// <summary>Whoever takes a place, and whoever moves into a lair, begins anew.</summary>
    internal static void ForgetDeeds(Site site)
    {
        LetWorkStandStill(site, -site.Rests);
        (site.WatchUntil, site.IsRobbed, site.Rests, site.IsResting) = (0, false, 0, site.Ruins > 0);
    }

    /// <summary>
    /// Nobody builds at a damaged place, so whatever is under way there stands that many turns later. It is counted at once and not turn
    /// by turn, so that whoever asks how long something still takes gets the right answer.
    /// </summary>
    private static void LetWorkStandStill(Site site, int turns)
    {
        for (int work = 0; work < site.UnderWay.Count; work++)
        {
            site.UnderWay[work] = site.UnderWay[work] with { Stands = site.UnderWay[work].Stands + turns };
        }
    }
}
