using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Campaigns;

/// <content>What the lords of castles give for beating the creatures of a lair in their land. The rules are in docs/design/world.md, "Castles".</content>
public sealed partial class Campaign
{
    /// <summary>
    /// The lord of the land remembers who has beaten the creatures of a lair there, until an army comes to be thanked. Marauders ask nobody for
    /// anything, and neither does a castle that serves somebody else.
    /// </summary>
    private void Owe(Site lair, int player)
    {
        if (Content.Rules.Rewards is not null && State.Sites.Find(site => site.Id == lair.Castle) is { } castle && IsGratefulTo(castle, player)
            && !State.Players[player].Debts.Exists(debt => debt.Lair == lair.Id))
        {
            State.Players[player].Debts.Add(new Debt(lair.Id, State.Turn));
        }
    }

    /// <summary>Whoever has an army beside a castle, or in it, gets everything at once that its lord owes them.</summary>
    private void ThankArmies()
    {
        if (State.Pending is not null || State.ActivePlayer == Player.Nobody || Content.Rules.Rewards is not { } rules)
        {
            return;
        }

        foreach ((Site castle, Site lair) in RewardsFor(State.ActivePlayer).ToArray())
        {
            if (State.Armies.Find(army => army.Obeys(State.ActivePlayer) && (army.Position == castle.Position || Map.Grid.AreAdjacent(army.Position, castle.Position))) is { } army)
            {
                Thank(army, castle, lair, rules);
            }
        }
    }

    /// <summary>What it is depends on the lair and on when it was cleared, so waiting or loading a game changes nothing.</summary>
    private void Thank(Army army, Site castle, Site lair, RewardRules rules)
    {
        List<Debt> debts = State.Players[army.Owner].Debts;
        Debt debt = debts.Single(debt => debt.Lair == lair.Id);
        debts.Remove(debt);
        Rng dice = Rng.ForPurpose(State.Seed, $"reward-{lair.Id}", debt.Turn);
        int gold = dice.Between(rules.Least, rules.Most);
        if (dice.Chance(rules.SetOdds) && Content.Rules.Equipment.Sets?.FirstOrDefault(sets => sets.Tier == PlaceOf(lair).Tier) is { } sets)
        {
            Kit set = EnchantNowAndThen(MakeSet(dice.Between(sets.Least, sets.Most), DrawGrip(dice), dice), dice);
            if (Offer(set, army) is { } squad)
            {
                _events.Add(new LordRewarded(army.Owner, castle.Id, lair.Id, 0));
                _events.Add(new SetFound(army.Owner, castle.Id, squad.Id, set));
                return;
            }
        }

        // Nobody in the army would gain anything from weapons, or it was not meant to be any.
        Earn(army.Owner, gold, GoldReason.Reward, to: army);
        _events.Add(new LordRewarded(army.Owner, castle.Id, lair.Id, gold));
    }
}
