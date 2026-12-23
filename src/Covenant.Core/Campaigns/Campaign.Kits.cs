using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Campaigns;

/// <summary>The weapons and armour that lairs hold for whole squads, and who puts them on.</summary>
public sealed partial class Campaign
{
    /// <summary>
    /// What the creatures of a lair guard for a whole squad. Nothing that a player can see tells that it is there, so nobody
    /// knows it before the battle. It only depends on the lair and on the creatures, so waiting or loading a game changes nothing.
    /// </summary>
    /// <returns>Null for nothing.</returns>
    public Kit? SetOf(Site lair)
    {
        PlaceDef place = PlaceOf(lair);
        if (place.Kind != PlaceKind.Lair || lair.Owner != Player.Nobody || lair.Guards.Count == 0 || State.Artifacts.Exists(artifact => artifact.Site == lair.Id)
            || Content.Rules.Equipment.Sets?.FirstOrDefault(sets => sets.Tier == place.Tier) is not { } sets || CaptiveOf(lair) is not null)
        {
            return null;
        }

        Rng dice = Rng.ForPurpose(State.Seed, $"set-{lair.Id}", lair.Guards.Min(squad => squad.Id));
        if (!dice.Chance(sets.Odds))
        {
            return null;
        }

        int craft = dice.Between(sets.Least, sets.Most);
        Grip grip = dice.Next(2) == 0 ? Grip.Shield : Grip.BothHands;

        // Some people have made it, whoever carries it later.
        RaceWeapons[] makers = [.. Content.Races.Values.OrderBy(race => race.Id, StringComparer.Ordinal).Select(race => race.Weapons).OfType<RaceWeapons>()];
        if (makers.Length == 0)
        {
            return new Kit(craft, Grip: grip);
        }

        IReadOnlyList<IReadOnlyList<WeaponShape>> families = makers[dice.Next(makers.Length)].Blows;
        IReadOnlyList<WeaponShape> family = families[dice.Next(families.Count)];
        return new Kit(craft, family[dice.Next(family.Count)], grip);
    }

    /// <summary>Whoever gains the most takes a set that the army has found. If nobody would gain anything, nobody hears of it.</summary>
    private void Find(Kit set, Site lair, Army army)
    {
        if (Offer(set, army) is { } squad)
        {
            _events.Add(new SetFound(army.Owner, lair.Id, squad.Id, set));
        }
    }

    /// <returns>Who takes it, or null for nobody.</returns>
    private Squad? Offer(Kit set, Army army)
    {
        List<NewSet> taken = State.Players[army.Owner].NewSets;
        if (TakerOf(set, army) is not { } squad)
        {
            return null;
        }

        NewSet? before = taken.Find(other => other.Squad == squad.Id);
        taken.RemoveAll(other => other.Squad == squad.Id);
        taken.Add(new NewSet(squad.Id, set));

        // What they were going to put on may still be better than what somebody else has. It is always the lesser of two, so this ends.
        if (before is not null)
        {
            Offer(before.Set, army);
        }

        return squad;
    }

    /// <summary>After a battle: what the fallen had not put on yet goes to others of their army, as long as there are any.</summary>
    private void KeepNewSets(Army army)
    {
        if (army.Owner == Player.Nobody)
        {
            return;
        }

        List<NewSet> sets = State.Players[army.Owner].NewSets;
        NewSet[] left = [.. sets.Where(set => FindSquad(set.Squad) is null)];
        sets.RemoveAll(left.Contains);
        foreach (NewSet set in left)
        {
            Offer(set.Set, army);
        }
    }

    private string? Give(GiveSet order)
    {
        if (State.ActivePlayer == Player.Nobody || State.Players[State.ActivePlayer].NewSets.Find(set => set.Squad == order.From) is not { } set)
        {
            return "refusal.set-is-gone";
        }

        if (TakersOf(State.ActivePlayer, set).All(squad => squad.Id != order.To))
        {
            return "refusal.cannot-use-set";
        }

        // If both have something new, they swap.
        List<NewSet> sets = State.Players[State.ActivePlayer].NewSets;
        int other = sets.FindIndex(also => also.Squad == order.To);
        sets[sets.IndexOf(set)] = set with { Squad = order.To };
        if (other >= 0 && order.From != order.To)
        {
            sets[other] = sets[other] with { Squad = order.From };
        }

        return null;
    }

    /// <summary>At the end of their turn everybody puts on what is new.</summary>
    private void PutOnSets(int player)
    {
        foreach (NewSet set in State.Players[player].NewSets)
        {
            if (FindSquad(set.Squad) is { } squad && GainFrom(set.Set, squad) > 0)
            {
                squad.Kit = Content.Fit(set.Set, Content.Units[squad.Unit]);
            }
        }

        State.Players[player].NewSets.Clear();
    }
}
