namespace Covenant.Core.Definitions;

/// <summary>What flows through a realm every turn. Unlike gold, nothing of it can be kept.</summary>
/// <param name="Drink">For the troops and everyone else.</param>
/// <param name="Armaments">Weapons and armour.</param>
/// <param name="Crystal">For magic, spells and magical creatures.</param>
public readonly record struct Goods(int Drink = 0, int Armaments = 0, int Crystal = 0)
{
    public static Goods operator +(Goods one, Goods other) => new(one.Drink + other.Drink, one.Armaments + other.Armaments, one.Crystal + other.Crystal);

    public static Goods operator -(Goods one, Goods other) => one + other.Each(amount => -amount);

    public static Goods Sum(IEnumerable<Goods> all) => all.Aggregate(default(Goods), (sum, goods) => sum + goods);

    /// <summary>The same change to each of them.</summary>
    public Goods Each(Func<int, int> change) => new(change(Drink), change(Armaments), change(Crystal));
}
