using Covenant.Core.Balance;
using Covenant.Core.Definitions;

namespace Covenant.Content.Tests;

/// <summary>What docs/design/battles.md promises about how many it takes to bring a giant down.</summary>
public class GiantTests
{
    private const int Battles = 20;

    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);

    [Theory]
    [InlineData("light-infantry", "light-infantry", "light-infantry")]
    [InlineData("goblin", "goblin", "goblin")]
    [InlineData("archer", "archer")]
    [InlineData("light-cavalry")]
    public void A_giant_beats_a_few_squads_of_light_troops(params string[] enemies) =>
        Assert.InRange(Fight(enemies).Wins, Battles * 9 / 10, Battles);

    [Theory]
    [InlineData("heavy-infantry", "heavy-infantry")]
    [InlineData("heavy-cavalry", "heavy-infantry")]
    [InlineData("heavy-cavalry", "light-infantry", "light-infantry")]
    [InlineData("archer", "archer", "archer", "archer", "archer")]
    public void Heavy_troops_riders_with_infantry_or_many_archers_bring_it_down(params string[] enemies) =>
        Assert.InRange(Fight(enemies).Losses, Battles * 9 / 10, Battles);

    private static DuelResult Fight(string[] enemies) =>
        Duels.Play(Content.Rules, [Content.Units["base:giant"]], [.. enemies.Select(id => Content.Units[$"base:{id}"])], Battles, seed: 1);
}
