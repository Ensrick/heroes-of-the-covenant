using Covenant.Core.Numerics;

namespace Covenant.Core.Definitions;

/// <content>Which pictures of a pack show whom.</content>
public sealed partial record GameContent
{
    /// <summary>
    /// The pictures that show somebody: those that were made for their way to fight, their weapon and their culture, as far as
    /// there are any, or else those for everybody. The version of a race that has none borrows those of the type that it comes
    /// from, in its own size. Before that a form asks the usual version of its race, and a branch its family. The captains of a
    /// faction have the size of its leading race. The game draws a figure for everyone who gets none, and a culture or a race can say
    /// that it would rather have one than borrow. See <see cref="PictureUse"/>.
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
        bool borrows = owner is null || !(unit.Conventional || IsCaptainOf(owner, unit)) || !Cultures.TryGetValue(owner.Culture, out CultureDef? culture) || culture.Pictures == PictureUse.Any;
        if (Find(unit.Id) is { } own)
        {
            // A captain has no pictures of their race, so they are only drawn as large as its people are.
            return IsCaptainOf(owner, unit) && Races[owner!.LeadingRace].Traits is { } traits
                ? new UnitPictures(own, FixedMath.ApplyBasisPoints(traits.Size, traits.Girth), traits.Size)
                : new UnitPictures(own);
        }

        if (unit is not { Race: { } race, Type: { } type } || type == unit.Id || Races[race].Pictures == PictureUse.Own)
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

        // How somebody fights matters more than with what, and that more than where they come from. A bow or a javelin comes before
        // the dagger beside it, because it is what one sees of them most of the time.
        SpriteDef? Find(string id)
        {
            // What was made for just this version of a race is no picture for everybody.
            bool isForAll = borrows || (id == unit.Id && unit.Type is { } from && from != id);
            foreach (Grip? holds in (ReadOnlySpan<Grip?>)[grip, null])
            {
                foreach (WeaponShape? weapon in (ReadOnlySpan<WeaponShape?>)[look.Shot, look.Weapon, null])
                {
                    if (Sprites.TryGetValue(new SpriteKey(id, owner?.Culture, holds, weapon), out SpriteDef? made) || (isForAll && Sprites.TryGetValue(new SpriteKey(id, null, holds, weapon), out made)))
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
    /// The pictures of a mount that goes on without its rider, and those of the body that falls from it. Those of the owner's culture
    /// come first. Both are as wide and as high as the two were together.
    /// </summary>
    /// <param name="rider">What shows both of them until then.</param>
    /// <param name="owner">Whom they serve, or null for nobody.</param>
    /// <returns>Null if a pack has none for them.</returns>
    public (UnitPictures Mount, UnitPictures Body)? RiderlessOf(UnitPictures rider, FactionDef? owner)
    {
        return rider.Sprites.Riderless is { } parted && Find(parted.Mount) is { } mount && Find(parted.Rider) is { } body
            ? (rider with { Sprites = mount }, rider with { Sprites = body })
            : null;

        SpriteDef? Find(string id) => Sprites.GetValueOrDefault(new SpriteKey(id, owner?.Culture)) ?? Sprites.GetValueOrDefault(new SpriteKey(id));
    }
}
