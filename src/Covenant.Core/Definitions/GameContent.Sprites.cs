using Covenant.Core.Numerics;

namespace Covenant.Core.Definitions;

/// <content>Which pictures of a pack show whom.</content>
public sealed partial record GameContent
{
    /// <summary>
    /// The pictures that show somebody: those that were made for their armour, their way to fight, their weapon and their culture,
    /// as far as there are any, or else those for everybody. The version of a race that has none borrows those of the type that it
    /// comes from, in its own size. Before that a form asks the usual version of its race, and a branch its family. The captains of a
    /// faction are of its leading race, so they do the same as if it had versions of them. The game draws a figure for everyone who gets
    /// none, and a culture or a race can say that it would rather have one than borrow. See <see cref="PictureUse"/>.
    /// What somebody throws does not depend on their armour or on the way in which they fight. So a record without pictures of it, or
    /// without the place of the hand, leaves that to the next one that fits, and a pack says it once.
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
        bool isCaptain = IsCaptainOf(owner, unit);
        bool borrows = owner is null || !(unit.Conventional || isCaptain) || !Cultures.TryGetValue(owner.Culture, out CultureDef? people) || people.Pictures == PictureUse.Any;
        (string? race, string? type) = isCaptain ? (owner!.LeadingRace, unit.Id) : (unit.Race, unit.Type);
        string version = isCaptain ? Races[race!].VersionOf(unit.Id) : unit.Id;
        if (Find(version) is { } own)
        {
            return own;
        }

        if (race is null || type is null || type == version || Races[race].Pictures == PictureUse.Own)
        {
            return null;
        }

        string family = Races[race].Branch is { } branch ? Races[branch.Of].VersionOf(type) : type;
        foreach (string lender in (string[])[Races[race].VersionOf(type), family, type])
        {
            if (Find(lender) is { } borrowed)
            {
                // No unit is the version of a captain, so what one of the family looks like is not written down anywhere.
                LookDef before = Units.TryGetValue(lender, out UnitDef? lent) ? lent.Look ?? LookDef.Of(lent.Role) : Races[Races[race].Branch!.Of].LookOf(unit);
                return borrowed with { Width = Part(look.Size * (long)look.Girth, before.Size * (long)before.Girth), Height = Part(look.Size, before.Size) };
            }
        }

        return null;

        UnitPictures? Find(string id)
        {
            IEnumerable<SpriteDef> fitting = Fitting(id);
            return fitting.FirstOrDefault() is not { } best ? null
                : unit.Ranged is null ? new UnitPictures(best)
                : new UnitPictures(
                    best,
                    Shot: fitting.FirstOrDefault(sprites => sprites.Motions.Any(motion => motion.Action == SpriteAction.Shot)),
                    Hand: fitting.FirstOrDefault(sprites => sprites.Motions.Any(motion => motion.Action == SpriteAction.Shoot && motion.Views.Any(sheet => sheet.From is not null))));
        }

        // All that could show them, the best first. Armour and the way to fight matter more than the weapon, and that more than where
        // they come from. A bow or a javelin comes before the dagger beside it, because it is what one sees of them most of the time.
        IEnumerable<SpriteDef> Fitting(string id)
        {
            // Somebody else can really have the id that the version of a captain would have.
            if (isCaptain && id != unit.Id && Units.ContainsKey(id))
            {
                yield break;
            }

            // What was made for just this version of a race is no picture for everybody.
            bool isForAll = borrows || (id == version && type is not null && type != id);
            foreach ((Grip? holds, int? armour) in ways)
            {
                foreach (WeaponShape? weapon in (WeaponShape?[])[look.Shot, look.Weapon, null])
                {
                    foreach (string? culture in isForAll ? (string?[])[owner?.Culture, null] : [owner?.Culture])
                    {
                        if (Sprites.TryGetValue(new SpriteKey(id, culture, holds, weapon, armour), out SpriteDef? made))
                        {
                            yield return made;
                        }
                    }
                }
            }
        }

        static int Part(long now, long before) => (int)(now * FixedMath.Whole / before);
    }

    /// <summary>
    /// Whom the pictures with an id show: a unit, or the captains of those whom one race leads, like <c>base:dwarf-captain</c>. That
    /// is no unit, because captains are as strong in every race. A unit that has such an id is the only one whom they show. Null for nobody.
    /// </summary>
    public UnitDef? ShownAs(string id) => Units.GetValueOrDefault(id)
        ?? Units.Values.Where(unit => IsCaptain(unit) && Races.Values.Any(race => race.VersionOf(unit.Id) == id)).MinBy(unit => unit.Id, StringComparer.Ordinal);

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

    /// <summary>
    /// The pictures of a mount that goes on without its rider, and those of the body that falls from it. Those of the owner's culture
    /// come first. Both are as wide and as high as the two were together. If the pictures of the rider are for better armour, those of
    /// the body are too, as far as there are any.
    /// </summary>
    /// <param name="rider">What shows both of them until then.</param>
    /// <param name="owner">Whom they serve, or null for nobody.</param>
    /// <returns>Null if a pack has none for them.</returns>
    public (UnitPictures Mount, UnitPictures Body)? RiderlessOf(UnitPictures rider, FactionDef? owner)
    {
        return rider.Sprites.Riderless is { } parted && Find(parted.Mount, armour: 0) is { } mount && Find(parted.Rider, rider.Sprites.Armour ?? 0) is { } body
            ? (new UnitPictures(mount, rider.Width, rider.Height), new UnitPictures(body, rider.Width, rider.Height))
            : null;

        SpriteDef? Find(string id, int armour) => WaysToShow(grip: null, armour)
            .SelectMany(way => (string?[])[owner?.Culture, null], (way, culture) => Sprites.GetValueOrDefault(new SpriteKey(id, culture, Armour: way.Armour)))
            .FirstOrDefault(found => found is not null);
    }
}
