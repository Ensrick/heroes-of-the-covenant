using Covenant.Content;
using Covenant.Core.Balance;
using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Game;

/// <summary>Says in words what the numbers of units, spells, artifacts and factions mean.</summary>
internal static class EffectText
{
    /// <summary>What a squad of this level can do: first what it is good for, then a line for every way to fight. Every number is for one figure.</summary>
    /// <param name="needs">Goods that it needs every turn.</param>
    /// <param name="now">What there is of it now, for the end of the line with its level.</param>
    /// <param name="owner">
    /// The faction that it fights for, or null for nobody. What it carries and what its culture and races change has lines of its
    /// own, and the other numbers do not count that.
    /// </param>
    /// <param name="skills">What a champion knows, see <see cref="SkillText.About"/>. The numbers do not count that either.</param>
    /// <param name="kit">What it carries instead of the usual things, or null.</param>
    /// <param name="faith">That of the squad, or null if it is that of its faction.</param>
    /// <param name="title">What the squad is called, or null for what is said of all troops of its kind.</param>
    /// <param name="abilities">What a champion can do, see <see cref="CampaignView.AbilitiesOf"/>. Null for what everybody of this kind can.</param>
    /// <param name="path">What a champion is as well, see <see cref="PathText.Of"/>.</param>
    public static string Describe(
        GameContent content, UnitDef unit, int level, Goods needs, string now = "", FactionDef? owner = null, string skills = "", Kit? kit = null, string? faith = null, string? title = null,
        IReadOnlyList<AbilityDef>? abilities = null, string path = "") =>
        string.Join('\n', LinesOf(content, unit, level, needs, now, owner, skills, kit, faith, title, abilities, path, Widgets.ScreenHeight).Select(line => line.Text));

    /// <summary>The same without whatever <see cref="UnitNumbers.Of"/> says already, for the panel that shows both. It can be scrolled, so nothing is left out.</summary>
    public static string Besides(
        GameContent content, UnitDef unit, int level, FactionDef? owner, string skills, Kit? kit, string? faith, IReadOnlyList<AbilityDef>? abilities = null) =>
        string.Join('\n', LinesOf(content, unit, level, needs: default, now: string.Empty, owner, skills, kit, faith, title: null, abilities, path: string.Empty, height: float.MaxValue).Where(line => !line.IsNumber).Select(line => line.Text));

