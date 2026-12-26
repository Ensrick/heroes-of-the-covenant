using System.Collections.Frozen;

namespace Covenant.Core.Definitions;

/// <summary>Switches that only exist on a trial branch, to find out why creatures win campaigns. No rule of the game.</summary>
public sealed record TrialRules
{
    /// <summary>1: a creature takes a follower in towns and villages.</summary>
    public int CreatureFollowers { get; init; }

    /// <summary>1: a creature takes a follower at a temple as well.</summary>
    public int TempleFollowers { get; init; }

    /// <summary>0: nobody is called to a temple.</summary>
    public int TempleCalls { get; init; } = 1;

    /// <summary>What creatures need every turn, in basis points of the usual.</summary>
    public int CreatureNeeds { get; init; } = 10000;

    /// <summary>1: creatures need what soldiers of their price need.</summary>
    public int SoldierNeeds { get; init; }

    /// <summary>What creatures heal by rest, in basis points of the usual.</summary>
    public int CreatureRest { get; init; } = 10000;

    /// <summary>What everybody but champions heals by rest, in basis points of the usual.</summary>
    public int SquadRest { get; init; } = 10000;

    /// <summary>What champions heal by rest, in basis points of the usual.</summary>
    public int HeroRest { get; init; } = 10000;

    /// <summary>0: captains spare no champion who is hurt, neither behind the others nor by leaving the field sooner than others.</summary>
    public int HeroFlee { get; init; } = 1;

    /// <summary>
    /// Every champion who joins costs this share of the price more for each champion of the realm who marches already, in basis points.
    /// The lord does not count. It changes no strength.
    /// </summary>
    public int HeroStep { get; init; }

    /// <summary>What creatures learn, in basis points of the usual.</summary>
    public int CreatureLearning { get; init; } = 10000;

    /// <summary>0: no mage joins anybody.</summary>
    public int Mages { get; init; } = 1;

    /// <summary>The mana of a mage, or -1 for the usual.</summary>
    public int MageMana { get; init; } = -1;

    /// <summary>0: mages do not tend the wounded.</summary>
    public int MageTends { get; init; } = 1;

    /// <summary>Health that a mage gives back for every mana that is left, or -1 for the usual.</summary>
    public int Tends { get; init; } = -1;

    /// <summary>0: mages do not tend creatures.</summary>
    public int TendsCreatures { get; init; } = 1;

    /// <summary>1: those who cast share the mana that buildings lend.</summary>
    public int LentShared { get; init; }

    /// <summary>The price of a mage in the content, or 0 for the usual.</summary>
    public int MagePrice { get; init; }

    /// <summary>The same for a warrior.</summary>
    public int WarriorPrice { get; init; }

    /// <summary>The same for a rogue.</summary>
    public int RoguePrice { get; init; }

    /// <summary>What spells do to champions, in basis points of the usual damage.</summary>
    public int SpellsOnHeroes { get; init; } = 10000;

    /// <summary>The same for creatures.</summary>
    public int SpellsOnCreatures { get; init; } = 10000;

    /// <summary>The same for soldiers.</summary>
    public int SpellsOnSoldiers { get; init; } = 10000;

    /// <summary>What captains count the damage of a spell for that hurts a champion, in basis points. It only changes whom they choose.</summary>
    public int SpellsAtHeroes { get; init; } = 10000;

    /// <summary>The mana that comes back every turn, or 0 for all of it.</summary>
    public int ManaPerTurn { get; init; }

    /// <summary>0: nobody resists anything, and nobody is hurt more than others by the element that is the opposite of their own.</summary>
    public int Resistances { get; init; } = 1;

    /// <summary>What every spell costs, in basis points of the usual mana.</summary>
    public int SpellMana { get; init; } = 10000;

    /// <summary>0: mages have no ward.</summary>
    public int MageWard { get; init; } = 1;

    /// <summary>Gold for a mage who joins or comes back, or 0 for the price. It changes no strength.</summary>
    public int MageGold { get; init; }

    /// <summary>Gold for a warrior who joins or comes back, or 0 for the price.</summary>
    public int WarriorGold { get; init; }

    /// <summary>Gold for a rogue who joins or comes back, or 0 for the price.</summary>
    public int RogueGold { get; init; }

    /// <summary>
    /// Every champion who joins or comes back costs this share of what a new one adds to the strength of an army, in basis points: the
    /// price with the abilities and the own mana. 0 for the price alone. It changes no strength.
    /// </summary>
    public int StrengthGold { get; init; }

    /// <summary>Crystal that every champion needs in a turn, or -1 for the usual.</summary>
    public int HeroCrystal { get; init; } = -1;

    /// <summary>
    /// Crystal that every champion needs in a turn as a share of the price, in basis points, or -1 for the usual. Everybody else needs
    /// about 500, see the page about the economy.
    /// </summary>
    public int HeroNeeds { get; init; } = -1;

    /// <summary>The mana that the tower lends, or -1 for the usual.</summary>
    public int TowerMana { get; init; } = -1;

    /// <summary>Squads of creatures that a realm can call in a turn. 0 for any number, -1 for one for each circle.</summary>
    public int CallsPerTurn { get; init; }

    /// <summary>What a creature costs who is called, in basis points of the price. It changes no strength.</summary>
    public int CreatureGold { get; init; } = 10000;

    /// <summary>0: no champion has any ability.</summary>
    public int Abilities { get; init; } = 1;

