using Covenant.Core.Balance;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Battles;

/// <content>
/// A caster walks until the target is in range and then stands until the spell is done. Nothing is lost before that:
/// a new order ends the attempt, and whoever is knocked down starts again. Afterwards it goes on with what it was told before.
/// </content>
public sealed partial class Battle
{
    private readonly List<(BattleSquad Caster, SpellDef Spell, BattleSquad Target)> _casts = [];

    /// <summary>Whether a squad knows a spell, has the mana for it, and can cast it on another one, however far away that is. Nobody casts out of hiding.</summary>
    public bool CanCast(BattleSquad caster, int spell, int target) =>
        spell >= 0 && spell < caster.Spells.Count
            && caster.Mana >= caster.Spells[spell].Mana
            && !caster.IsHidden
            && CanFind(caster, target)
            && (_squads[target].Side == caster.Side) == (caster.Spells[spell].Target == SpellTarget.Friend);

    /// <summary>Everyone whom a spell reaches when it is cast on this squad.</summary>
    public IEnumerable<BattleSquad> AffectedBy(SpellDef spell, BattleSquad target)
    {
        BattlePoint centre = target.Centre;
        return _squads.Where(squad => squad == target
            || (squad.Side == target.Side && squad.IsActive && squad.Centre.SquaredDistanceTo(centre) <= (long)spell.Radius * spell.Radius && spell.Radius > 0));
    }

    /// <summary>Damage or healing of a spell, which grows with the level of the caster.</summary>
    public int StrengthOf(BattleSquad caster, int value) => Combat.AtLevel(_rules, caster.Unit, value, caster.Level);

    /// <summary>What is left of something harmful about a spell, after the resistance of the squad that it affects.</summary>
    public static int Resisted(int value, SpellDef spell, BattleSquad squad) => FixedMath.ApplyBasisPoints(value, FixedMath.Whole - squad.ResistanceTo(spell.Element));

    /// <summary>Trial: the damage of a spell, which can be less or more against champions and creatures.</summary>
    public int HurtBy(BattleSquad caster, SpellDef spell, BattleSquad victim) => FixedMath.ApplyBasisPoints(Resisted(StrengthOf(caster, spell.Damage), spell, victim), victim.Unit.Role switch
    {
        UnitRole.Champion => _rules.Trials.SpellsOnHeroes,
        UnitRole.Creature => _rules.Trials.SpellsOnCreatures,
        _ => _rules.Trials.SpellsOnSoldiers,
    });

    /// <summary>Trial: see <see cref="TrialRules.HeroFlee"/>.</summary>
    public bool SparesHeroes => _rules.Trials.HeroFlee != 0;

    /// <summary>Trial: see <see cref="TrialRules.SpellsAtHeroes"/>.</summary>
    public int SpellsAtHeroes => _rules.Trials.SpellsAtHeroes;

    /// <summary>For how long a spell changes a squad. What weakens it ends the sooner, the more it resists.</summary>
    public static int DurationOf(SpellDef spell, BattleSquad squad) => spell.Target == SpellTarget.Foe ? Resisted(spell.DurationMs, spell, squad) : spell.DurationMs;

    /// <summary>Whether a spell reaches a squad from where the caster stands now.</summary>
    public static bool IsInReach(BattleSquad caster, SpellDef spell, BattleSquad target)
    {
        long reach = spell.Range + caster.Unit.Radius + target.Unit.Radius;
        return caster.FigureList.Exists(from => from.IsAlive && target.FigureList.Exists(to => to.IsAlive && from.Position.SquaredDistanceTo(to.Position) <= reach * reach));
    }

    /// <summary>Ends a spell that was cast or has become impossible.</summary>
    private static void GoOn(BattleSquad squad)
    {
        squad.Order = squad.Later;
        squad.Later = SquadOrder.Guard;
        squad.IsOwnChoice = false;
        squad.CastingMs = 0;
    }

    private BattlePoint? CastOrGo(BattleSquad squad, BattleFigure figure, BattlePoint[] before)
    {
        SpellDef spell = squad.Spells[squad.Order.Spell];
        BattleSquad target = _squads[squad.Order.TargetSquad];
        if (squad.CastingMs == 0 && ClosestIn(target, before[figure.Id], spell.Range + squad.Unit.Radius, before).Figure < 0)
        {
            if (squad.IsOwnChoice && squad.Later.Kind is OrderKind.Hold or OrderKind.Attack)
            {
                GoOn(squad);
                return null;
            }

            return ChaseGoal(figure, target.Index, before);
        }

        squad.CastingMs += TickMs;
        if (squad.CastingMs >= spell.CastMs)
        {
            squad.Mana -= spell.Mana;
            GoOn(squad);
            figure.Interruptions = 0;
            _casts.Add((squad, spell, target));
            _events.Add(new SpellCast(squad.Index, target.Index, spell));
            foreach (BattleSquad affected in spell.Damage > 0 ? AffectedBy(spell, target) : [])
            {
                int victim = ClosestIn(affected, before[figure.Id], int.MaxValue / 2, before).Figure;
                _hits.Add(new PendingHit(figure.Id, victim, HurtBy(squad, spell, affected), HitKind.Spell));
                NoticeShot(affected, squad.Index);
            }
        }

        return null;
    }

    private void ApplySpells()
    {
        foreach ((BattleSquad caster, SpellDef spell, BattleSquad target) in _casts)
        {
            foreach (BattleSquad squad in AffectedBy(spell, target).Where(squad => squad.IsActive).ToList())
            {
                Heal(squad, StrengthOf(caster, spell.Healing));
                if (spell.Change is not null)
                {
                    // Casting it again only makes it last longer.
                    squad.ChangeList.RemoveAll(entry => entry.Spell.Id == spell.Id);
                    squad.ChangeList.Add((spell, Tick + (DurationOf(spell, squad) / TickMs)));
                }
            }
        }

        _casts.Clear();
    }

    /// <summary>Goes to the figures with the worst wounds first. Nobody comes back to life.</summary>
    private static void Heal(BattleSquad squad, int healing)
    {
        foreach (BattleFigure figure in squad.FigureList.Where(figure => figure.IsAlive).OrderBy(figure => figure.Health).ThenBy(figure => figure.Id))
        {
            int given = Math.Min(healing, squad.MaximumHealth - figure.Health);
            figure.Health += given;
            healing -= given;
        }
    }

    private void EndSpells()
    {
        foreach (BattleSquad squad in _squads)
        {
            squad.ChangeList.RemoveAll(entry => entry.EndsAt <= Tick);
        }
    }
}