    /// <param name="height">Of the screen. On a low one an explanation has less room.</param>
    private static IEnumerable<(bool IsNumber, string Text)> LinesOf(
        GameContent content, UnitDef unit, int level, Goods needs, string now, FactionDef? owner, string skills, Kit? kit, string? faith, string? title, IReadOnlyList<AbilityDef>? abilities,
        string path, float height)
    {
        abilities ??= content.AbilitiesOf(unit);
        GameRules rules = content.Rules;
        bool isOne = unit.Figures == 1;
        string each = isOne ? string.Empty : " each";
        SquadChange people = SquadChange.Sum(owner is null ? [] : content.ChangesOf(owner, unit));
        people = unit.Ranged is null ? people with { Range = 0, Shots = 0, Aim = 0, Supply = 0 } : people;
        string introduction = UnitText.Introduce(content, unit, title);
        PeopleWords? who = content.PeopleOf(unit, faith ?? owner?.Faith);
        string nature = string.Join(", and ", ((string[])[RaceText.GiftOf(content, owner, unit), RaceText.ResistanceOf(content, unit.Resistance)]).Where(text => text.Length > 0));

        // Whoever has a breath has more to say than fits a low screen, which has large text. So the numbers of what they do besides it are left out.
        bool isLow = height < AbilityText.LowScreen;
        bool isShort = unit.Breath is not null && isLow;
        (bool IsPresent, string Text, bool IsNumber)[] lines =
        [
            (true, introduction, true),
            (who is not null, who is { Text.Length: > 0 } told ? $"{told.Title}: {told.Text}" : who?.Title ?? string.Empty, false),
            (true, $"Level {level}{path}{now}{RaceText.LearningOf(content, unit)}", path.Length == 0 && RaceText.LearningOf(content, unit).Length == 0),
            (now.Length > 0, FallenText.ChanceOf(rules, unit, level), false),
            (skills.Length > 0, skills, false),
            (true, $"{(isOne ? "One figure with" : $"{unit.Figures} figures, each with")} {AtLevel(unit.Health)} health"
                + (unit.Defence > 0 ? $", {RaceText.ArmourOf(unit)}{(unit.NaturalArmour > 0 ? "," : string.Empty)} and {unit.Defence} defence" : unit.Armour > 0 ? $" and {RaceText.ArmourOf(unit)}" : " and no armour"), unit.NaturalArmour == 0),
            (true, $"Hand to hand: {AtLevel(unit.Melee.Attack)} damage{each} every {Tenths(unit.Melee.IntervalMs)} s"
                + (unit.Melee.Accuracy < FixedMath.Whole ? $", {unit.Melee.Accuracy / 100}% hit" : string.Empty) + Offence(unit.Melee.Offence), unit.Melee.Offence == 0),
            (unit.Melee.Sweep is not null && !isShort, $"One swing hits up to {unit.Melee.Sweep?.Targets} in front of them, all but the first for {unit.Melee.Sweep?.Share / 100}% of the damage", false),
            (unit.Ranged is not null, unit.Ranged is { } ranged ? Shots(ranged) : string.Empty, unit.Ranged is { Element: null, Burst: null, Offence: 0 }),
            (unit.Charge is not null, $"Charge: {AtLevel(unit.Charge?.Impact ?? 0)} damage{each} to everyone in the way", true),
            (unit.Crash is not null && !isShort, $"Break out when much lighter enemies hem them in: {AtLevel(unit.Crash?.Impact ?? 0)} damage{each} to everyone in the way", false),
            (unit.Melee.Blows is not null && !isShort, $"Strike in turn: {string.Join(", ", (unit.Melee.Blows ?? []).Select(blow => blow.Name.Replace('-', ' ')))}", false),
            (unit.Breath is not null, unit.Breath is { } breath ? Breathes(breath) : string.Empty, false),
            (unit.Braces, "Stop a charge if they stand still", false),
            (!isLow || unit.Avoidance == 0, $"{Combat.CriticalChanceOf(rules, unit) / 100}% of {(isOne ? "the" : "their")} hits are critical, for {Number(rules.CriticalDamage / (float)FixedMath.Whole)} times the damage", true),
            (!isLow && unit.Avoidance > 0, $"Avoid {unit.Avoidance / 100}% of the blows and shots that would hit", true),
            (isLow && unit.Avoidance > 0, $"{Combat.CriticalChanceOf(rules, unit) / 100}% critical hits, {(isOne ? "avoids" : "avoid")} {unit.Avoidance / 100}% of blows and shots", true),
            (unit.WorstStagger < Stagger.Heavy, "No blow stops them or throws them down", false),
            (unit.WorstStagger == Stagger.Heavy, "Nothing throws them back or down", false),
            (nature.Length > 0, $"By nature: {nature}", false),
            (unit.StrongAgainst.Count > 0, $"{(rules.AdvantageDamage - FixedMath.Whole) / 100}% more damage against {string.Join(" and ", unit.StrongAgainst.Select(Name))}{(unit.Ranged?.Element is null ? string.Empty : ", but not with their shots")}", false),
            (unit.Mana > 0 && !introduction.Contains("spells", StringComparison.Ordinal), "Casts spells", false),
            (abilities.Count > 0, AbilityText.About(content, abilities, height), false),
            (unit.GripFor(owner) is not null || kit is not null, KitText.Describe(content, unit, owner, kit), false),
            (people != new SquadChange(), $"Culture and races: {Describe(people)}", false),
            (needs != default, $"Needs {Amounts(0, needs)} per turn", true),
            (true, $"Marches {unit.March / Torus.StraightStep} tiles of open ground per turn", true),
            (unit.Stealthy, $"Hard to see: others do not notice them in an army, and an army of nobody else is only seen from {Away(CampaignView.SmallestVisibility)}", false),
            // Many creatures live only in lairs, and nobody can recruit them.
            (!unit.TakesFollower && unit.Follows is { Count: > 0 }, "Come by magic: recruiting them takes no follower", false),
        ];
        return lines.Where(line => line.IsPresent && line.Text.Length > 0).Select(line => (line.IsNumber, line.Text));

        int AtLevel(int value) => Combat.AtLevel(rules, unit, value, level);

        // Whoever reads that about an enemy wants to know what to do. There is time for it while it draws breath.
        string Breathes(BreathDef breath) =>
            $"{breath.Name} when {(breath.Enemies > 1 ? $"{breath.Enemies} enemies stand" : "an enemy stands")} in front{(isOne ? string.Empty : " of one of them")}, at most every {Tenths(breath.PauseMs)} s: "
            + $"{AtLevel(breath.Damage)} damage to everyone in a strip {Tenths(breath.Range)} tiles long and {Tenths(breath.Width)} wide, friends too\n"
            + $"To avoid it: spread out, step aside in the {Tenths(breath.WindUpMs)} s before it, or stay behind rocks. "
            + $"{(unit.WorstStagger < Stagger.Heavy ? string.Empty : "A very heavy blow stops it. ")}A ward and resistance to {content.Elements[breath.Element].Name} help, armour does not";

        // Whoever throws an element or hits a whole crowd says so. Of all others there is nothing more to say than how many shots they have.
        string Shots(RangedDef ranged)
        {
            bool isThrown = (unit.Look ?? LookDef.Of(unit.Role)).Shot.IsThrown();
            string shots = ranged is { Element: null, Burst: null } ? $"{ranged.Shots} shots{each}"
                : $"{(isThrown ? "Throw" : "Shoot")}{(isOne ? "s" : string.Empty)} {ranged.Shots} {(ranged.Shots == 1 ? "time" : "times")}{each}";
            string element = ranged.Element is { } id ? $" of {content.Elements[id].Name}" : string.Empty;
            string others = ranged.Burst is { } burst ? $", and {burst.Share / 100}% of that to every other enemy within {Tenths(burst.Radius)} {(burst.Radius == BattlePoint.Tile ? "tile" : "tiles")}" : string.Empty;
            return $"{shots}: {AtLevel(ranged.Attack)} damage{element}, {ranged.Accuracy / 100}% hit, up to {Tenths(ranged.Range)} tiles{Offence(ranged.Offence)}{others}";
        }

        static string Offence(int offence) => offence > 0 ? $", goes through {offence} defence" : string.Empty;
    }

