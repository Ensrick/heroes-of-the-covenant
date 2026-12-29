using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Game;

/// <summary>Says in words what the abilities of champions do, and why they cannot be used now. All of it is made of their numbers.</summary>
internal static class AbilityText
{
    /// <summary>On a screen of this height an explanation has room for everything, wherever the mouse is.</summary>
    private const int HighScreen = 1000;

    /// <summary>On a lower one, which has large text, it has room for hardly more than names.</summary>
    public const int LowScreen = 600;

    /// <summary>
    /// What somebody can do, for their explanation. Empty for whoever has no abilities. An explanation that is higher than
    /// the room above or below the mouse would lie under it, so on lower screens it is shorter: what a champion does when told to has a
    /// button in battle, which explains it as well.
    /// </summary>
    /// <param name="all">Everything that they can do, see <see cref="CampaignView.AbilitiesOf"/>.</param>
    /// <param name="height">Of the screen, as large as the text makes it.</param>
    public static string About(GameContent content, IReadOnlyList<AbilityDef> all, float height)
    {
        if (all.Count == 0)
        {
            return string.Empty;
        }

        if (height < LowScreen)
        {
            return $"Abilities: {string.Join(", ", all.Select(ability => ability.Name))}";
        }

        AbilityDef[] orders = [.. all.Where(ability => ability.Kind == AbilityKind.Order)];
        IEnumerable<string> told = height >= HighScreen ? orders.Select(ability => $"{ability.Name} (once in every battle): {Describe(ability, content.Rules)}")
            : orders.Length > 0 ? [$"Once in every battle: {string.Join(", ", orders.Select(ability => ability.Name))}"]
            : [];
        return string.Join('\n', [.. told, .. all.Except(orders).Select(ability => $"{ability.Name}: {Describe(ability, content.Rules)}")]);
    }

    /// <summary>What an ability does, in whole sentences. It speaks of nobody as "yours", because rivals have the same.</summary>
    public static string Describe(AbilityDef ability, GameRules rules)
    {
        string around = $"friendly squads within {EffectText.Tenths(ability.Radius)} tiles";
        string all = ability.Radius > 0 ? $"the champion and {around}" : "the champion";
        string change = EffectText.Describe(ability.Change);

        // Whoever leads by example helps the others, and what is shouted helps everybody.
        string whom = ability.Kind == AbilityKind.Battle ? around : all;
        string during = ability.WhileFightingMs > 0 ? $"While they fight hand to hand, and {Seconds(ability.WhileFightingMs)} longer, " : string.Empty;
        string steady = ability.Worst switch
        {
            null or >= Stagger.KnockedDown => string.Empty,
            Stagger.ThrownBack => "Nothing knocks them down.",
            Stagger.Heavy => "Nothing throws them back or knocks them down.",
            _ => "Nothing stops them.",
        };
        HideDef hide = ability.Hide ?? new HideDef(0, 0, 0);
        (bool IsPresent, string Text)[] sentences =
        [
            (change.Length > 0, $"{during}{whom}: {change}."),
            (steady.Length > 0, change.Length > 0 ? steady : $"{all}: {char.ToLowerInvariant(steady.FirstOrDefault())}{steady[Math.Min(1, steady.Length)..]}"),
            (ability.Spared > 0, $"{during}{all} take {ability.Spared / 100}% less damage from shots and spells."),
            (ability.Sweep is not null, $"Every blow hits up to {ability.Sweep?.Targets} enemies in front, all but the first for {ability.Sweep?.Share / 100}% of the damage."),
            (ability.Force is not null, $"Blows have {EffectText.Number((ability.Force ?? 0) / (float)FixedMath.Whole)} times the force."),
            (ability.Hide is not null, $"No enemy sees them for {Seconds(ability.DurationMs)} at most, so nobody can attack them, shoot at them or cast on them. They strike only at the squad that they are told to attack. A blow of their own ends it, and so does every wound."),
            (hide.StrikesHardMs > 0, $"That blow and all others within {Seconds(hide.StrikesHardMs)} are critical, for {EffectText.Number(rules.CriticalDamage / (float)FixedMath.Whole)} times the damage."),
            (hide.Clear > 0 || hide.UnhurtMs > 0, $"Only while no enemy is within {EffectText.Tenths(hide.Clear)} tiles and nobody has hurt them for {Seconds(hide.UnhurtMs)}."),
            (ability.Quiet > 0, $"Others see the army of the champion from {Part(ability.Quiet)} as far, but always from {EffectText.Away(CampaignView.SmallestVisibility)}."),
            (ability.Deed is not null && rules.Deeds is not null, ability.Deed is not null && rules.Deeds is { } deeds ? DeedText.Describe(ability, deeds) : string.Empty),
            (ability.Tends > 0, $"What mana is left when your next turn begins heals the wounded of the army, {ability.Tends} health for each point."),
            (ability.Hide is null && ability.DurationMs > 0, $"It lasts {Seconds(ability.DurationMs)}{(ability.Radius > 0 ? ", or until they retreat" : string.Empty)}."),
        ];
        return string.Join(' ', sentences.Where(sentence => sentence.IsPresent).Select(sentence => char.ToUpperInvariant(sentence.Text[0]) + sentence.Text[1..]));
    }

