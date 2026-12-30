using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content.Tests;

/// <summary>
/// How hard the villages and towns of the open set are to take, see "Villages and towns" in docs/design/balance.md. How home defence
/// works is tested by <see cref="HomeDefenceTests"/>.
/// </summary>
public class PopulationCenterTests
{
    private static readonly GameContent Content = ContentLoader.Load(Folders.BaseContent);

    /// <summary>Several threads look for them, and they can only use this class once it is ready, so nobody waits for them before.</summary>
    private static readonly Lazy<MapFile[]> AllWorlds = new(() =>
    [
        .. MapFile.LoadAll(Content, [Folders.BaseContent]),
        .. Enumerable.Range(0, 40).AsParallel().WithDegreeOfParallelism(4).Select(seed => MapGenerator.Generate(Content, new MapSettings(128, Factions.ForGame(Content, 2, (ulong)seed)), (ulong)seed)),
    ]);

    private static MapFile[] Worlds => AllWorlds.Value;

    /// <summary>The kinds of places where people live, and castles, but no others. A creature or an outsider is nobody who lives there.</summary>
    [Fact]
    public void People_defend_every_village_every_town_and_every_castle_and_nothing_else()
    {
        Assert.All(Content.Places.Values, place => Assert.Equal(place.Kind is PlaceKind.Village or PlaceKind.Town or PlaceKind.Castle, place.Home is { Count: > 0 }));
        foreach (MapFile world in Worlds)
        {
            Campaign campaign = world.StartCampaign(Content, seed: 1, humanStart: 0);
            Assert.All(campaign.State.Sites.Where(site => campaign.PlaceOf(site).Kind == PlaceKind.Town), town => Assert.Equal(campaign.PlaceOf(town).Home!.Count, town.Home.Count));
            Assert.All(campaign.State.Sites.Where(site => campaign.PlaceOf(site).Kind != PlaceKind.Town), site => Assert.Empty(site.Home));
        }
    }

    /// <summary>Whoever grows into something larger has more people to defend it, and a place where somebody begins has the most of all.</summary>
    [Fact]
    public void Larger_places_have_more_defenders()
    {
        Campaign campaign = Worlds[0].StartCampaign(Content, seed: 1, humanStart: 0);
        int first = campaign.StrengthOf(campaign.State.Armies.First(army => army.Owner == 0).Squads);
        int Share(PlaceDef place) => campaign.StrengthOf([.. place.Home!.Select((unit, index) => Squad.Fresh(Content, 1_000_000 + index, unit, level: 1))]) * 100 / first;
        PlaceDef[] villages = [.. Content.Places.Values.Where(place => place.Kind == PlaceKind.Village)];
        PlaceDef capital = Content.Places[Worlds[0].Sites.First(site => campaign.State.Sites.Exists(there => there.Id == site.Id && there.Owner == 0)).Place];
        Assert.All(villages, village => Assert.InRange(Share(village), 80, 100));
        Assert.All(villages.Where(village => village.Grows is not null), village =>
        {
            int town = Share(Content.Places[village.Grows!.Into]);
            Assert.InRange(town, 105, 135);
            Assert.InRange(Share(capital), town * 11 / 10, 180);
        });
    }

    /// <summary>The first ones of a list are all that an easy level leaves, so there have to be some who shoot among them.</summary>
    [Fact]
    public void An_easy_level_leaves_some_who_fight_and_some_who_shoot()
    {
        int[] shares = [.. Content.Rules.Difficulties.Select(level => level.Home).OfType<int>()];
        Assert.NotEmpty(shares);
        Assert.All(shares, share => Assert.All(Content.Places.Values.Where(place => place.Home is not null), place =>
        {
            UnitDef[] there = [.. place.Home!.Take(place.Home!.Count * share / 10_000).Select(unit => Content.Units[unit])];
            Assert.Contains(there, unit => unit.Ranged is not null);
            Assert.Contains(there, unit => unit.Ranged is null);
        }));
    }

    /// <summary>The closest village of every start is one that the first army can take. All others are a fight between equals.</summary>
    [Fact]
    public void Only_the_closest_village_is_easy_prey_for_the_first_army()
    {
        foreach (MapFile world in Worlds)
        {
            Campaign campaign = world.StartCampaign(Content, seed: 1, humanStart: null);
            Torus grid = campaign.Map.Grid;
            Army[] armies = [.. campaign.State.Armies.Where(army => army.Owner != Player.Nobody)];
            Site[] villages = [.. campaign.State.Sites.Where(site => campaign.PlaceOf(site).Kind == PlaceKind.Village)];
            Site[] closest = [.. armies.Select(army => villages.MinBy(village => campaign.StrengthOf(village.Defenders()))!)];
            int weakest = closest.Min(village => campaign.StrengthOf(village.Defenders()));
            int first = armies.Sum(army => campaign.StrengthOf(army.Squads)) / armies.Length;
            Assert.InRange(weakest * 100 / first, 38, 64);
            Site[] weak = [.. villages.Where(village => campaign.StrengthOf(village.Defenders()) * 100 / first <= 64)];
            Assert.Equal(armies.Length, weak.Length);
            Assert.Equal(armies.Length, weak.Select(village => grid.ClosestTo(village.Position, campaign.State.Starts)).Distinct().Count());
            Assert.All(villages.Except(weak), village => Assert.InRange(campaign.StrengthOf(village.Defenders()) * 100 / first, 72, 108));
        }
    }
}