    /// <summary>What a player gets who leads this faction.</summary>
    /// <param name="isYours">Whether the reader leads it, or somebody else.</param>
    public static string Describe(GameContent content, FactionDef faction, bool isYours = true)
    {
        string whose = isYours ? "your" : "their";
        string[] races = [.. faction.Races.Distinct().Select(race => content.Races[race].Adjective)];
        FaithDef faith = content.Faiths[faction.Faith];
        ILookup<int, string> resistance = content.ResistanceOf(faction).Where(entry => entry.Value != 0).ToLookup(entry => entry.Value, entry => content.Elements[entry.Key].Name);
        (string Who, SquadChange Change)[] changes =
        [
            .. (content.Cultures[faction.Culture].Customs ?? []).Select(custom => ($"{(isYours ? "Your" : "Their")} culture: {(custom.Role is { } role ? Name(role) : "troops")}", custom.Change)),
            .. faction.Races.GroupBy(race => race).Where(picks => picks.Count() > 1)
                .Select(picks => ($"{content.Races[picks.Key].Name} chosen {(picks.Count() == 2 ? "twice" : "three times")}: {content.Races[picks.Key].Adjective} troops", content.Races[picks.Key].Deeper?[picks.Count() - 2] ?? new SquadChange())),
        ];
        string[] lines =
        [
            .. faith.Text.Length > 0 ? [$"{faith.Name}: {faith.Text}"] : Array.Empty<string>(),
            .. resistance.Select(entry => $"Spells of {Listed([.. entry])} hurt {whose} troops {Math.Abs(entry.Key) / 100}% {(entry.Key > 0 ? "less" : "more")}."),
            .. faction.Races.Distinct().Select(race => RaceText.Resists(content, content.Races[race], faction)).Where(line => line.Length > 0),
            .. faction.Races.Distinct().Select(race => RaceText.Strikes(content, content.Races[race], faction)).Where(line => line.Length > 0),
            $"{(isYours ? "You" : "They")} recruit {Listed(races)} troops, {RaceText.LearningOf(content, faction)}.",
            .. faction.Races.Distinct().Select(race => RaceText.Forms(content, content.Races[race], faction)).Where(line => line.Length > 0),
            .. races.Length > 1 ? [$"{(isYours ? "Your" : "Their")} primary race leads: {whose} first army and all guards are {races[0]}."] : Array.Empty<string>(),
            .. KitText.Describe(content, faction, isYours) is { Length: > 0 } kit ? [kit] : Array.Empty<string>(),
            .. changes.Where(entry => entry.Change != new SquadChange()).Select(entry => $"{entry.Who} {Does(entry.Change)}."),
            .. RaceText.Describe(content, faction),
        ];
        return string.Join('\n', lines);
    }

