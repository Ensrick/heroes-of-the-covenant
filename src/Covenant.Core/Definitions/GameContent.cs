using System.Collections.Frozen;
using Covenant.Core.Numerics;

namespace Covenant.Core.Definitions;

/// <summary>
/// Everything loaded from content folders, checked and ready to use. Look records up by id. The order of
/// the dictionaries is not fixed: sort by id before iterating in a rule.
/// </summary>
public sealed partial record GameContent
{
    public required GameRules Rules { get; init; }

    public required FrozenDictionary<string, ElementDef> Elements { get; init; }

    public required FrozenDictionary<string, FaithDef> Faiths { get; init; }

    public required FrozenDictionary<string, CultureDef> Cultures { get; init; }

    public required FrozenDictionary<string, RaceDef> Races { get; init; }

    /// <summary>Ready-made factions. Maps and saves carry their own copy, so a faction does not have to be listed here.</summary>
    public required FrozenDictionary<string, FactionDef> Factions { get; init; }

    public required FrozenDictionary<string, TerrainDef> Terrains { get; init; }

    public required FrozenDictionary<string, UnitDef> Units { get; init; }

    public required FrozenDictionary<string, PlaceDef> Places { get; init; }

    public required FrozenDictionary<string, LandscapeDef> Landscapes { get; init; }

    public required FrozenDictionary<string, DistrictDef> Districts { get; init; }

    public required FrozenDictionary<string, BuildingDef> Buildings { get; init; }

    public required FrozenDictionary<string, SpellDef> Spells { get; init; }

    public required FrozenDictionary<string, ArtifactDef> Artifacts { get; init; }

    /// <summary>What has no sound here is silent.</summary>
    public required FrozenDictionary<SoundCue, SoundDef> Sounds { get; init; }

    /// <summary>By the id of the unit, and that of the culture if they are only for that one. <see cref="PicturesOf"/> finds the right ones.</summary>
    public required FrozenDictionary<(string Unit, string? Culture), SpriteDef> Sprites { get; init; }

    /// <summary>The version of a conventional type that the leading race of a faction has. Everyone else stays who they are.</summary>
    public string VersionFor(FactionDef faction, string unit) => Units[unit].Conventional ? Races[faction.LeadingRace].VersionOf(unit) : unit;

    /// <summary>
    /// The pictures that show a unit: those that were made for its people, or else for everybody. The version of a race that has
    /// none borrows those of the type that it comes from, in its own size. The game draws a figure for everyone who gets none.
    /// </summary>
    /// <param name="culture">Id of the <see cref="CultureDef"/> of its people, or null if it belongs to nobody.</param>
    public UnitPictures? PicturesOf(UnitDef unit, string? culture)
    {
        if (Sprites.Count == 0)
        {
            return null;
        }

        if (Find(unit.Id) is { } own)
        {
            return new UnitPictures(own);
        }

        if (unit.Race is null || Units.Values.FirstOrDefault(type => type.Conventional && type.Id != unit.Id && Races[unit.Race].VersionOf(type.Id) == unit.Id) is not { } type
            || Find(type.Id) is not { } borrowed)
        {
            return null;
        }

        (LookDef look, LookDef before) = (unit.Look ?? LookDef.Of(unit.Role), type.Look ?? LookDef.Of(type.Role));
        return new UnitPictures(borrowed, Part(look.Size * (long)look.Girth, before.Size * (long)before.Girth), Part(look.Size, before.Size));

        SpriteDef? Find(string id) => culture is not null && Sprites.TryGetValue((id, culture), out SpriteDef? made) ? made : Sprites.GetValueOrDefault((id, null));

        static int Part(long now, long before) => (int)(now * FixedMath.Whole / before);
    }

