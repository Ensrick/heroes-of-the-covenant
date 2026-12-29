using Covenant.Core.Definitions;

namespace Covenant.Game;

/// <summary>What troops are good for, in a few plain words. See <see cref="UnitTraits"/>, which finds out what is worth saying.</summary>
internal static class UnitText
{
    /// <summary>For a card, like "Shoots far, weak hand to hand".</summary>
    public static string GoodFor(GameContent content, UnitDef unit)
    {
        IReadOnlyList<UnitTrait> traits = content.TraitsOf(unit);
        return traits is [UnitTrait.HandToHand] ? "A good fighter all round"
            : string.Join(", ", traits.Skip(1).Select(trait => Also(trait, unit, isShooter: unit.Ranged is not null, breaksOut: traits.Contains(UnitTrait.BreaksOut))).Prepend(First(traits[0], unit)));
    }

    /// <summary>The same in two lines, for a window with many cards beside each other.</summary>
    public static string GoodForInLines(GameContent content, UnitDef unit)
    {
        string words = GoodFor(content, unit);
        int comma = words.IndexOf(", ", StringComparison.Ordinal);
        return comma < 0 ? words : $"{words[..(comma + 1)]}\n{words[(comma + 2)..]}";
    }

    /// <summary>What stands below the title of a squad, like "Heavy Infantry, Human, level 2". It says nothing that the title says already.</summary>
    public static string About(GameContent content, UnitDef unit, string title, int level)
    {
        RaceDef? race = unit.Race is { } id ? content.Races[id] : null;
        string[] parts =
        [
            .. title == unit.Name ? Array.Empty<string>() : [unit.Name],
            .. race is null || unit.Name.Contains(race.Adjective, StringComparison.Ordinal) ? Array.Empty<string>() : [race.Name],
            $"level {level}",
        ];
        string about = string.Join(", ", parts);
        return $"{char.ToUpperInvariant(about[0])}{about[1..]}";
    }

    /// <summary>The same after the name, for the beginning of an explanation, like "Archer: shoots far, weak hand to hand".</summary>
    /// <param name="title">What a squad is called, or null for what is said of all troops of its kind.</param>
    public static string Introduce(GameContent content, UnitDef unit, string? title = null)
    {
        string words = GoodFor(content, unit);
        return $"{WithKind(title ?? unit.Name, unit)}: {char.ToLowerInvariant(words[0])}{words[1..]}";
    }

    /// <summary>A title, and in brackets what kind of troops that is, if the title does not say it. For wherever the player has to know both.</summary>
    public static string WithKind(string title, UnitDef unit) => title == unit.Name ? title : $"{title} ({unit.Name})";

    private static string First(UnitTrait trait, UnitDef unit) => trait switch
    {
        UnitTrait.Breathes => unit.Breath!.Name,
        UnitTrait.ShootsVeryFar => "Shoots very far",
        UnitTrait.ShootsFar => "Shoots far",
        UnitTrait.Shoots => "Shoots",
        UnitTrait.FewShots => "A few shots, then hand to hand",
        UnitTrait.ManySpells => "Many spells",
        UnitTrait.Spells => "Casts spells",
        UnitTrait.ChargesHard => "Charges hard",
        UnitTrait.Charges => "Charges",
        UnitTrait.HitsSeveral => "Hits several",
        UnitTrait.HoldsTheLine => "Holds the line",
        UnitTrait.Fast => "Fast",
        UnitTrait.Tough => "Tough",
        UnitTrait.HitsHard => "Hits very hard",
        UnitTrait.StrongHandToHand => "Strong hand to hand",
        _ => "Fights hand to hand",
    };

    private static string Also(UnitTrait trait, UnitDef unit, bool isShooter, bool breaksOut) => trait switch
    {
        UnitTrait.StrongAgainst => $"strong against {EffectText.Name(unit.StrongAgainst[0])}",
        UnitTrait.StopsRiders => "stops riders",
        UnitTrait.BreaksOut => "breaks out",
        UnitTrait.HardToSee => "hard to see",
        UnitTrait.OftenCritical => "often critical",
        UnitTrait.Fast => isShooter ? "hard to catch" : "fast",
        // Longer lines make all cards wider, and then they do not fit on a large screen any more.
        UnitTrait.Slow => breaksOut ? "slow" : "but slow",
        UnitTrait.HeavyArmour => "heavy armour",
        UnitTrait.HitsHard => "hits hard",
        UnitTrait.StrongHandToHand => "good hand to hand",
        UnitTrait.WeakHandToHand => "weak hand to hand",
        UnitTrait.HeavyShots => "very heavy shots",
        UnitTrait.SeldomMisses => "hardly ever misses",
        UnitTrait.FewShots => "a few shots",
        UnitTrait.ShootsVeryFar => "shoots very far",
        UnitTrait.ShootsFar => "shoots far",
        UnitTrait.Shoots => "shoots",
        _ => First(trait, unit).ToLowerInvariant(),
    };
}
