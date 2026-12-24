using Covenant.Core.Numerics;

namespace Covenant.Core.Definitions;

/// <content>Which pictures of a pack show whom.</content>
public sealed partial record GameContent
{
    /// <summary>
    /// The pictures that show somebody: those that were made for their armour, their way to fight, their weapon and their culture,
    /// as far as there are any, or else those for everybody. The version of a race that has none borrows those of the type that it
    /// comes from, in its own size. Before that a form asks the usual version of its race, and a branch its family. The captains of a
    /// faction have the size of its leading race. The game draws a figure for everyone who gets none.
    /// </summary>
    /// <param name="owner">Whom they serve, or null for nobody.</param>
    /// <param name="kit">What the squad carries instead of the usual things, or null.</param>
    public UnitPictures? PicturesOf(UnitDef unit, FactionDef? owner, Kit? kit = null)
    {
        if (Sprites.Count == 0)
        {
            return null;
        }

        LookDef look = LookOf(unit, owner, kit);
        Grip? grip = unit.GripFor(owner, kit) ?? (HasChoice(unit) ? owner?.Grip : null);
        (Grip? Holds, int? Armour)[] ways = [.. WaysToShow(grip, Uses(unit, GearKind.Armour) ? kit?.StepsOf(GearKind.Armour) ?? 0 : 0)];
        if (Find(unit.Id) is { } own)
        {
            // A captain has no pictures of their race, so they are only drawn as large as its people are.
            return IsCaptainOf(owner, unit) && Races[owner!.LeadingRace].Traits is { } traits
                ? new UnitPictures(own, FixedMath.ApplyBasisPoints(traits.Size, traits.Girth), traits.Size)
                : new UnitPictures(own);
        }

        if (unit is not { Race: { } race, Type: { } type } || type == unit.Id)
        {
            return null;
        }

        string family = Races[race].Branch is { } branch ? Races[branch.Of].VersionOf(type) : type;
        foreach (string lender in (string[])[Races[race].VersionOf(type), family, type])
        {
            if (Find(lender) is { } borrowed)
            {
                LookDef before = Units[lender].Look ?? LookDef.Of(Units[lender].Role);
                return new UnitPictures(borrowed, Part(look.Size * (long)look.Girth, before.Size * (long)before.Girth), Part(look.Size, before.Size));
            }
        }

        return null;

        // Armour and the way to fight matter more than the weapon, and that more than where they come from. A bow or a javelin comes
        // before the dagger beside it, because it is what one sees of them most of the time.
        SpriteDef? Find(string id)
        {
            foreach ((Grip? holds, int? armour) in ways)
            {
                foreach (WeaponShape? weapon in (ReadOnlySpan<WeaponShape?>)[look.Shot, look.Weapon, null])
                {
                    if (Sprites.TryGetValue(new SpriteKey(id, owner?.Culture, holds, weapon, armour), out SpriteDef? made)
                        || Sprites.TryGetValue(new SpriteKey(id, null, holds, weapon, armour), out made))
                    {
                        return made;
                    }
                }
            }

            return null;
        }

        static int Part(long now, long before) => (int)(now * FixedMath.Whole / before);
    }

    /// <summary>
    /// For which way to fight and from which step of armour on somebody looks for pictures, the best first. Whoever has better armour
    /// looks like it, whatever they hold. But whoever fights with both hands first looks for pictures of both hands, because all
    /// others may show a shield.
    /// </summary>
    /// <param name="grip">How they fight. Null for whoever has no choice.</param>
    /// <param name="armour">How well their armour is made.</param>
    private static IEnumerable<(Grip? Holds, int? Armour)> WaysToShow(Grip? grip, int armour)
    {
        Grip?[] grips = grip is null ? [null] : [grip, null];
        int?[] steps = [.. Enumerable.Range(0, Math.Max(0, armour)).Select(below => (int?)(armour - below)), null];
        return grip == Grip.BothHands ? grips.SelectMany(holds => steps.Select(step => (holds, step))) : steps.SelectMany(step => grips.Select(holds => (holds, step)));
    }
}