    /// <summary>Whether it can be used now, and whom it would help, or what is in the way.</summary>
    /// <param name="reached">How many squads it would help now, with the champion.</param>
    public static string StateOf(AbilityDef ability, AbilityHurdle hurdle, int reached) => hurdle switch
    {
        AbilityHurdle.Used => "It is used up. You have it again in the next battle.",
        AbilityHurdle.Down => "Not before they stand on their feet again.",
        AbilityHurdle.EnemyNear => $"An enemy is too close. Nobody may be within {EffectText.Tenths(ability.Hide?.Clear ?? 0)} tiles.",
        AbilityHurdle.JustHurt => $"Somebody has just hurt them. It takes {Seconds(ability.Hide?.UnhurtMs ?? 0)} without a wound.",
        _ => ReachesOthers(ability) ? $"Once in every battle. Now it would help {EffectText.Rooms(reached)}." : "Once in every battle.",
    };

    /// <summary>What a champion has just done, above them on the field.</summary>
    public static string Done(AbilityDef ability, int reached) => ReachesOthers(ability) ? $"{ability.Name}: {EffectText.Rooms(reached)}" : ability.Name;

    /// <summary>What helps a squad now because of those around it, one line each.</summary>
    public static string Helping(BattleSquad squad) => squad.Auras.Count == 0 ? string.Empty : string.Join('\n', squad.Auras
        .Select(aura => (aura.Ability.Name, Text: string.Join(", ", ((string[])
        [
            aura.IsOwn ? string.Empty : EffectText.Describe(aura.Ability.Change),
            aura.Ability.Spared > 0 ? $"{aura.Ability.Spared / 100}% less damage from shots and spells" : string.Empty,
        ]).Where(part => part.Length > 0))))
        .Where(help => help.Text.Length > 0).Select(help => $"{help.Name}: {help.Text}"));

    /// <summary>Whether using it helps squads around the champion too.</summary>
    public static bool ReachesOthers(AbilityDef ability) => ability.Radius > 0 && (ability.Change is not null || ability.Worst is not null);

    /// <summary>What a champion who leads quietly makes of the distance from which others see the army, like "A Rogue halves that."</summary>
    public static string Quieter(UnitDef unit, int quiet) => $"{EffectText.One(unit.Name)} {(quiet == Half ? "halves that" : $"makes that {100 - (quiet / 100)}% less")}.";

    /// <summary>What a champion of the player will do for the wounded of the army, as a line of its own. Empty for whoever does nothing.</summary>
    /// <param name="isShort">With the largest text there is room for a single line.</param>
    public static string Tending(int health, int mana, bool isShort) =>
        health == 0 ? string.Empty
            : isShort ? $"\nHeals {EffectText.Gold(health)} health next turn with {mana} mana"
            : $"\nHeals {EffectText.Gold(health)} health in this army when your next turn begins, if {mana} mana are left.";

    private const int Half = FixedMath.Whole / 2;

    /// <summary>Like "half", "a third" or "40%".</summary>
    public static string Part(int share) => share switch
    {
        >= Half - 1 and <= Half => "half",
        FixedMath.Whole / 3 => "a third",
        FixedMath.Whole / 4 => "a quarter",
        _ => $"{(share + 50) / 100}%",
    };

    /// <summary>The space that does not break keeps the "s" from standing alone on a line.</summary>
    private static string Seconds(int thousandths) => $"{EffectText.Tenths(thousandths)}\u00a0s";
}