    /// <summary>What a unit can do for a faction, and what has to stand in a town before it comes.</summary>
    public static string Explain(GameContent content, FactionDef faction, UnitDef unit) =>
        $"{Describe(content, unit, level: 1, default, owner: faction)}\n{Needs(content, unit.Building, unit.District)}";

    /// <summary>What a spell does at the first level, and what has to stand in a town before anybody knows it.</summary>
    public static string Explain(GameContent content, SpellDef spell) =>
        $"{spell.Name}, {spell.Mana} mana\n{Describe(spell, strength => strength)}\n{Needs(content, spell.Building, district: null)}";

    private static string Needs(GameContent content, string? building, string? district) =>
        (building ?? (district is null ? null : content.Districts[district].Main)) is { } needed ? $"Needs: {content.Buildings[needed].Name}"
            : district is not null ? $"Needs: any building of the {content.Districts[district].Name}" : "Needs no building";

    /// <summary>Who lives in a town, and what they make of a ruler.</summary>
    public static string Describe(GameContent content, FactionDef people, Attitude attitude) => content.Rules.Surcharges.For(attitude) switch
    {
        null => $"People of {people.Name}. Nobody here joins you.",
        0 => $"People of {people.Name}. They join you as if they were your own.",
        { } more => $"People of {people.Name}. Recruits ask you for {more / 100}% more, now and every turn.",
    };

    /// <summary>Like "A Rogue", for the beginning of a sentence.</summary>
    public static string One(string name) => $"A{A(name)[1..]}";

    /// <summary>Like "a Market", for the middle of a sentence.</summary>
    public static string A(string name) => $"{("AEIOU".Contains(name[0]) ? "an" : "a")} {name}";

    public static string Rooms(int squads) => squads == 1 ? "1 squad" : $"{squads} squads";

    /// <summary>What a place on a new map gives to its owner, and who holds it at first.</summary>
    public static string Describe(GameContent content, PlaceDef place)
    {
        (bool IsPresent, string Text)[] lines =
        [
            (place.Income > 0 || place.Yields != default, $"Pays {Amounts(place.Income, place.Yields)} per turn"),
            (place.Raw is not null, place.Raw is { } raw ? $"Its {raw.Name} sells cheaply, until a settlement of its owner has the buildings to make {Amounts(raw.Income, raw.Yields)} of it" : string.Empty),
            (place.Recruits > 0, "Raises new squads"),
            (place.Followers > 0, $"{place.Followers} followers live here"),
            (place.Fame > 0, $"Brings {place.Fame} fame"),
            (place.BringsBack, FallenText.Returns),
            (place.Workplaces > 0, $"Each of its industries has work for {place.Workplaces} followers"),
            (place.Ceiling > 0, $"Can be built up to tier {place.Ceiling} of {BuildingDef.HighestTier}"),
            (place.UsualLoot > 0, $"Holds {place.UsualLoot} gold"),
            (place.Home is { Count: > 0 }, HomeText.Of(content, place)),
            (place.Guards.Count > 0 || place.Home is not { Count: > 0 }, place.Guards.Count == 0 ? "No guards" : $"Guards: {Squads(content, place.Guards.Select(squad => squad.Unit))}"),
            (place.OtherGuards is { Count: > 0 }, $"In random worlds they can also be: {string.Join("; ", (place.OtherGuards ?? []).Select(guards => Squads(content, guards.Select(squad => squad.Unit))))}"),
            (place.Most is not null, $"Room for {Rooms(LairChecks.MostIn(content, place))} of creatures{(place.SendsBands ? " at most" : ", so nobody joins them and no bands set out")}"),
            (place.Room > 0, $"Its owner has room for {Rooms(place.Room)} of guards, each of them a follower"),
        ];
        return string.Join('\n', lines.Where(line => line.IsPresent).Select(line => line.Text));
    }

