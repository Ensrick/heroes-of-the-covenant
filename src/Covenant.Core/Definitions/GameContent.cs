using System.Collections.Frozen;
using System.Runtime.CompilerServices;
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

    /// <summary>What champions can learn. Without any there are no skills, and nothing in the game speaks of them.</summary>
    public FrozenDictionary<string, SkillDef> Skills { get; init; } = FrozenDictionary<string, SkillDef>.Empty;

    /// <summary>Who those are who belong to nobody. Without any they are all just creatures. <see cref="Campaigns.Themes"/> finds the right one.</summary>
    public FrozenDictionary<string, ThemeDef> Themes { get; init; } = FrozenDictionary<string, ThemeDef>.Empty;

    /// <summary>What there is to say of whoever joins a player. Without any nobody says anything.</summary>
    public FrozenDictionary<string, RecruitWordsDef> RecruitWords { get; init; } = FrozenDictionary<string, RecruitWordsDef>.Empty;

    /// <summary>What has no sound here is silent.</summary>
    public required FrozenDictionary<SoundCue, SoundDef> Sounds { get; init; }

    /// <summary>
    /// What <see cref="RecruitsOf"/> says about every faction that somebody has asked about. The computer asks for each of its places before every
    /// step. A changed copy of a content or a faction is another one, and gets answers of its own.
    /// </summary>
    private static readonly ConditionalWeakTable<GameContent, ConditionalWeakTable<FactionDef, UnitDef[]>> Recruits = [];

    /// <summary>By whom they show. <see cref="PicturesOf"/> finds the right ones.</summary>
    public required FrozenDictionary<SpriteKey, SpriteDef> Sprites { get; init; }

    /// <summary>
    /// The version of a conventional type that the leading race of a faction has. Everyone else stays who they are, and so does
    /// whoever is the version of a race already.
    /// </summary>
    public string VersionFor(FactionDef faction, string unit) => VersionOf(faction.LeadingRace, unit, faction).Id;

    /// <summary>
    /// What somebody looks like who serves a faction, with the weapons that it has chosen, and the clothes and shields of its culture.
    /// Its captains are of its leading race, like its first army and its garrisons, and carry what its infantry carries. That
    /// can only be seen: they are as strong in every race, and with everything.
    /// </summary>
    /// <param name="owner">Null for nobody.</param>
    /// <param name="kit">What the squad carries instead of the usual things, or null.</param>
    /// <param name="faith">That of the squad. Null if it is that of the faction.</param>
    public LookDef LookOf(UnitDef unit, FactionDef? owner, Kit? kit = null, string? faith = null)
    {
        bool isCaptain = IsCaptainOf(owner, unit);
        faith ??= owner?.Faith;
        LookDef look = isCaptain ? Races[owner!.LeadingRace].LookOf(unit, KindOf(Races[owner.LeadingRace], faith))
            : unit.Race is { } race ? Races[race].Colored(unit, unit.Look ?? LookDef.Of(unit.Role), KindOf(Races[race], faith))
            : unit.Look ?? LookDef.Of(unit.Role);
        look = kit is null ? look : look with { Weapon = kit.Weapon ?? look.Weapon, Craft = BestOf(unit, kit), Blessing = MostEnchantedOf(unit, kit) };
        look = GlowOf(owner, unit, look, kit) is { } glow ? look with { Glow = glow } : look;
        CultureStyle style = owner is null ? default : StyleOf(owner.Culture, faith);
        look = style.Dress is { } dress && (unit.Conventional || isCaptain) ? look with { Dress = dress } : look;
        Grip? grip = unit.GripFor(owner, kit) ?? (isCaptain && HasChoice(unit) ? owner!.Grip : null);
        if (grip == Grip.BothHands)
        {
            return look with { Shield = ShieldShape.None, Great = true };
        }

        if (grip is null && (owner is null || !(unit.Conventional || isCaptain) || look.Shield == ShieldShape.None))
        {
            return look;
        }

        // Whoever fights behind a shield has one to see, whatever the unit file says about its look.
        ShieldShape usual = look.Shield == ShieldShape.None ? ShieldShape.Round : look.Shield;
        return look with { Shield = style.Shield ?? usual, Great = false };
    }

    private static bool IsCaptainOf(FactionDef? owner, UnitDef unit) => owner is not null && IsCaptain(unit);

    /// <summary>Whether somebody is of the leading race of whoever they serve.</summary>
    private static bool IsCaptain(UnitDef unit) => unit is { Role: UnitRole.Champion, Race: null };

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

    /// <summary>
    /// Everyone whom a faction can recruit. Those for whom less has to be built come first, then the cheaper ones. Whoever takes the place of
    /// somebody else, see <see cref="UnitDef.Replaces"/>, is here instead of them. No other place knows about that, so all others only ask here.
    /// </summary>
    public IReadOnlyList<UnitDef> RecruitsOf(FactionDef faction) => Recruits.GetValue(this, _ => []).GetValue(faction, FindRecruits);

    private UnitDef[] FindRecruits(FactionDef faction)
    {
        UnitDef[] all = [.. Units.Values.Where(unit => unit is { Race: { } race, Type: { } type } ? faction.Races.Contains(race) && VersionOf(race, type, faction).Id == unit.Id : unit.IsFor(faction))];
        string[] replaced = [.. all.Select(unit => unit.Replaces).OfType<string>()];
        return
        [
            .. all.Where(unit => !replaced.Contains(unit.Type ?? unit.Id)).OrderBy(unit => unit.District is not null).ThenBy(unit => unit.Elite)
                .ThenBy(unit => TierOf(unit.Building)).ThenBy(unit => unit.Price).ThenBy(unit => unit.Id, StringComparer.Ordinal),
        ];
    }

    /// <summary>Those of them who are neither troops of the people nor captains, in the same order.</summary>
    public IReadOnlyList<UnitDef> CreaturesOf(FactionDef faction) => [.. RecruitsOf(faction).Where(unit => !IsOfThePeople(unit) && unit.Role != UnitRole.Champion)];

    /// <summary>Whether somebody belongs to the troops that every people has, or takes the place of one of them. All others are creatures, outsiders and captains.</summary>
    public bool IsOfThePeople(UnitDef unit) => unit.Conventional || (unit.Replaces is { } place && Units[place].Conventional);

    /// <summary>All spells of a faith, in the same order.</summary>
    public IReadOnlyList<SpellDef> SpellsOf(string faith) =>
        [.. Spells.Values.Where(spell => spell.Faiths.Contains(faith))
            .OrderBy(spell => TierOf(spell.Building)).ThenBy(spell => spell.Mana).ThenBy(spell => spell.Id, StringComparer.Ordinal)];

    /// <summary>
    /// What a unit is good for, compared with all others whom a player can have. See <see cref="UnitTraits"/>. The versions that
    /// races have of a type do not count, or conventional troops would be there many times. The type itself belongs to the race
    /// without traits. Whoever only lives in lairs does not count either, and neither do elite squads. Otherwise every new one of them would
    /// change what the cards of ordinary troops say.
    /// </summary>
    public IReadOnlyList<UnitTrait> TraitsOf(UnitDef unit)
    {
        HashSet<string> first = [.. Faiths.Values.Select(faith => faith.StartingArmy).Append(Rules.StartingArmy).OfType<IReadOnlyList<SquadSpec>>().SelectMany(army => army).Select(squad => squad.Unit)];
        return new UnitTraits(
            Units.Values.Where(other => !other.Elite && (other.Race is { } race ? Races[race].Traits is null : other.Follows is not null || other.Mercenary || first.Contains(other.Id))), Rules).Of(unit);
    }

    /// <summary>Whom a faction starts with, before its leading race takes the places of the conventional troops.</summary>
    public IReadOnlyList<SquadSpec> StartingArmyOf(FactionDef faction) => Faiths[faction.Faith].StartingArmy ?? Rules.StartingArmy;

    /// <summary>
    /// What the people of a faction resist by its faith, element by element, in basis points. Each element of it counts for itself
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

    /// <summary>Sorted by id, and with those races that a new game gives them, see <see cref="AsPlayed"/>.</summary>
    public IReadOnlyList<FactionDef> ReadyMadeFactions() => [.. Factions.Values.OrderBy(faction => faction.Id, StringComparer.Ordinal).Select(AsPlayed)];

    private int TierOf(string? building) => building is null ? 0 : Buildings[building].Tier;
}
