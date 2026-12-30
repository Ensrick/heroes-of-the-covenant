using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Content.Tests;

/// <summary>
/// CI runs these on Windows and Linux, which proves that both throw the same dice in a whole game. A number changes whenever
/// the rules or the content that it depends on change. Replace it then, after checking that you meant to.
/// </summary>
public class SameDiceTests
{
    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);

    /// <summary>Who plays only depends on the faiths, the cultures, the races and the ready-made factions, and on no other number.</summary>
    [Fact]
    public void Every_machine_draws_the_same_peoples()
    {
        StateHash hash = new();
        FactionWish[] wishes =
        [
            FactionWish.Any, FactionWish.Any with { Element = "base:water" }, FactionWish.Any with { Races = ["base:elf", null, "base:dwarf"] }, FactionWish.Any with { Culture = "base:norse" }, FactionWish.Any,
        ];
        foreach (ulong seed in Enumerable.Range(0, 200).Select(number => (ulong)number))
        {
            foreach (FactionDef faction in Factions.ForGame(Content, wishes, Content.ReadyMadeFactions(), seed).Concat(Factions.ForGame(Content, 6, seed)))
            {
                hash.Add($"{faction.Id} {faction.Name} {faction.Color} {faction.Faith} {faction.Culture} {string.Join(' ', faction.Races)} {faction.Grip}");
            }
        }

        Assert.Equal(4171364523775671519UL, hash.Value);
    }

    /// <summary>The computer leads four peoples of mixed races. Captives are freed and merchants offer weapons in both worlds. The larger one has castles.</summary>
    [Theory]
    [InlineData(2, 192, 17591917726199451300UL)]
    [InlineData(3, 256, 10702722132065709730UL)]
    public void Every_machine_plays_the_same_campaign(int seed, int size, ulong expected)
    {
        const int Turns = 25;
        const int Players = 4;
        IReadOnlyList<FactionDef> factions = Factions.ForGame(Content, [.. Enumerable.Repeat(FactionWish.Any, Players)], [], (ulong)seed);
        MapFile map = MapGenerator.Generate(Content, new MapSettings(size, factions), (ulong)seed);
        Campaign campaign = map.StartCampaign(Content, (ulong)seed, humanStart: null);
        while (campaign.State.Turn <= Turns)
        {
            CampaignAi.PlayTurn(campaign);
        }

        Assert.Equal(expected, campaign.State.Hash());
    }
}