    /// <summary>What an event has done to a player, after what the maker of the map wants to say. Empty when there is nothing to tell.</summary>
    public static string Describe(GameContent content, FactionDef faction, EventEffect then)
    {
        (bool IsPresent, string Text)[] lines =
        [
            (then.Message.Length > 0, then.Message),
            (then.Gold > 0, $"You get {then.Gold} gold."),
            (then.Gold < 0, $"You lose {-then.Gold} gold."),
            (then.Troops is { Count: > 0 }, $"An army joins you: {Squads((then.Troops ?? []).Select(squad => content.TitleOf(content.Units[content.VersionFor(faction, squad.Unit)], faction)))}."),
            (then.Reveals > 0, "There is new land on your map."),
        ];
        return string.Join('\n', lines.Where(line => line.IsPresent).Select(line => line.Text));
    }

    /// <summary>Gold and goods, like "5 gold, 15 drink". Only of armaments one can count single ones.</summary>
    public static string Amounts(int gold, Goods goods)
    {
        (int Amount, string Name)[] all = [(gold, "gold"), (goods.Food, "food"), (goods.Drink, "drink"), (goods.Armaments, goods.Armaments == 1 ? "armament" : "armaments"), (goods.Crystal, "crystal")];
        return string.Join(", ", all.Where(entry => entry.Amount != 0).Select(entry => $"{entry.Amount} {entry.Name}"));
    }

    /// <summary>All the gold of a player, like "1,250".</summary>
    public static string Gold(int amount) => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{amount:#,0}");

    /// <summary>How much of their health a squad has, in percent. Whoever is still alive never has 0.</summary>
    public static long PercentOf(long health, long full) => health > 0 ? Math.Max(1, health * 100 / full) : 0;

    /// <summary>Squads of the same name together, like "Bandit (2), Outlaw Archer". Several units of a pack can share a name.</summary>
    public static string Squads(GameContent content, IEnumerable<string> units) => Squads(units.Select(unit => content.Units[unit].Name));

    /// <summary>The same for squads whose people are known, by their titles.</summary>
    public static string Squads(IEnumerable<string> names) => string.Join(", ", names.GroupBy(name => name)
        .Select(group => group.Key + (group.Count() > 1 ? $" ({group.Count()})" : string.Empty)));

    /// <summary>
    /// Who stays at a place, and the last turn on which they are there: a sentence for each of them who has anything left to
    /// offer, like "Mercenaries stay until turn 7: Bandit (2), Goblin." On the road nobody knows how long they stay.
    /// </summary>
    public static IEnumerable<string> Travellers(GameContent content, IEnumerable<Traveller> travellers) => travellers
        .Select(traveller => traveller.Kind switch
        {
            TravellerKind.Mercenaries when traveller.Squads.Count > 0 =>
                $"{(traveller.Site is null ? "Mercenaries are here" : $"Mercenaries stay until turn {traveller.Until - 1}")}: {Squads(traveller.Squads.Select(squad => content.TitleOf(content.Units[squad.Unit], owner: null)))}.",
            TravellerKind.Merchant => $"A merchant {(traveller.Site is null ? "is here" : $"stays until turn {traveller.Until - 1}")}, with " + Listed(
            [
                .. traveller.Artifact is { } artifact ? (string[])[$"the {content.Artifacts[artifact].Name}"] : [],
                .. traveller.Sets.Count > 0 ? (string[])["better weapons"] : [],
                "better trade",
            ]) + ".",
            _ => string.Empty,
        })
        .Where(sentence => sentence.Length > 0);

    /// <summary>
    /// The same in a few words, for a panel that has little room: who stays, and until when, like "Until turn 7: mercenaries,
    /// a merchant." Empty when nobody has anything left to offer.
    /// </summary>
    public static string Visitors(IEnumerable<Traveller> travellers) => string.Join(' ', travellers
        .Where(traveller => traveller.Kind == TravellerKind.Merchant || traveller.Squads.Count > 0)
        .GroupBy(traveller => traveller.Until)
        .OrderBy(group => group.Key)
        .Select(group => $"Until turn {group.Key - 1}: {Who([.. group])}."));

    /// <summary>
    /// Who travels on a tile, as anyone who sees it can tell, like "Mercenaries and a merchant". Only the owner of the place
    /// where they stay learns more, from its panel.
    /// </summary>
    public static string Passers(IReadOnlyList<Traveller> travellers)
    {
        int merchants = travellers.Count(traveller => traveller.Kind == TravellerKind.Merchant);
        int bands = travellers.Count - merchants;
        List<string> who = [];
        if (bands > 0)
        {
            who.Add(bands == 1 ? "mercenaries" : $"{bands} bands of mercenaries");
        }

        if (merchants > 0)
        {
            who.Add(merchants == 1 ? "a merchant" : $"{merchants} merchants");
        }

        string text = string.Join(" and ", who);
        return text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];
    }

