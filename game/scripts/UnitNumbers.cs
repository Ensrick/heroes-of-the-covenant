using Covenant.Core.Balance;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Game;

/// <summary>What one can count about a squad, as short entries that stand side by side. <see cref="EffectText.Besides"/> has everything else.</summary>
internal static class UnitNumbers
{
    /// <summary>Every number is for one figure. What it carries and what its people change about it is not in them, like in every explanation.</summary>
    public static IReadOnlyList<(string Name, string Value)> Of(GameRules rules, UnitDef unit, int level)
    {
        (bool IsPresent, string Name, string Value)[] all =
        [
            (true, "Figures", $"{unit.Figures}"),
            (true, "Health", $"{AtLevel(unit.Health)}"),
            (true, "Armour", unit.Armour == 0 ? "none" : $"{unit.Armour}"),
            (unit.Defence > 0, "Defence", $"{unit.Defence}"),
            (true, "Blows", $"{AtLevel(unit.Melee.Attack)} every {EffectText.Tenths(unit.Melee.IntervalMs)} s"),
            (unit.Melee.Accuracy < FixedMath.Whole, "Blows that hit", Percent(unit.Melee.Accuracy)),
            (unit.Charge is not null, "Charge", $"{AtLevel(unit.Charge?.Impact ?? 0)}"),
            (unit.Ranged is not null, "Shots", $"{AtLevel(unit.Ranged?.Attack ?? 0)} every {EffectText.Tenths(unit.Ranged?.IntervalMs ?? 0)} s"),
            (unit.Ranged is not null, "Supply", unit.Ranged?.Shots == 1 ? "1 shot" : $"{unit.Ranged?.Shots} shots"),
            (unit.Ranged is not null, "Range", $"{EffectText.Tenths(unit.Ranged?.Range ?? 0)} tiles"),
            (unit.Ranged is not null, "Shots that hit", Percent(unit.Ranged?.Accuracy ?? 0)),
            (true, "Critical hits", Percent(Combat.CriticalChanceOf(rules, unit))),
            (unit.Avoidance > 0, "Avoids", Percent(unit.Avoidance)),
            (true, "Speed", $"{EffectText.Tenths(unit.Speed)} tiles/s"),
            (true, "March", $"{unit.March / Torus.StraightStep} tiles"),
        ];
        return [.. all.Where(entry => entry.IsPresent).Select(entry => (entry.Name, entry.Value))];

        int AtLevel(int value) => Combat.AtLevel(rules, unit, value, level);

        static string Percent(int share) => $"{EffectText.Number(share / 100f)}%";
    }
}