    /// <summary>0: nobody has or learns any skill.</summary>
    public int HeroSkills { get; init; } = 1;

    /// <summary>0: nobody knows any spell.</summary>
    public int Spells { get; init; } = 1;

    /// <summary>0: a hero who stays in a town teaches nobody.</summary>
    public int HeroTeaches { get; init; } = 1;

    /// <summary>1: soldiers take no follower either.</summary>
    public int FreeSoldiers { get; init; }

    /// <summary>1: heroes take no follower.</summary>
    public int FreeHeroes { get; init; }

    /// <summary>Champions of the same kind that a player can have join. 0 for any number.</summary>
    public int MostMages { get; init; }

    /// <summary>How often a computer that recruits at random wants a hero and not a squad, in basis points. -1: every unit has one lot.</summary>
    public int HeroLots { get; init; } = -1;

    /// <summary>1: a mage only joins where there is a library, and not wherever there is a tower. 2: where there is a larger one.</summary>
    public int MageBuilding { get; init; }

    /// <summary>A computer that can have a mage takes no lots before it has so many of them, and saves its gold for them.</summary>
    public int MageWish { get; init; }

    /// <summary>The same for warriors.</summary>
    public int WarriorWish { get; init; }

    /// <summary>The same for rogues.</summary>
    public int RogueWish { get; init; }

    /// <summary>Crystal that a mage needs every turn, or -1 for the usual.</summary>
    public int MageCrystal { get; init; } = -1;
}

/// <content>The content as the switches change it.</content>
public sealed partial record GameContent
{
    public GameContent WithTrials()
    {
        TrialRules trials = Rules.Trials;
        return this with
        {
            Rules = trials.Resistances != 0 ? Rules : Rules with { Resistance = Rules.Resistance with { PerElement = 0 } },
            Units = Units.ToFrozenDictionary(unit => unit.Key, unit => Tried(unit.Value, trials)),
            Buildings = trials.TowerMana < 0 ? Buildings : Buildings.ToFrozenDictionary(building => building.Key, building => building.Value.Id == "base:mages-tower" ? building.Value with { Mana = trials.TowerMana } : building.Value),
            Skills = trials.HeroSkills == 0 ? FrozenDictionary<string, SkillDef>.Empty : Skills,
            Spells = trials.Spells == 0 ? FrozenDictionary<string, SpellDef>.Empty
                : trials.SpellMana == 10000 ? Spells : Spells.ToFrozenDictionary(spell => spell.Key, spell => spell.Value with { Mana = spell.Value.Mana * trials.SpellMana / 10000 }),
            Abilities = trials.Abilities == 0 ? FrozenDictionary<string, AbilityDef>.Empty
                : Abilities.Where(ability => (trials.MageTends != 0 || ability.Value.Tends == 0) && (trials.MageWard != 0 || ability.Key != "base:ward")).ToFrozenDictionary(ability => ability.Key, ability => trials.Tends >= 0 && ability.Value.Tends > 0 ? ability.Value with { Tends = trials.Tends } : ability.Value),
        };
    }

    private static UnitDef Tried(UnitDef unit, TrialRules trials)
    {
        UnitDef tried = Priced(unit, trials);
        return unit.Role == UnitRole.Champion && trials.HeroNeeds >= 0 ? tried with { Needs = new Goods(Crystal: ((tried.Price * trials.HeroNeeds) + 5000) / 10000) } : tried;
    }

    private static UnitDef Priced(UnitDef unit, TrialRules trials)
    {
        if (unit.Role == UnitRole.Creature)
        {
            Goods needs = trials.SoldierNeeds != 0 ? new Goods(Food: 4, Drink: 4, Armaments: Math.Max(2, (unit.Price / 20) - 4))
                : unit.Needs.Each(amount => (int)(((long)amount * trials.CreatureNeeds + 5000) / 10000));
            return unit with { Needs = needs, Learning = unit.Learning * trials.CreatureLearning / 10000, TakesFollower = unit.TakesFollower || trials.CreatureFollowers != 0 || trials.TempleFollowers != 0 };
        }

        if (unit.Id == "base:mage")
        {
            return unit with
            {
                Follows = trials.Mages == 0 ? null : unit.Follows,
                Mana = trials.MageMana < 0 ? unit.Mana : trials.MageMana,
                TakesFollower = trials.FreeHeroes == 0,
                Price = trials.MagePrice > 0 ? trials.MagePrice : unit.Price,
                Needs = trials.MageCrystal >= 0 ? new Goods(Crystal: trials.MageCrystal) : trials.HeroCrystal >= 0 ? new Goods(Crystal: trials.HeroCrystal) : unit.Needs,
            };
        }

        if (unit.Role == UnitRole.Champion && trials.HeroCrystal >= 0)
        {
            unit = unit with { Needs = new Goods(Crystal: trials.HeroCrystal) };
        }

        unit = unit.Id == "base:warrior" && trials.WarriorPrice > 0 ? unit with { Price = trials.WarriorPrice }
            : unit.Id == "base:rogue" && trials.RoguePrice > 0 ? unit with { Price = trials.RoguePrice }
            : unit;
        return unit.Role == UnitRole.Champion ? unit with { TakesFollower = trials.FreeHeroes == 0 } : unit with { TakesFollower = trials.FreeSoldiers == 0 };
    }
}