    /// <summary>The same as a sentence, like "Mercenaries and a merchant are there."</summary>
    public static string PassersThere(IReadOnlyList<Traveller> travellers) =>
        travellers.Count == 0 ? string.Empty : $"{Passers(travellers)} {(travellers is [{ Kind: TravellerKind.Merchant }] ? "is" : "are")} there.";

    /// <summary>Like "mercenaries, a merchant".</summary>
    private static string Who(List<Traveller> travellers)
    {
        int merchants = travellers.Count(traveller => traveller.Kind == TravellerKind.Merchant);
        List<string> who = [];
        if (merchants < travellers.Count)
        {
            who.Add("mercenaries");
        }

        if (merchants > 0)
        {
            who.Add(merchants == 1 ? "a merchant" : $"{merchants} merchants");
        }

        return string.Join(", ", who);
    }

    /// <summary>Like "4 tiles away".</summary>
    public static string Away(int distance) => $"{Distance(distance)} away";

    /// <summary>Like "4 tiles". Only the smallest distance of all is counted in diagonal steps, see <see cref="CampaignView.SmallestVisibility"/>.</summary>
    public static string Distance(int distance) => $"{(distance <= CampaignView.SmallestVisibility ? Number(distance / Torus.DiagonalStep) : Tiles(distance))} tiles";

    public static string Name(UnitRole role) => role switch
    {
        UnitRole.Infantry => "infantry",
        UnitRole.Cavalry => "riders",
        UnitRole.Missile => "archers",
        UnitRole.Creature => "creatures",
        _ => "champions",
    };

    /// <param name="strengthOf">What becomes of damage and healing at the level of the caster.</param>
    public static string Describe(SpellDef spell, Func<int, int> strengthOf) => $"{Does(spell, strengthOf)} It takes {Tenths(spell.CastMs)} s.";

    private static string Does(SpellDef spell, Func<int, int> strengthOf)
    {
        bool isFriendly = spell.Target == SpellTarget.Friend;
        string target = (isFriendly ? "One of your squads" : "One enemy squad")
            + (spell.Radius > 0 ? $" and all others within {Tenths(spell.Radius)} tiles" : string.Empty);
        List<string> effects = [];
        if (spell.Damage > 0)
        {
            effects.Add($"{strengthOf(spell.Damage)} damage");
        }

        if (spell.Healing > 0)
        {
            effects.Add($"heals {strengthOf(spell.Healing)}");
        }

        if (spell.Change is { } change)
        {
            // The space that does not break keeps the "s" from standing alone on a line.
            effects.Add($"{Describe(change)} for {Tenths(spell.DurationMs)}\u00a0s");
        }

        return $"{target}: {string.Join(", ", effects)}.";
    }

