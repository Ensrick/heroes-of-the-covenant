using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;

namespace Covenant.Core.Tests;

/// <summary>What sets bodies apart, and whom a side of a culture is for. Nothing of it changes a battle.</summary>
public sealed class LookTests
{
    private static readonly FeaturesDef Race = new(Horn: true, Snout: SnoutShape.Muzzle, Tail: true, Legs: LegShape.Hooves, Wings: WingShape.Skin, Joined: true, Beard: true, Skin: "111111", Hair: "222222");

    [Fact]
    public void What_a_form_says_comes_before_its_race()
    {
        FeaturesDef form = new(Horn: false, Wings: WingShape.None, Skin: "333333");
        FeaturesDef both = form.Over(Race);
        Assert.Equal(Race with { Horn = false, Wings = WingShape.None, Skin = "333333" }, both);
        Assert.Equal(form, form.Over(null));
        Assert.Equal(Race, new FeaturesDef().Over(Race));
    }

    /// <summary>One record is for all nine types, so everybody only gets what fits them.</summary>
    [Fact]
    public void Everybody_only_has_what_fits_them()
    {
        LookDef walker = Race.On(new LookDef());
        Assert.Equal((true, SnoutShape.Muzzle, true, LegShape.Hooves, WingShape.Skin, false), (walker.Horn, walker.Snout, walker.Tail, walker.Legs, walker.Wings, walker.Joined));
        LookDef rider = Race.On(new LookDef(Mount: BodyShape.Horse));
        Assert.Equal((true, SnoutShape.Muzzle, false, LegShape.None, WingShape.Skin, true), (rider.Horn, rider.Snout, rider.Tail, rider.Legs, rider.Wings, rider.Joined));
        Assert.False(Race.On(new LookDef(Mount: BodyShape.Hound)).Joined);
        Assert.Equal(new LookDef(), new FeaturesDef().On(new LookDef()));
    }

    [Fact]
    public void Somebody_keeps_the_signs_of_their_own()
    {
        LookDef own = new(Horn: true, Wings: WingShape.Feathers, Snout: SnoutShape.Beak, Legs: LegShape.Smoke, Tail: true);
        Assert.Equal(own, new FeaturesDef(Horn: false, Snout: SnoutShape.Muzzle, Tail: false, Legs: LegShape.Hooves, Wings: WingShape.Skin).On(own));
    }

    [Fact]
    public void A_side_fits_a_faith_with_one_of_its_elements_or_by_its_name()
    {
        FaithDef steam = new("test:steam", "Steam", ["test:fire", "test:water"]);
        Assert.True(new SideDef(Elements: ["test:water"]).Fits(steam));
        Assert.True(new SideDef(Elements: ["test:earth"], Faiths: ["test:steam"]).Fits(steam));
        Assert.False(new SideDef(Elements: ["test:earth"], Faiths: ["test:mud"]).Fits(steam));
        Assert.False(new SideDef().Fits(steam));
    }

    /// <summary>A cap is for those whose look has no helmet, so nobody ever wears both.</summary>
    [Fact]
    public void Somebody_wears_a_cap_or_a_helmet()
    {
        DressDef dress = new(Cap: new HeadDef(HeadTop.Knot), Helmet: new HeadDef(HeadTop.Comb));
        Assert.Equal(HeadTop.Knot, new LookDef { Dress = dress }.Headgear?.Top);
        Assert.Equal(HeadTop.Comb, new LookDef(Helmet: true) { Dress = dress }.Headgear?.Top);
        Assert.Null(new LookDef(Helmet: true) { Dress = dress with { Helmet = null } }.Headgear);
        Assert.Null(new LookDef().Headgear);
    }

    /// <summary>Whoever only says what kind of houses somebody has gets the usual ones.</summary>
    [Fact]
    public void A_kind_of_houses_is_a_way_to_build()
    {
        BuildStyle style = HouseShape.Longhouse;
        Assert.Equal(new BuildStyle(HouseShape.Longhouse, Build: null), style);
        Assert.Equal((HouseShape.Gabled, (BuildDef?)null), (default(BuildStyle).Houses, default(BuildStyle).Build));
    }

    /// <summary>What players remember of a place shows the same houses as the place.</summary>
    [Fact]
    public void A_remembered_place_was_built_by_the_same_people()
    {
        Builders people = new("test:delta", "test:fire");
        Site site = new() { Id = "one", Place = "test:village", Name = "Village", Position = default, Guards = [], BuiltBy = people };
        Assert.Equal(people, site.AsSeen().BuiltBy);
    }
}