    /// <summary>The same for somebody who serves a faction. Its captains have the size of its leading race, see <see cref="LookOf"/>.</summary>
    /// <param name="owner">Null for nobody.</param>
    public UnitPictures? PicturesOf(UnitDef unit, FactionDef? owner)
    {
        UnitPictures? pictures = PicturesOf(unit, owner?.Culture);
        return pictures is { } usual && IsCaptainOf(owner, unit) && Races[owner!.LeadingRace].Traits is { } traits
            ? usual with { Width = FixedMath.ApplyBasisPoints(FixedMath.ApplyBasisPoints(usual.Width, traits.Size), traits.Girth), Height = FixedMath.ApplyBasisPoints(usual.Height, traits.Size) }
            : pictures;
    }

    /// <summary>
    /// What somebody looks like who serves a faction, with the weapons that it has chosen and shields as its culture makes them.
    /// Its captains are of its leading race, like its first army and its garrisons, and carry what its infantry carries. That
    /// can only be seen: they are as strong in every race, and with everything.
    /// </summary>
    /// <param name="owner">Null for nobody.</param>
    public LookDef LookOf(UnitDef unit, FactionDef? owner)
    {
        bool isCaptain = IsCaptainOf(owner, unit);
        LookDef look = isCaptain ? Races[owner!.LeadingRace].LookOf(unit) : unit.Look ?? LookDef.Of(unit.Role);
        if (owner is null || !(unit.Conventional || isCaptain))
        {
            return look;
        }

        bool hasChoice = unit.GripFor(owner) is not null || (isCaptain && look.Weapon.HasFamily());
        ShieldShape shield = Cultures[owner.Culture].Shield ?? (look.Shield == ShieldShape.None ? ShieldShape.Round : look.Shield);
        return hasChoice && owner.Grip == Grip.BothHands ? look with { Shield = ShieldShape.None, Great = true }
            : hasChoice || look.Shield != ShieldShape.None ? look with { Shield = shield }
            : look;
    }

    private static bool IsCaptainOf(FactionDef? owner, UnitDef unit) => owner is not null && unit is { Role: UnitRole.Champion, Race: null };

    /// <summary>The faith that joins these two elements, in any order. Null if there is none.</summary>
    public FaithDef? FaithOf(string one, string other) => Faiths.Values.FirstOrDefault(faith => faith.Joins(one, other));

    /// <summary>What people of one faith make of a ruler of another. It is the same the other way round.</summary>
    /// <param name="people">Id of a <see cref="FaithDef"/>, like the other one.</param>
    public Attitude AttitudeOf(string people, string ruler)
    {
        IReadOnlyList<string> elements = Faiths[people].Elements;
        IReadOnlyList<string> others = Faiths[ruler].Elements;
        bool isShared = elements.Any(others.Contains);
        bool isOpposed = elements.Any(element => others.Contains(Elements[element].Opposes));

        // Even a faith that joins opposites is at home with itself.
        return people == ruler || (isShared && !isOpposed) ? Attitude.Loyal
            : isShared ? Attitude.Wary
            : isOpposed ? Attitude.Hostile
            : Attitude.Distant;
    }

    /// <summary>Everyone whom a faction can recruit. Those for whom less has to be built come first, then the cheaper ones.</summary>
    public IReadOnlyList<UnitDef> RecruitsOf(FactionDef faction) =>
        [.. Units.Values.Where(unit => unit.IsFor(faction))
            .OrderBy(unit => unit.District is not null).ThenBy(unit => TierOf(unit.Building)).ThenBy(unit => unit.Price).ThenBy(unit => unit.Id, StringComparer.Ordinal)];

    /// <summary>Those of them who are neither troops of a race nor captains, in the same order.</summary>
    public IReadOnlyList<UnitDef> CreaturesOf(FactionDef faction) => [.. RecruitsOf(faction).Where(unit => !unit.Conventional && unit.Role != UnitRole.Champion)];

    /// <summary>All spells of a faith, in the same order.</summary>
    public IReadOnlyList<SpellDef> SpellsOf(string faith) =>
        [.. Spells.Values.Where(spell => spell.Faiths.Contains(faith))
            .OrderBy(spell => TierOf(spell.Building)).ThenBy(spell => spell.Mana).ThenBy(spell => spell.Id, StringComparer.Ordinal)];