    /// <summary>What a spell has just done, in a few words, like "Smite: 1 fallen, 2 hurt".</summary>
    /// <param name="happened">Everything that happened in the moment in which it was done. What others did then does not count.</param>
    /// <param name="healed">How many are healthier than before.</param>
    public static string Done(SpellDef spell, BattleSquad caster, IReadOnlyList<BattleEvent> happened, int healed)
    {
        List<string> effects = [];
        (int fallen, int hurt) = (0, 0);
        foreach ((int number, BattleEvent one) in happened.Index())
        {
            if (one is FigureHit { Kind: HitKind.Spell } hit && caster.Figures.Any(figure => figure.Id == hit.ByFigure))
            {
                // Whoever falls does so right after the hit.
                bool isLast = number + 1 < happened.Count && happened[number + 1] is FigureDied died && died.Figure == hit.Figure;
                (fallen, hurt) = isLast ? (fallen + 1, hurt) : (fallen, hurt + 1);
            }
        }

        if (fallen > 0)
        {
            effects.Add($"{fallen} fallen");
        }

        if (hurt > 0)
        {
            effects.Add($"{hurt} hurt");
        }

        if (spell.Healing > 0)
        {
            effects.Add(healed > 0 ? $"{healed} healed" : "nobody needed it");
        }

        if (spell.Change is { } change)
        {
            effects.Add(Describe(change));
        }

        return effects.Count == 0 ? $"{spell.Name}: no effect" : $"{spell.Name}: {string.Join(", ", effects)}";
    }

    /// <summary>What a breath has done from its beginning to its end, like "Hot steam: 2 fallen, 5 hurt, 1 of them a friend".</summary>
    /// <param name="friends">How many of all those are on the side of the creature.</param>
    /// <param name="isOurs">Whether that is the side of the reader.</param>
    public static string Burnt(BreathDef breath, int fallen, int hurt, int friends, bool isOurs)
    {
        string whose = isOurs ? friends == 1 ? "a friend" : "friends" : "on its own side";
        string[] effects =
        [
            .. fallen > 0 ? [$"{fallen} fallen"] : Array.Empty<string>(),
            .. hurt > 0 ? [$"{hurt} hurt"] : Array.Empty<string>(),
            .. friends == 0 ? Array.Empty<string>() : [friends < fallen + hurt ? $"{friends} of them {whose}" : friends == 1 ? whose : $"all of them {whose}"],
        ];
        return $"{breath.Name}: {(effects.Length == 0 ? "nobody hurt" : string.Join(", ", effects))}";
    }

    public static string Describe(ArtifactDef artifact) => $"{artifact.Name}: {EffectOf(artifact)}";

    /// <summary>What an artifact or a skill does, like "the army goes 4 tiles farther".</summary>
    /// <param name="ranks">How many ranks of it there are. An artifact has only one.</param>
    /// <param name="bearer">Goes on after what only concerns the champion.</param>
    public static string EffectOf(IBenefit benefit, int ranks = 1, string bearer = "")
    {
        SquadChange army = SquadChange.Sum(Enumerable.Repeat(benefit.Army ?? new SquadChange(), ranks));
        (bool IsPresent, string Text)[] effects =
        [
            (benefit.Army is not null, benefit.Shoots is { } shoots ? $"squads that {(shoots ? "can" : "cannot")} shoot {Does(army)}" : $"{Describe(army)} for the whole army"),
            (benefit.Bearer is not null, Describe(SquadChange.Sum(Enumerable.Repeat(benefit.Bearer ?? new SquadChange(), ranks))) + bearer),
            (benefit.March > 0, $"the army goes {Farther(ranks * benefit.March)}"),
            (benefit.Sight > 0, $"the army sees {Farther(ranks * benefit.Sight)}"),
            (benefit.Healing > 0, $"the army heals {ranks * benefit.Healing / 100}% more per turn"),
            (benefit.Mana > 0, $"+{ranks * benefit.Mana} mana"),
            (benefit.Loot > 0, $"finds {ranks * benefit.Loot / 100}% more gold in places that it takes"),
        ];
        return string.Join(", ", effects.Where(effect => effect.IsPresent).Select(effect => effect.Text));
    }

