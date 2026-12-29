using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Game;

/// <summary>What the player's side has learned from a battle, for the window after it.</summary>
internal static class LearningText
{
    /// <summary>
    /// How much each of them has learned, and what is not obvious about it: how many shared it, and who had no part in it. A lord
    /// learns faster than other champions, the squads of a people of several races more slowly, and those of some races more slowly
    /// than the others.
    /// </summary>
    /// <param name="ours">Those who fought for the player.</param>
    /// <returns>Nothing when nobody has learned anything.</returns>
    public static string Describe(PlayerView view, BattleResolved battle, Fighters ours)
    {
        SquadLeft[] all = [.. battle.Left.Where(left => ours.Squads.Any(fighter => fighter.Before.Squad == left.Squad))];
        SquadLeft[] present = [.. all.Where(left => battle.Learned.ContainsKey(left.Squad))];
        Squad[] learners = [.. SquadsOf(view).Where(squad => present.Any(left => left.Squad == squad.Id) && battle.Learned[squad.Id] > 0)];
        if (learners.Length == 0)
        {
            return string.Empty;
        }

        int lost = present.Count(left => left.Figures == 0);
        int waited = all.Length - present.Length;
        return $"Experience{(present.Length > 1 ? $", shared by {present.Length}" : string.Empty)}: {string.Join(", ", Amounts())}."
            + (lost == 0 ? string.Empty : lost == 1 ? " One squad is lost, and its share with it." : $" {lost} squads are lost, and their shares with them.")
            + (waited == 0 ? string.Empty : waited == 1 ? " One squad was not on the field and learns nothing." : $" {waited} squads were not on the field and learn nothing.");

        // All of a kind learn the same, so nobody has to read a line for each of a hundred squads. Whoever has learned as much as most
        // of them has no name in it, and everybody who has learned another amount is named.
        IEnumerable<string> Amounts()
        {
            int? lord = view.State.Players[view.Viewer].Lord;
            ILookup<bool, Squad> others = learners.Where(squad => squad.Id != lord).ToLookup(squad => UnitOf(squad).Role == UnitRole.Champion);
            (int Learned, UnitDef[] Units)[] troops =
            [
                .. others[false].GroupBy(squad => battle.Learned[squad.Id], UnitOf).Select(same => (same.Key, Units: same.ToArray()))
                    .OrderByDescending(same => Array.Exists(same.Units, IsUsual)).ThenByDescending(same => same.Key),
            ];
            int? each = troops.Length == 1 || (troops.Length > 1 && Array.Exists(troops[0].Units, IsUsual)) ? troops[0].Learned : null;
            foreach ((int learned, UnitDef[] units) in troops)
            {
                yield return learned != each ? $"{learned} for {EffectText.Listed(RaceText.NamesOf(view.Content, units, troops.Where(other => other.Learned != learned).SelectMany(other => other.Units)))} troops"
                    : present.Length == 1 ? $"{learned} for your {TitleOf(learners[0])}" : $"{learned} each";
            }

            foreach (int learned in others[true].Select(squad => battle.Learned[squad.Id]).Distinct().Where(amount => amount != each))
            {
                yield return present.Length == 1 ? $"{learned} for your {TitleOf(learners[0])}" : troops.Length == 0 ? $"{learned} each" : $"{learned} for champions";
            }

            if (Array.Find(learners, squad => squad.Id == lord) is { } leader)
            {
                yield return $"{battle.Learned[leader.Id]} for your lord";
            }
        }

        UnitDef UnitOf(Squad squad) => view.Content.Units[squad.Unit];

        string TitleOf(Squad squad) => view.TitleOf(squad, view.Viewer);

        bool IsUsual(UnitDef unit) => unit.Learning == FixedMath.Whole;
    }

    /// <summary>The same for one squad, below everything else that its card says. Empty for those of others, and for the fallen.</summary>
    public static string About(PlayerView view, BattleResolved battle, SquadLeft left)
    {
        if (left.Figures == 0 || SquadsOf(view).FirstOrDefault(squad => squad.Id == left.Squad) is not { } squad)
        {
            return string.Empty;
        }

        string next = $"{Combat.ExperienceFor(view.Content.Rules, squad.Level + 1) - squad.Experience} more until level {squad.Level + 1}";
        return !battle.Learned.TryGetValue(squad.Id, out int learned) ? $"\nLearned nothing off the field, {next}"
            : learned == 0 ? string.Empty
            : $"\nLearned {learned} experience, {next}";
    }

    private static IEnumerable<Squad> SquadsOf(PlayerView view) =>
        view.State.Armies.Where(army => army.Owner == view.Viewer).SelectMany(army => army.Squads).Concat(view.State.Sites.Where(site => site.Owner == view.Viewer).SelectMany(site => site.Defenders()));
}