    /// <summary>A building and everything that has to stand before it, the first one first.</summary>
    public IReadOnlyList<BuildingDef> WayTo(BuildingDef building) => building.After is { } before ? [.. WayTo(Buildings[before]), building] : [building];

    /// <summary>
    /// What a building is for. It comes from what the content says about the building itself, those it extends and those that
    /// extend it, so it is the same for every owner, and no other building of a pack changes it.
    /// </summary>
    public BuildingUse UseOf(BuildingDef building)
    {
        IReadOnlyList<BuildingDef> way = WayTo(building);
        BuildingDef branch = way[Math.Min(1, way.Count - 1)];
        return way[0].Training > 0 ? BuildingUse.Practice
            : Units.Values.Any(unit => unit.Role == UnitRole.Cavalry && IsPartOf(unit.Building, way[0])) ? BuildingUse.Horses
            : Spells.Values.Any(spell => IsPartOf(spell.Building, branch)) ? BuildingUse.Spells
            : BuildingUse.Other;

        bool IsPartOf(string? id, BuildingDef start) => id is not null && WayTo(Buildings[id]).Contains(start);
    }

    /// <summary>
    /// What a unit is good for, compared with all others here. See <see cref="UnitTraits"/>. The versions that races have of a
    /// type do not count, or conventional troops would be there many times. The type itself belongs to the race without traits.
    /// </summary>
    public IReadOnlyList<UnitTrait> TraitsOf(UnitDef unit) => new UnitTraits(Units.Values.Where(other => other.Race is not { } race || Races[race].Traits is null)).Of(unit);

    /// <summary>Whom a faction starts with, before its leading race takes the places of the conventional troops.</summary>
    public IReadOnlyList<SquadSpec> StartingArmyOf(FactionDef faction) => Faiths[faction.Faith].StartingArmy ?? Rules.StartingArmy;

    /// <summary>
    /// What the people of a faction resist, element by element, in basis points. Each element of their faith counts for itself
    /// and against its opposite, so opposites cancel out. Elements that are not named are not resisted.
    /// </summary>
    public IReadOnlyDictionary<string, int> ResistanceOf(FactionDef faction)
    {
        Dictionary<string, int> sums = [];
        foreach (string element in Faiths[faction.Faith].Elements)
        {
            sums[element] = sums.GetValueOrDefault(element) + Rules.Resistance.PerElement;
            string opposite = Elements[element].Opposes;
            sums[opposite] = sums.GetValueOrDefault(opposite) - Rules.Resistance.PerElement;
        }

        return sums.ToDictionary(pair => pair.Key, pair => Math.Min(pair.Value, Rules.Resistance.Most), StringComparer.Ordinal);
    }

    /// <summary>
    /// What the culture and the races of a faction change in battle about one of its squads. That only concerns conventional
    /// troops, and what further picks of a race change only its own.
    /// </summary>
    public IReadOnlyList<SquadChange> ChangesOf(FactionDef faction, UnitDef unit)
    {
        if (!unit.Conventional)
        {
            return [];
        }

        int further = faction.Races.Count(race => race == unit.Race) - 1;
        return
        [
            .. (Cultures[faction.Culture].Customs ?? []).Where(custom => custom.Role is null || custom.Role == unit.Role).Select(custom => custom.Change),
            .. further > 0 && Races[unit.Race!].Deeper is { } deeper ? (SquadChange[])[deeper[further - 1]] : [],
        ];
    }

    /// <summary>Sorted by id.</summary>
    public IReadOnlyList<FactionDef> ReadyMadeFactions() => [.. Factions.Values.OrderBy(faction => faction.Id, StringComparer.Ordinal)];

    private int TierOf(string? building) => building is null ? 0 : Buildings[building].Tier;
}