    /// <summary>Like "+20% damage, +20 armour".</summary>
    public static string Describe(SquadChange? change)
    {
        (int Amount, string Text)[] changes =
        [
            (change?.Attack ?? 0, $"{change?.Attack / 100:+0;-0}% damage"),
            (change?.Armour ?? 0, $"{change?.Armour:+0;-0} armour"),
            (change?.Blows ?? 0, $"{change?.Blows / 100:+0;-0}% damage of blows"),
            (change?.Speed ?? 0, $"{change?.Speed / 100:+0;-0}% speed"),
            (change?.Interval ?? 0, $"{change?.Interval / 100:+0;-0}% time between attacks"),
            (change?.Range ?? 0, $"{change?.Range / 100:+0;-0}% range"),
            (change?.Aim ?? 0, $"{change?.Aim / 100:+0;-0}% hit"),
            (change?.Shots ?? 0, $"{change?.Shots / 100:+0;-0}% damage of shots"),
            (change?.Supply ?? 0, $"{change?.Supply / 100:+0;-0}% shots"),
        ];
        return string.Join(", ", changes.Where(entry => entry.Amount != 0).Select(entry => entry.Text));
    }

    /// <summary>The same as the end of a sentence about several troops, like "do 5% more damage and have 4 less armour".</summary>
    public static string Does(SquadChange change)
    {
        (int Amount, string Text)[] all =
        [
            (change.Speed, $"move {Percent(change.Speed)} {(change.Speed > 0 ? "faster" : "slower")}"),
            (change.Interval, $"strike and shoot {Percent(change.Interval)} {(change.Interval < 0 ? "faster" : "slower")}"),
            (change.Range, $"shoot {Percent(change.Range)} {(change.Range > 0 ? "farther" : "less far")}"),
            (change.Attack, $"do {Percent(change.Attack)} {(change.Attack > 0 ? "more" : "less")} damage"),
            (change.Armour, $"have {Math.Abs(change.Armour)} {(change.Armour > 0 ? "more" : "less")} armour"),
            (change.Blows, $"do {Percent(change.Blows)} {(change.Blows > 0 ? "more" : "less")} damage with blows"),
            (change.Aim, $"hit {Number(Math.Abs(change.Aim) / 100f)} {(change.Aim > 0 ? "more" : "fewer")} times in 100 shots"),
            (change.Shots, $"do {Percent(change.Shots)} {(change.Shots > 0 ? "more" : "less")} damage with shots"),
            (change.Supply, $"have {Percent(change.Supply)} {(change.Supply > 0 ? "more" : "fewer")} shots"),
        ];
        return Listed([.. all.Where(entry => entry.Amount != 0).Select(entry => entry.Text)]);

        static string Percent(int share) => $"{Number(Math.Abs(share) / 100f)}%";
    }

    /// <summary>Like "one, two and three".</summary>
    public static string Listed(string[] texts) => Listed(texts, "and");

    /// <summary>The same for whoever has a choice, like "Weaponsmith, Armourer or Fletcher".</summary>
    public static string OneOf(string[] texts) => Listed(texts, "or");

    private static string Listed(string[] texts, string last) => texts.Length < 2 ? string.Concat(texts) : $"{string.Join(", ", texts[..^1])} {last} {texts[^1]}";

    /// <summary>Tiles on the battlefield and seconds are counted in thousandths.</summary>
    public static string Tenths(int thousandths) => Number(thousandths / 1000f);

    /// <summary>Like "4 tiles farther".</summary>
    /// <param name="isMore">If it comes on top of something, like "another tile farther".</param>
    public static string Farther(int points, bool isMore = false) => points == Torus.StraightStep
        ? $"{(isMore ? "another" : "1")} tile farther"
        : $"{(isMore ? "another " : string.Empty)}{Tiles(points)} tiles farther";

    /// <summary>So many tiles of open ground on the world map.</summary>
    private static string Tiles(int points) => Number((float)points / Torus.StraightStep);

    public static string Number(float value) => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{value:0.#}");
}
