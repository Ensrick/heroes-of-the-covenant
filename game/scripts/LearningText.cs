using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Game;

/// <summary>What the player's side has learned from a battle, for the window after it.</summary>
internal static class LearningText
{
    /// <summary>
    /// How much each of them has learned, and what is not obvious about it: how many shared it, and who had no part in it. A lord
    /// learns faster than other champions, and the squads of a people of several races more slowly.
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

        // All of a kind learn the same, so nobody has to read a line for each of a hundred squads.
        IEnumerable<string> Amounts()
        {
            int? lord = view.State.Players[view.Viewer].Lord;
            int[] others = [.. learners.Where(squad => squad.Id != lord).OrderBy(squad => IsChampion(squad)).Select(squad => battle.Learned[squad.Id]).Distinct()];
            if (others.Length > 0)
            {
                yield return present.Length == 1 ? $"{others[0]} for your {NameOf(learners[0])}" : $"{others[0]} each";
            }

            if (others.Length > 1)
            {
                yield return $"{others[1]} for champions";
            }

            if (Array.Find(learners, squad => squad.Id == lord) is { } leader)
            {
                yield return $"{battle.Learned[leader.Id]} for your lord";
            }
        }

        bool IsChampion(Squad squad) => view.Content.Units[squad.Unit].Role == UnitRole.Champion;

        string NameOf(Squad squad) => view.Content.Units[squad.Unit].Name;
    }

    /// <summary>The same for one squad, below everything else that its card says. Empty for those of others, and for the fallen.</summary>
    public static string About(PlayerView view, BattleResolved battle, SquadLeft left)
    {
        if (left.Figures == 0 || SquadsOf(view).FirstOrDefault(squad => squad.Id == left.Squad) is not { } squad)
        {
            return string.Empty;
        }

        string next = $"{Combat.ExperienceFor(view.Content.Rules, squad.Level + 1) - squad.Experience} more until level {squad.Level + 1}";
        return !battle.Learned.TryGetValue(squad.Id, out int learned) ? $"\nWas not on the field and learned nothing, {next}"
            : learned == 0 ? string.Empty
            : $"\nLearned {learned} experience, {next}";
    }

    private static IEnumerable<Squad> SquadsOf(PlayerView view) =>
        view.State.Armies.Where(army => army.Owner == view.Viewer).SelectMany(army => army.Squads).Concat(view.State.Sites.Where(site => site.Owner == view.Viewer).SelectMany(site => site.Guards));
}
