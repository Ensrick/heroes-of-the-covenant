using Covenant.Core.Balance;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Content;

/// <summary>Rules a JSON schema cannot express: ranges and references between records.</summary>
internal static class ContentChecks
{
    /// <summary>Nobody sees farther than this, in movement points over open ground.</summary>
    private const int MostSight = 60 * Torus.StraightStep;

    /// <summary>No traveller stays anywhere for more turns by themselves, and no building keeps them for more on top.</summary>
    private const int MostStay = 100;

    /// <summary>The land of a castle reaches no farther than this.</summary>
    private const int MostLand = 40 * Torus.StraightStep;

    /// <summary>Events reach no farther than this, in tiles. That is half of the largest map, so all of it.</summary>
    private const int MostTiles = MapFile.LargestSize / 2;

    public static IEnumerable<string> Run(GameContent content)
    {
        IEnumerable<string> problems = CheckRules(content.Rules)
            .Concat(content.Elements.Values.OrderBy(element => element.Id, StringComparer.Ordinal).SelectMany(element => CheckElement(element, content)))
            .Concat(CheckStartingArmy("rules", content.Rules.StartingArmy, content))
            .Concat(CheckCaptives(content.Rules.Captives, content))
            .Concat(content.Faiths.Values.OrderBy(faith => faith.Id, StringComparer.Ordinal).SelectMany(faith => CheckFaith(faith, content)))
            .Concat(content.Cultures.Values.OrderBy(culture => culture.Id, StringComparer.Ordinal).SelectMany(culture => CheckCulture(culture, content)))
            .Concat(content.Cultures.Count > 0 && content.OpenCultures().Count == 0 ? ["cultures: all of them are kept for later, so nobody can play."] : [])
            .Concat(CheckRaces([.. content.Races.Values.OrderBy(race => race.Id, StringComparer.Ordinal)]))
            .Concat(BranchChecks.Run(content))
            .Concat(KitChecks.Run(content))
            .Concat(MountChecks.Run(content))
            .Concat(StyleChecks.Run(content))
            .Concat(ThemeChecks.Run(content))
            .Concat(LoreFiles.CheckUse(content))
            .Concat(content.Factions.Values.OrderBy(faction => faction.Id, StringComparer.Ordinal).SelectMany(faction => CheckFaction(faction, content)));
        foreach (TerrainDef terrain in content.Terrains.Values.OrderBy(terrain => terrain.Id, StringComparer.Ordinal))
        {
            problems = problems
                .Concat(InRange(terrain.Id, "moveCost", terrain.MoveCost, 0, 500))
                .Concat(IsColor(terrain.Id, terrain.Color));
        }

        foreach (LandscapeDef landscape in content.Landscapes.Values.OrderBy(landscape => landscape.Id, StringComparer.Ordinal))
        {
            // Everybody needs open ground to begin on, and a way to the others.
            problems = problems
                .Concat(InRange(landscape.Id, "sea", landscape.Sea, 0, 40))
                .Concat(InRange(landscape.Id, "hills", landscape.Hills, 0, 40))
                .Concat(InRange(landscape.Id, "mountains", landscape.Mountains, 0, 20))
                .Concat(InRange(landscape.Id, "woods", landscape.Woods, 0, 100))
                .Concat(InRange(landscape.Id, "marshes", landscape.Marshes, 0, 100));
        }

        foreach (UnitDef unit in content.Units.Values.OrderBy(unit => unit.Id, StringComparer.Ordinal))
        {
            problems = problems.Concat(CheckUnit(unit, content));
        }

        return problems
            .Concat(ReplacementChecks.Run(content))
            .Concat(content.Places.Values.OrderBy(place => place.Id, StringComparer.Ordinal).SelectMany(place => CheckPlace(place, content)))
            .Concat(content.Buildings.Values.OrderBy(building => building.Id, StringComparer.Ordinal).SelectMany(building => CheckBuilding(building, content)))
            .Concat(BuildingChecks.Run(content))
            .Concat(CheckWhoBringsBack(content))
            .Concat(content.Spells.Values.OrderBy(spell => spell.Id, StringComparer.Ordinal).SelectMany(spell => CheckSpell(spell, content)))
            .Concat(content.Artifacts.Values.OrderBy(artifact => artifact.Id, StringComparer.Ordinal).SelectMany(CheckArtifact))
            .Concat(content.Skills.Values.OrderBy(skill => skill.Id, StringComparer.Ordinal).SelectMany(skill => CheckSkill(skill).Concat(SchoolChecks.CheckSkill(skill, content))))
            .Concat(AbilityChecks.Run(content))
            .Concat(content.Sprites.Values.Where(sprites => !sprites.FigureOnly).Select(sprites => sprites.Unit).Where(unit => content.ShownAs(unit) is null).Distinct().Order(StringComparer.Ordinal).Select(unit => $"sprites.json: unknown unit '{unit}'."))
            .Concat(content.Sprites.Keys.Select(key => key.Culture).OfType<string>().Where(culture => !content.Cultures.ContainsKey(culture)).Distinct().Order(StringComparer.Ordinal)
                .Select(culture => $"sprites.json: unknown culture '{culture}'."))
            .Concat(SpriteFiles.CheckUse(content))
            .Concat(content.Sprites.Keys.Where(key => key.Lord && content.ShownAs(key.Unit) is { Role: not UnitRole.Champion }).Select(SpriteFiles.NameOf).Order(StringComparer.Ordinal)
                .Select(name => $"{name}: only champions can be lords, so there cannot be a 'lord'."))
            .Concat(content.Rules.Travellers.Bands > 0 && !content.Units.Values.Any(unit => unit.Mercenary)
                ? (string[])["rules: travellers.bands needs units that travel as mercenaries."] : [])
            .Concat(content.Landscapes.Count == 0 ? (string[])["Random worlds need a landscape."] : [])
            .Concat(MapGenerator.WantedPlaces
                .Where(wanted => !content.Places.Values.Any(place => (place.Kind, place.Tier) == wanted))
                .Select(wanted => $"Random worlds need a {wanted.Kind.ToString().ToLowerInvariant()} of tier {wanted.Tier}."))
            .Concat(CheckNames(ContentNames.Of(content)));
    }

    /// <summary>A letter and its accent have to be one sign in every name of a pack.</summary>
    public static IEnumerable<string> CheckNames(IEnumerable<(string Id, string Name)> names) =>
        names.Where(entry => entry.Name.Any(IsLooseAccent)).Distinct()
            .Select(entry => $"{entry.Id}: a letter of the name '{entry.Name}' and its accent are two signs. Write both as one.");

    /// <summary>
    /// Whether this is an accent that some programs write behind its letter, instead of one sign for both. The two look the same as one,
    /// but a name with them is cut between the letter and its accent where there is little room, and stands in another place in lists.
    /// </summary>
    public static bool IsLooseAccent(char letter) => letter is >= '\u0300' and <= '\u036F';

    public static IEnumerable<string> CheckSquads(string id, IEnumerable<SquadSpec> squads, GameContent content)
    {
        foreach (SquadSpec squad in squads)
        {
            if (!content.Units.ContainsKey(squad.Unit))
            {
                yield return $"{id}: unknown unit '{squad.Unit}'.";
            }
            else if (squad.Level is < 1 or > Combat.MaximumLevel)
            {
                yield return $"{id}: '{squad.Unit}' cannot be level {squad.Level}.";
            }
        }
    }

    /// <summary>Whether the events of a map or save are made of things that exist.</summary>
    public static IEnumerable<string> CheckEvents(IReadOnlyList<MapEvent> events, GameContent content)
    {
        foreach (string twice in events.GroupBy(planned => planned.Id).Where(group => group.Count() > 1).Select(group => group.Key))
        {
            yield return $"event id '{twice}' is used twice.";
        }

        foreach (MapEvent planned in events)
        {
            string id = $"event '{planned.Name}'";
            (EventCause when, EventEffect then) = (planned.When, planned.Then);
            foreach (string problem in (string[])
                [
                    .. InRange(id, "turn", when.Turn, 1, 10_000),
                    .. InRange(id, "within", when.Within ?? 0, 0, MostTiles),
                    .. InRange(id, "gold", then.Gold, -100_000, 100_000),
                    .. InRange(id, "reveals", then.Reveals, 0, MostTiles),
                    .. InRange(id, "troops", then.Troops?.Count ?? 0, 0, MapFile.MostSquads),
                    .. InRange(id, "creatures", then.Creatures?.Count ?? 0, 0, MapFile.MostSquads),
                    .. CheckSquads(id, [.. then.Troops ?? [], .. then.Creatures ?? []], content),
                ])
            {
                yield return problem;
            }

            // It never happens to a computer player, so it would be unfair.
            if (planned.IsLesson && (then.Message.Length == 0 || then.Gold != 0 || then.Reveals != 0 || then.Troops is { Count: > 0 } || then.Creatures is { Count: > 0 } || then.Ending != EventEnding.None))
            {
                yield return $"{id} explains the game, so it needs a message and cannot do anything else.";
            }
        }
    }

    /// <summary>Whether the events of a map or save can ever happen. While somebody works on a map, they can speak of things that are gone.</summary>
    public static IEnumerable<string> CheckCauses(IReadOnlyList<MapEvent> events, int players, IReadOnlyList<string> sites)
    {
        foreach (MapEvent planned in events)
        {
            EventCause when = planned.When;
            if (IsGone(when.Player) || IsGone(when.Fallen))
            {
                yield return $"event '{planned.Name}' speaks of a faction that is not on the map.";
            }

            if (when.Holds is { } place && !sites.Contains(place))
            {
                yield return $"event '{planned.Name}' waits for a place that is not on the map.";
            }

            if (!planned.IsLesson && events.FirstOrDefault(other => other.Id == when.After) is { IsLesson: true })
            {
                yield return $"event '{planned.Name}' waits for one that explains the game, which never happens to the computer.";
            }

            // A chain with more links than there are events goes round in a circle.
            string? earlier = when.After;
            for (int link = 0; link < events.Count && earlier is not null; link++)
            {
                MapEvent? before = events.FirstOrDefault(other => other.Id == earlier);
                if (before is null)
                {
                    yield return $"event '{planned.Name}' waits for an event that is not on the map.";
                }

                earlier = before?.When.After;
            }

            if (earlier is not null)
            {
                yield return $"event '{planned.Name}' waits for itself.";
            }
        }

        bool IsGone(int? player) => player is { } number && (number < 0 || number >= players);
    }

    /// <summary>Also for the factions in maps and saves, which need not be ready-made ones.</summary>
    /// <param name="isPlaying">
    /// Whether they are in a game that runs already. Those keep their people, wherever a race may stand in for another today: a pack
    /// that changes its mind about that ends no game.
    /// </param>
    public static IEnumerable<string> CheckFaction(FactionDef faction, GameContent content, bool isPlaying = false)
    {
        foreach (string problem in IsColor(faction.Id, faction.Color))
        {
            yield return problem;
        }

        if (!content.Faiths.ContainsKey(faction.Faith))
        {
            yield return $"{faction.Id}: unknown faith '{faction.Faith}'.";
        }

        if (faction.Races.Count != FactionDef.RacePicks)
        {
            yield return $"{faction.Id}: {faction.Races.Count} races were picked instead of {FactionDef.RacePicks}. The same one may be picked again.";
        }

        if (!content.Cultures.TryGetValue(faction.Culture, out CultureDef? culture))
        {
            yield return isPlaying ? $"no loaded pack provides the culture '{faction.Culture}'." : $"{faction.Id}: unknown culture '{faction.Culture}'.";
            yield break;
        }

        // A race of the culture is fine even where another one stands in for it: a new game sees to that, and an older one goes on with it.
        // It also goes on with a race that somebody there has joined, whatever the culture has.
        IReadOnlyList<string> there = content.Faiths.TryGetValue(faction.Faith, out FaithDef? faith) ? content.RacesFor(faith, culture) : [];
        foreach (string race in faction.Races.Distinct().Where(race => !culture.Races.Contains(race) && !there.Contains(race)))
        {
            BranchDef? branch = content.Races.GetValueOrDefault(race)?.Branch;
            if (isPlaying && (content.JoinedRaces.Values.Any(old => old.Joined == race) || (branch is not null && culture.Races.Contains(branch.Of))))
            {
                continue;
            }

            yield return branch is not null
                ? $"{faction.Id}: a faction of the faith '{faction.Faith}' and the culture '{culture.Id}' cannot have the race '{race}'."
                : $"{faction.Id}: the culture '{culture.Id}' has no race '{race}'.";
        }
    }

    private static IEnumerable<string> CheckRules(GameRules rules) =>
    [
        .. InRange("rules", "rollMinimum", rules.RollMinimum, 1, FixedMath.Whole),
        .. InRange("rules", "rollMaximum", rules.RollMaximum, FixedMath.Whole, 5 * FixedMath.Whole),
        .. InRange("rules", "criticalChance", rules.CriticalChance, 0, FixedMath.Whole),
        .. InRange("rules", "criticalDamage", rules.CriticalDamage, FixedMath.Whole, 5 * FixedMath.Whole),
        .. InRange("rules", "advantageDamage", rules.AdvantageDamage, FixedMath.Whole, 2 * FixedMath.Whole),
        .. InRange("rules", "troopGrowth", rules.TroopGrowth, 0, FixedMath.Whole),
        .. InRange("rules", "championGrowth", rules.ChampionGrowth, 0, FixedMath.Whole),
        .. InRange("rules", "healingPerTurn", rules.HealingPerTurn, 0, FixedMath.Whole),
        .. InRange("rules", "refund", rules.Refund, 0, FixedMath.Whole),
        .. InRange("rules", "mountsLive", rules.MountsLive, 0, FixedMath.Whole),
        .. InRange("rules", "mostAvoidance", rules.MostAvoidance, 0, FixedMath.Whole - 1),
        .. InRange("rules", "heroTraining", rules.HeroTraining, 0, 10),
        .. InRange("rules", "startingGold", rules.StartingGold, 0, 1_000_000),
        .. InRange("rules", "trade.surplusStep", rules.Trade.SurplusStep, 1, 1000),
        .. InRange("rules", "trade.discount", rules.Trade.Discount, 0, FixedMath.Whole),
        .. InRange("rules", "trade.shortageStep", rules.Trade.ShortageStep, 1, 1000),
        .. InRange("rules", "trade.surcharge", rules.Trade.Surcharge, 0, 10 * FixedMath.Whole),
        .. InRange("rules", "trade.foodPrice", rules.Trade.FoodPrice, FixedMath.Whole / 10, FixedMath.Whole),
        .. InRange("rules", "trade.rawPrice", rules.Trade.RawPrice, 0, FixedMath.Whole),
        .. InRange("rules", "food.followers", rules.Food.Followers, 1, 1000),
        .. InRange("rules", "food.leave", rules.Food.Leave, 0, FixedMath.Whole),
        .. InRange("rules", "food.starve", rules.Food.Starve, 0, FixedMath.Whole - Math.Clamp(rules.Food.Leave, 0, FixedMath.Whole)),
        .. InRange("rules", "food.weaken", rules.Food.Weaken, 0, FixedMath.Whole),
        .. InRange("rules", "lord.experience", rules.Lord.Experience, 0, 10 * FixedMath.Whole),
        .. InRange("rules", "lord.relief", rules.Lord.Relief, 0, FixedMath.Whole),
        .. InRange("rules", "skills.ranks", rules.Skills.Ranks, 1, 10),
        .. InRange("rules", "skills.ownRanks", rules.Skills.OwnRanks, rules.Skills.Ranks, 10),
        .. InRange("rules", "studies.first", rules.Studies.First, 0, 100_000),
        .. InRange("rules", "studies.next", rules.Studies.Next, 0, 100_000),
        .. InRange("rules", "studies.more", rules.Studies.More, 0, 100_000),
        .. InRange("rules", "studies.turns", rules.Studies.Turns, 1, MostStay),
        .. InRange("rules", "healers.price", rules.Healers.Price, 0, 10 * FixedMath.Whole),
        .. InRange("rules", "healers.perLevel", rules.Healers.PerLevel, 0, 100_000),
        .. CheckInjuries("champions", rules.Injuries.Champions),
        .. CheckInjuries("squads", rules.Injuries.Squads),
        .. InRange("rules", "surcharges.wary", rules.Surcharges.Wary, 0, rules.Surcharges.Distant),
        .. InRange("rules", "surcharges.distant", rules.Surcharges.Distant, rules.Surcharges.Wary, 10 * FixedMath.Whole),
        .. InRange("rules", "opponent.siteOdds", rules.Opponent.SiteOdds, 0, 10 * FixedMath.Whole),
        .. InRange("rules", "opponent.rivalOdds", rules.Opponent.RivalOdds, 0, 10 * FixedMath.Whole),
        .. InRange("rules", "opponent.placeOdds", rules.Opponent.PlaceOdds, 0, 10 * FixedMath.Whole),
        .. InRange("rules", "opponent.plannedTurns", rules.Opponent.PlannedTurns, 0, 1000),
        .. InRange("rules", "opponent.payback", rules.Opponent.Payback, 0, 1000),
        .. InRange("rules", "opponent.buildingOdds", rules.Opponent.BuildingOdds, 0, FixedMath.Whole),
        .. InRange("rules", "opponent.patience", rules.Opponent.Patience, 0, 1000),
        .. InRange("rules", "opponent.dangerOdds", rules.Opponent.DangerOdds, FixedMath.Whole, 100 * FixedMath.Whole),
        .. InRange("rules", "opponent.focusOdds", rules.Opponent.FocusOdds, 0, FixedMath.Whole),
        .. InRange("rules", "opponent.guards", rules.Opponent.Guards, 0, 100),
        .. InRange("rules", "opponent.creatureOdds", rules.Opponent.CreatureOdds, 0, FixedMath.Whole),
        .. InRange("rules", "opponent.creaturesAfter", rules.Opponent.CreaturesAfter, 0, 1000),
        .. InRange("rules", "opponent.ownOdds", rules.Opponent.OwnOdds, 0, FixedMath.Whole),
        .. InRange("rules", "opponent.favouredLots", rules.Opponent.FavouredLots, 1, 100),
        .. InRange("rules", "opponent.latestPatience", rules.Opponent.LatestPatience, 0, 1000),
        .. InRange("rules", "opponent.reserve", rules.Opponent.Reserve, 1, 1000),
        .. InRange("rules", "opponent.squadsFirst", rules.Opponent.SquadsFirst, 0, 1000),
        .. InRange("rules", "opponent.skillMarch", rules.Opponent.SkillMarch, 0, 10 * FixedMath.Whole),
        .. InRange("rules", "opponent.skillHealing", rules.Opponent.SkillHealing, 0, 10 * FixedMath.Whole),
        .. InRange("rules", "opponent.skillSight", rules.Opponent.SkillSight, 0, 10 * FixedMath.Whole),
        .. InRange("rules", "opponent.skillLoot", rules.Opponent.SkillLoot, 0, 1000),
        .. InRange("rules", "opponent.gearAfter", rules.Opponent.GearAfter, 0, 1000),
        .. InRange("rules", "opponent.fullArmy", rules.Opponent.FullArmy, 1, 1000),
        .. InRange("rules", "opponent.latePayback", rules.Opponent.LatePayback, 0, 1000),
        .. InRange("rules", "opponent.healAt", rules.Opponent.HealAt, 0, FixedMath.Whole),
        .. InRange("rules", "opponent.templeAfter", rules.Opponent.TempleAfter, 1, 1000),
        .. InRange("rules", "opponent.heroPremium", rules.Opponent.HeroPremium, 0, 10 * FixedMath.Whole),
        .. InRange("rules", "opponent.workshopsAfter", rules.Opponent.WorkshopsAfter, 0, 1000),
        .. InRange("rules", "opponent.workshopTurns", rules.Opponent.WorkshopTurns, 0, 1000),
        .. InRange("rules", "opponent.workshopWorth", rules.Opponent.WorkshopWorth, 0, 100 * FixedMath.Whole),
        .. InRange("rules", "opponent.enchantingWorth", rules.Opponent.EnchantingWorth, 0, 100 * FixedMath.Whole),
        .. InRange("rules", "opponent.studyWorth", rules.Opponent.StudyWorth, 0, 100 * FixedMath.Whole),
        .. InRange("rules", "opponent.studyAbsence", rules.Opponent.StudyAbsence, 0, FixedMath.Whole),
        .. InRange("rules", "opponent.schoolsAfter", rules.Opponent.SchoolsAfter, 0, 1000),
        .. InRange("rules", "opponent.siegeOdds", rules.Opponent.SiegeOdds, 0, 10 * FixedMath.Whole),
        .. InRange("rules", "opponent.siegeHaste", rules.Opponent.SiegeHaste, 0, FixedMath.Whole),
        .. InRange("rules", "opponent.scoutAfter", rules.Opponent.ScoutAfter, 0, 1000),
        .. InRange("rules", "opponent.remembers", rules.Opponent.Remembers, 0, 1000),
        .. rules.Difficulties.SelectMany(level => InRange("rules", $"the income of the difficulty '{level.Id}'", level.Income, 0, 10 * FixedMath.Whole)),
        .. rules.Difficulties.SelectMany(level => InRange("rules", $"the rivalOdds of the difficulty '{level.Id}'", level.RivalOdds ?? 0, 0, 10 * FixedMath.Whole)),
        .. rules.Difficulties.SelectMany(level => InRange("rules", $"the home of the difficulty '{level.Id}'", level.Home ?? 0, 0, FixedMath.Whole)),
        .. rules.Difficulties.DistinctBy(level => level.Id).Count() < rules.Difficulties.Count || !rules.Difficulties.Any(level => level.IsFair)
            ? (string[])["rules: every difficulty needs its own id, and one of them has to be fair."]
            : [],
        .. rules.Difficulties.Count(level => level.Usual) > 1 ? (string[])["rules: only one difficulty can be the usual one."] : [],
        .. InRange("rules", "wild.refillTurns", rules.Wild.RefillTurns, 1, 1000),
        .. InRange("rules", "wild.bandOdds", rules.Wild.BandOdds, 0, FixedMath.Whole),
        .. InRange("rules", "wild.bandsPerStart", rules.Wild.BandsPerStart, 0, 20),
        .. InRange("rules", "wild.turnsPerTier", rules.Wild.TurnsPerTier, 0, 1000),
        .. InRange("rules", "wild.turnsPerLevel", rules.Wild.TurnsPerLevel, 1, 1000),
        .. CheckLevels(rules.Wild.Levels),
        .. InRange("rules", "wild.fightOdds", rules.Wild.FightOdds, 0, 10 * FixedMath.Whole),
        .. InRange("rules", "wild.range", rules.Wild.Range, 0, 100_000),
        .. InRange("rules", "wild.roam", rules.Wild.Roam, Torus.StraightStep, 40 * Torus.StraightStep),
        .. InRange("rules", "wild.artifactTier", rules.Wild.ArtifactTier, 1, 10),
        .. InRange("rules", "wild.squadsPerTier", rules.Wild.SquadsPerTier, 0, MapFile.MostGuards / (PlaceDef.HighestTier - 1)),
        .. rules.Raids is not { } raids ? (string[])[] :
        [
            .. InRange("rules", "raids.from", raids.From, 1, 10_000),
            .. InRange("rules", "raids.odds", raids.Odds, 0, FixedMath.Whole),
            .. InRange("rules", "raids.squads", raids.Squads, 1, MapFile.MostGuards),
            .. InRange("rules", "raids.range", raids.Range, 0, 100_000),
            .. InRange("rules", "raids.takenTurns", raids.TakenTurns, 0, 1000),
            .. InRange("rules", "raids.pillagedTurns", raids.PillagedTurns, 1, raids.RazedTurns),
            .. InRange("rules", "raids.razedTurns", raids.RazedTurns, raids.PillagedTurns, 1000),
            .. InRange("rules", "raids.razeOdds", raids.RazeOdds, 0, FixedMath.Whole),
        ],
        .. rules.Sieges is not { } sieges ? (string[])[] :
        [
            .. InRange("rules", "sieges.price", sieges.Price, 0, 100_000),
            .. InRange("rules", "sieges.turns", sieges.Turns, 0, 100),
        ],
        .. rules.Rewards is not { } rewards ? (string[])[] :
        [
            .. InRange("rules", "rewards.least", rewards.Least, 1, rewards.Most),
            .. InRange("rules", "rewards.most", rewards.Most, rewards.Least, 100_000),
            .. InRange("rules", "rewards.setOdds", rewards.SetOdds, 0, FixedMath.Whole),
        ],
        .. InRange("rules", "sight.army", rules.Sight.Army, 4 * Torus.StraightStep, MostSight),
        .. InRange("rules", "sight.homeland", rules.Sight.Homeland, 0, 200 * Torus.StraightStep),
        .. InRange("rules", "sight.smallest", rules.Sight.Smallest, CampaignView.SmallestVisibility, MostSight),
        .. InRange("rules", "sight.perSquad", rules.Sight.PerSquad, 0, MostSight),
        .. InRange("rules", "resistance.perElement", rules.Resistance.PerElement, 0, FixedMath.Whole),
        .. InRange("rules", "resistance.most", rules.Resistance.Most, 0, FixedMath.Whole),
        .. InRange("rules", "followers.fame", rules.Followers.Fame, 1, 1000),
        .. InRange("rules", "followers.villageKeeps", rules.Followers.VillageKeeps, 0, 1000),
        .. InRange("rules", "followers.march", rules.Followers.March, 100, 3000),
        .. InRange("rules", "followers.fleeLeast", rules.Followers.FleeLeast, 0, rules.Followers.FleeMost),
        .. InRange("rules", "followers.fleeMost", rules.Followers.FleeMost, rules.Followers.FleeLeast, FixedMath.Whole),
        .. InRange("rules", "garrisons.needs", rules.Garrisons.Needs, 0, rules.Garrisons.ArmyNeeds),
        .. InRange("rules", "garrisons.armyNeeds", rules.Garrisons.ArmyNeeds, rules.Garrisons.Needs, FixedMath.Whole),
        .. InRange("rules", "garrisons.homeTurns", rules.Garrisons.HomeTurns, 1, 100),
        .. InRange("rules", "garrisons.homeNewOwner", rules.Garrisons.HomeNewOwner, 1, 100),
        .. InRange("rules", "garrisons.homeLevelTurns", rules.Garrisons.HomeLevelTurns, 0, 1000),
        .. InRange("rules", "travellers.bands", rules.Travellers.Bands, 0, 10),
        .. InRange("rules", "travellers.merchants", rules.Travellers.Merchants, 0, 10),
        .. InRange("rules", "travellers.first", rules.Travellers.First, 2, 1000),
        .. InRange("rules", "travellers.stay", rules.Travellers.Stay, 1, rules.Travellers.StayMost),
        .. InRange("rules", "travellers.stayMost", rules.Travellers.StayMost, rules.Travellers.Stay, MostStay),
        .. InRange("rules", "travellers.roamLeast", rules.Travellers.RoamLeast, 1, rules.Travellers.RoamMost),
        .. InRange("rules", "travellers.roamMost", rules.Travellers.RoamMost, rules.Travellers.RoamLeast, 1000),
        .. InRange("rules", "travellers.march", rules.Travellers.March, 100, 3000),
        .. InRange("rules", "travellers.squads", rules.Travellers.Squads, 1, MapFile.MostSquads),
        .. InRange("rules", "travellers.tradeTurns", rules.Travellers.TradeTurns, 1, 1000),
        .. InRange("rules", "travellers.tradePrice", rules.Travellers.TradePrice, 0, 100_000),
        .. InRange("rules", "travellers.sets", rules.Travellers.Sets, 0, KitChecks.MostWares),
        .. InRange("rules", "travellers.setPrice", rules.Travellers.SetPrice, 1, 100_000),
        .. InRange("rules", "travellers.blessingPrice", rules.Travellers.BlessingPrice, 0, 100_000),
        .. InRange("rules", "travellers.setTurns", rules.Travellers.SetTurns, 1, 1000),
        .. InRange("rules", "spies.reach", rules.Spies.Reach, 0, MostSight),
        .. InRange("rules", "spies.turns", rules.Spies.Turns, 1, 10),
        .. InRange("rules", "spies.guess", rules.Spies.Guess, 1, 10_000),
        .. InRange("rules", "scrying.reach", rules.Scrying.Reach, 0, MostSight),
        .. InRange("rules", "scrying.sight", rules.Scrying.Sight, 0, MostSight),
        .. InRange("rules", "travellers.trade.surplusStep", rules.Travellers.Trade.SurplusStep, 1, 1000),
        .. InRange("rules", "travellers.trade.discount", rules.Travellers.Trade.Discount, 0, FixedMath.Whole),
        .. InRange("rules", "travellers.trade.shortageStep", rules.Travellers.Trade.ShortageStep, 1, 1000),
        .. InRange("rules", "travellers.trade.surcharge", rules.Travellers.Trade.Surcharge, 0, 10 * FixedMath.Whole),
        .. rules.Travellers.Trade.FoodPrice == rules.Trade.FoodPrice ? [] : (string[])["rules: travellers.trade.foodPrice has to be the same as trade.foodPrice."],
        .. rules.Travellers.Trade.RawPrice == rules.Trade.RawPrice ? [] : (string[])["rules: travellers.trade.rawPrice has to be the same as trade.rawPrice."],
        .. InRange("rules", "levels.first", rules.Levels.First, 1, 2000),
        .. InRange("rules", "levels.step", rules.Levels.Step, 1, 2000),
        .. InRange("rules", "sharing.absent", rules.Sharing.Absent, 0, 100),
        .. InRange("rules", "sharing.usual", rules.Sharing.Usual, 1, 100),
        .. InRange("rules", "experienceByRaces, the number of entries,", rules.ExperienceByRaces.Count, FactionDef.RacePicks, FactionDef.RacePicks),
        .. rules.ExperienceByRaces.SelectMany(share => InRange("rules", "experienceByRaces", share, 0, FixedMath.Whole)),
        .. InRange("rules", "charge.speed", rules.Charge.Speed, 0, 2 * FixedMath.Whole),
        .. InRange("rules", "charge.least", rules.Charge.Least, 1, FixedMath.Whole),
        .. InRange("rules", "charge.drain", rules.Charge.Drain, 100, 10 * FixedMath.Whole),
        .. InRange("rules", "charge.braceMs", rules.Charge.BraceMs, 0, 10_000),
        .. InRange("rules", "charge.braceDamage", rules.Charge.BraceDamage, 0, 10 * FixedMath.Whole),
        .. CheckPoise(rules.Poise),
        .. CheckChange("rules", "equipment.shield", rules.Equipment.Shield),
        .. Kit.Kinds.Where(kind => rules.Equipment.Steps?.Of(kind) is not null).SelectMany(kind => (IEnumerable<string>)
        [
            .. CheckChange("rules", $"equipment.steps.{KitChecks.NameOf(kind)}.change", rules.Equipment.Steps!.Of(kind)!.Change),
            .. InRange("rules", $"equipment.steps.{KitChecks.NameOf(kind)}.price", rules.Equipment.Steps.Of(kind)!.Price, 1, FixedMath.Whole),
        ]),
        .. KitChecks.CheckCraft(rules.Equipment),
        .. InRange("rules", "pricing.squads", rules.Pricing.Squads, 1, 20),
        .. InRange("rules", "pricing.seconds", rules.Pricing.Seconds, 1, 300),
        .. InRange("rules", "pricing.closingSpeed", rules.Pricing.ClosingSpeed, 500, 8000),
        .. InRange("rules", "pricing.collisions", rules.Pricing.Collisions, 0, 20),
        .. InRange("rules", "pricing.mana", rules.Pricing.Mana, 0, 10 * FixedMath.Whole),
        .. InRange("rules", "pricing.skills", rules.Pricing.Skills, 0, 2 * FixedMath.Whole),
        .. InRange("rules", "pricing.abilities", rules.Pricing.Abilities, 0, 2 * FixedMath.Whole),
        .. InRange("rules", "pricing.burst", rules.Pricing.Burst, 0, 10 * FixedMath.Whole),
        .. InRange("rules", "pricing.burnt", rules.Pricing.Burnt, 0, 2 * FixedMath.Whole),
    ];

    private static IEnumerable<string> CheckPoise(PoiseRules poise) =>
    [
        .. InRange("rules", "poise.mass", poise.Mass, 0, FixedMath.Whole),
        .. InRange("rules", "poise.health", poise.Health, 0, FixedMath.Whole),
        .. InRange("rules", "poise.defence", poise.Defence, 0, FixedMath.Whole),
        .. poise.Mass + poise.Health + poise.Defence == FixedMath.Whole ? (string[])[] : ["rules: poise.mass, poise.health and poise.defence have to add up to 10000."],
        .. InRange("rules", "poise.usualMass", poise.UsualMass, 1, 10_000),
        .. InRange("rules", "poise.usualHealth", poise.UsualHealth, 1, 100_000),
        .. InRange("rules", "poise.blow", poise.Blow, 0, 5 * FixedMath.Whole),
        .. InRange("rules", "poise.shot", poise.Shot, 0, 5 * FixedMath.Whole),
        .. InRange("rules", "poise.charge", poise.Charge, 0, 5 * FixedMath.Whole),
        .. InRange("rules", "poise.roll", poise.Roll, 0, FixedMath.Whole / 2),
        .. poise.Limits.Count == (int)Stagger.Flung && poise.Limits[0] > 0 && poise.Limits.Zip(poise.Limits.Skip(1)).All(pair => pair.First < pair.Second)
            ? (string[])[] : [$"rules: poise.limits needs {(int)Stagger.Flung} numbers above 0 that grow, one for each kind of stagger."],
        .. poise.Limits.SelectMany(limit => InRange("rules", "poise.limits", limit, 1, 100 * FixedMath.Whole)),
        .. InRange("rules", "poise.reelMs", poise.ReelMs, 0, 10_000),
        .. InRange("rules", "poise.throwMs", poise.ThrowMs, 0, 10_000),
        .. InRange("rules", "poise.downMs", poise.DownMs, 0, 10_000),
        .. InRange("rules", "poise.steadyMs", poise.SteadyMs, 0, 60_000),
        .. InRange("rules", "poise.throw", poise.Throw, 0, 5000),
        .. InRange("rules", "poise.narrow", poise.Narrow, 0, FixedMath.Whole),
        .. InRange("rules", "poise.composureMs", poise.ComposureMs, 0, 60_000),
        .. InRange("rules", "poise.interruptions", poise.Interruptions, 1, 100),
    ];

    private static IEnumerable<string> CheckElement(ElementDef element, GameContent content)
    {
        if (element.Opposes == element.Id)
        {
            yield return $"{element.Id}: an element cannot oppose itself.";
        }
        else if (!content.Elements.TryGetValue(element.Opposes, out ElementDef? opposite))
        {
            yield return $"{element.Id}: opposes unknown element '{element.Opposes}'.";
        }
        else if (opposite.Opposes != element.Id)
        {
            yield return $"{element.Id}: opposes {opposite.Id}, but {opposite.Id} opposes {opposite.Opposes}.";
        }

        foreach (string problem in IsColor(element.Id, element.Color))
        {
            yield return problem;
        }
    }

    private static IEnumerable<string> CheckFaith(FaithDef faith, GameContent content)
    {
        if (faith.Elements.Count != 2)
        {
            return [$"{faith.Id}: a faith joins two elements, not {faith.Elements.Count}. A pure faith names the same one twice."];
        }

        return
        [
            .. faith.Elements.Distinct().Where(element => !content.Elements.ContainsKey(element)).Select(element => $"{faith.Id}: unknown element '{element}'."),
            .. content.Faiths.Values.Any(other => other != faith && other.Elements.Count == 2 && other.Joins(faith.Elements[0], faith.Elements[1]))
                ? (string[])[$"{faith.Id}: another faith joins the same two elements."]
                : [],
            .. faith.StartingArmy is { } army ? CheckStartingArmy(faith.Id, army, content) : [],
            .. faith.Color is { } color ? IsColor(faith.Id, color) : [],
        ];
    }

    private static IEnumerable<string> CheckStartingArmy(string id, IReadOnlyList<SquadSpec> army, GameContent content) =>
    [
        .. InRange(id, "startingArmy", army.Count, 1, MapFile.MostSquads),
        .. CheckSquads(id, army, content),
    ];

    private static IEnumerable<string> CheckCaptives(IReadOnlyList<CaptiveDef> captives, GameContent content) =>
    [
        .. captives.SelectMany(some => InRange("rules", "captives.tier", some.Tier, 1, PlaceDef.HighestTier)),
        .. captives.SelectMany(some => InRange("rules", "captives.odds", some.Odds, 0, FixedMath.Whole)),
        .. captives.Where(some => some.Units.Count == 0).Select(some => $"rules: captives of tier {some.Tier} need 'units'."),
        .. captives.SelectMany(some => some.Units).Where(unit => !content.Units.ContainsKey(unit)).Select(unit => $"rules: unknown unit '{unit}' in captives."),
        .. captives.GroupBy(some => some.Tier).Where(group => group.Count() > 1).Select(group => $"rules: the captives of tier {group.Key} are listed twice."),
    ];

    private static IEnumerable<string> CheckCulture(CultureDef culture, GameContent content) =>
    [
        .. culture.Races.Count == 0 ? (string[])[$"{culture.Id}: 'races' needs a race, or nobody can be of this culture."] : [],
        .. culture.Races.Where(race => !content.Races.ContainsKey(race)).Select(race => $"{culture.Id}: unknown race '{race}'."),
        .. culture.Races.GroupBy(race => race).Where(group => group.Count() > 1).Select(group => $"{culture.Id}: the race '{group.Key}' is listed twice."),
        .. culture.StartingRaces is { Count: 0 } ? (string[])[$"{culture.Id}: 'startingRaces' needs at least one family."] : [],
        .. (culture.StartingRaces ?? []).Except(culture.Races).Select(race => $"{culture.Id}: 'startingRaces' names '{race}', which is not in 'races'."),
        .. (culture.StartingRaces ?? []).GroupBy(race => race).Where(group => group.Count() > 1).Select(group => $"{culture.Id}: 'startingRaces' lists '{group.Key}' twice."),
        .. (culture.Customs ?? []).SelectMany(custom => CheckChange(culture.Id, "customs", custom.Change)),
        .. (culture.Customs ?? []).Where(custom => custom.Role is { } role && !content.Units.Values.Any(unit => unit.Conventional && unit.Role == role))
            .Select(custom => $"{culture.Id}: customs concern conventional troops, and none of them is of the role '{custom.Role}'."),
    ];

    private static IEnumerable<string> CheckRaces(IReadOnlyList<RaceDef> races)
    {
        if (races.Count(race => race.Traits is null) != 1)
        {
            yield return "races: exactly one race has no traits. Its troops are those in the unit files.";
        }

        foreach (RaceDef race in races)
        {
            foreach ((string trait, int value) in race.Traits is not { } traits ? [] : ((string, int)[])
                [("health", traits.Health), ("blow", traits.Blow), ("interval", traits.Interval), ("shot", traits.Shot), ("range", traits.Range), ("accuracy", traits.Accuracy),
                    ("mass", traits.Mass), ("speed", traits.Speed), ("radius", traits.Radius), ("reach", traits.Reach), ("size", traits.Size), ("girth", traits.Girth),
                    ("march", traits.March), ("impact", traits.Impact)])
            {
                foreach (string problem in InRange(race.Id, trait, value, FixedMath.Whole / 2, 2 * FixedMath.Whole))
                {
                    yield return problem;
                }
            }

            foreach (string problem in race.Traits is not { } own ? [] : BranchChecks.CheckArmour(race.Id, own.Armour, own.NaturalArmour))
            {
                yield return problem;
            }

            foreach (string problem in race.Deeper is not { } deeper ? []
                : deeper.Count != FactionDef.RacePicks - 1 ? [$"{race.Id}: deeper needs {FactionDef.RacePicks - 1} entries, one for each further pick."]
                : deeper.SelectMany(change => CheckChange(race.Id, "deeper", change)))
            {
                yield return problem;
            }
        }
    }

    private static IEnumerable<string> CheckInjuries(string whose, InjuryChance chance) =>
    [
        .. InRange("rules", $"injuries.{whose}.first", chance.First, 0, FixedMath.Whole),
        .. InRange("rules", $"injuries.{whose}.perLevel", chance.PerLevel, 0, FixedMath.Whole),
        .. InRange("rules", $"injuries.{whose}.most", chance.Most, 0, FixedMath.Whole),
    ];

    /// <summary>
    /// Healers once brought back the fallen as well. A pack from then would leave its players without anybody who does, and they
    /// would only find out when their hero is dead.
    /// </summary>
    private static IEnumerable<string> CheckWhoBringsBack(GameContent content) =>
        content.Buildings.Values.Where(building => building.Healing > 0).MinBy(building => building.Id, StringComparer.Ordinal) is { } healers
            && !content.Buildings.Values.Any(building => building.BringsBack)
            ? [$"{healers.Id}: healers no longer bring fallen heroes back, so some building needs '\"bringsBack\": true', like the first temple of a town."]
            : [];

    private static IEnumerable<string> CheckLevels(IReadOnlyList<LevelRange> ranges) =>
    [
        .. ranges is [{ Distance: 0 }, ..] && ranges.Zip(ranges.Skip(1)).All(pair => pair.First.Distance < pair.Second.Distance)
            ? (string[])[] : ["rules: the distances in wild.levels have to begin with 0 and to grow."],
        .. ranges.SelectMany(range => InRange("rules", "wild.levels.lowest", range.Lowest, 1, range.Highest)),
        .. ranges.SelectMany(range => InRange("rules", "wild.levels.highest", range.Highest, range.Lowest, 100)),
    ];

    private static IEnumerable<string> CheckPlace(PlaceDef place, GameContent content) =>
    [
        .. InRange(place.Id, "land", place.Land, place.Kind == PlaceKind.Castle ? Torus.StraightStep : 0, place.Kind == PlaceKind.Castle ? MostLand : 0),
        .. place is not { Kind: PlaceKind.Castle } || place is { Ceiling: 0, Recruits: 0, Followers: 0, Income: 0, Home.Count: > 0 } && place.Yields == default ? (string[])[]
            : [$"{place.Id}: nobody builds, farms, trades or settles in a castle, so it cannot have 'ceiling', 'recruits', 'followers', 'income' or 'yields', and people have to live there who are its 'home' defence."],
        .. InRange(place.Id, "tier", place.Tier, 1, PlaceDef.HighestTier),
        .. InRange(place.Id, "slots", place.Slots, PlaceDef.FewestSlots, PlaceDef.MostSlots),
        .. InRange(place.Id, "lootMinimum", place.LootMinimum, 0, place.LootMaximum),
        .. InRange(place.Id, "guards", place.Guards.Count, place is { Kind: PlaceKind.Town, Home.Count: > 0 } ? 0 : 1, MapFile.MostGuards),
        .. InRange(place.Id, "home defence, riders and room, with all buildings,", (place.Home?.Count ?? 0) + (place.Riders?.Count ?? 0) + LargestRoom(place, content), 0, MapFile.MostGuards),
        .. (place.Home ?? []).Distinct().Where(unit => !content.Units.TryGetValue(unit, out UnitDef? type) || !type.Conventional)
            .Select(unit => $"{place.Id}: '{unit}' cannot defend its home, because not every people has it."),
        .. place.Home is null || place.Kind is PlaceKind.Village or PlaceKind.Town or PlaceKind.Castle ? (string[])[] : [$"{place.Id}: only in villages, towns and castles do people live who could be its 'home' defence."],
        .. (place.Riders ?? []).Distinct().Where(unit => !content.Units.TryGetValue(unit, out UnitDef? type) || !type.Conventional)
            .Select(unit => $"{place.Id}: '{unit}' cannot ride out, because not every people has it."),
        .. InRange(place.Id, "plunder", place.Plunder, 0, 100_000),
        .. place.Riders is null || place.Kind == PlaceKind.Castle ? (string[])[] : [$"{place.Id}: 'riders' only ride out of castles."],
        .. InRange(place.Id, "garrison", place.Garrison.Count, 0, place.Room),
        .. InRange(place.Id, "workplaces", place.Workplaces, 0, 1000),
        .. place.Workplaces > 0 || place.Ceiling == 0 ? (string[])[] : [$"{place.Id}: something can be built here, so followers need 'workplaces'."],
        .. InRange(place.Id, "ceiling", place.Ceiling, 0, BuildingDef.HighestTier),
        .. InRange(place.Id, "income", place.Income, 0, 10_000),
        .. CheckGoods(place.Id, "yields", place.Yields),
        .. InRange(place.Id, "recruits", place.Recruits, 0, 10),
        .. InRange(place.Id, "followers", place.Followers, 0, 10_000),
        .. InRange(place.Id, "fame", place.Fame, 0, 1000),
        .. InRange(place.Id, "healing", place.Healing, 0, FixedMath.Whole),
        .. place is { BringsBack: true, IsSettled: false } ? (string[])[$"{place.Id}: nobody lives here who could bring anybody back, so it cannot have 'bringsBack'."] : [],
        .. InRange(place.Id, "sight", place.Sight, 0, MostSight),
        .. CheckSquads(place.Id, place.Guards, content),
        .. (place.OtherGuards ?? []).SelectMany(group => InRange(place.Id, "a group in otherGuards", group.Count, 1, MapFile.MostGuards).Concat(CheckSquads(place.Id, group, content))),
        .. place.Most is { } most ? CheckMost(place, most) : [],
        .. CheckSquads(place.Id, place.Garrison, content),
        .. place.Grows is { } growth ? place.Kind == PlaceKind.Castle ? CheckImprovement(place, growth, content) : CheckGrowth(place, growth, content) : [],
        .. InRange(place.Id, "pull", place.Pull, 1, 100),
        .. place.Kind == PlaceKind.Hamlet ? CheckHamlet(place) : place.Raw is null ? [] : [$"{place.Id}: only a hamlet can have 'raw' goods."],
        .. (place.Terrains ?? []).Concat(place.Beside ?? []).Where(terrain => !content.Terrains.ContainsKey(terrain)).Select(terrain => $"{place.Id}: unknown terrain '{terrain}'."),
        .. place.Gate is null or [0, not 0] or [not 0, 0] && place.Gate?.Any(number => Math.Abs(number) > PlaceDef.FarthestGate) != true ? (string[])[]
            : [$"{place.Id}: 'gate' needs two numbers from -{PlaceDef.FarthestGate} to {PlaceDef.FarthestGate}, how far across and how far down, and one of them has to be 0."],
        .. (place.Ground ?? []).All(row => row.Count == 3 && row[1] <= row[2] && row.All(number => Math.Abs(number) <= PlaceDef.FarthestGround)) ? (string[])[]
            : [$"{place.Id}: every row of 'ground' needs three numbers from -{PlaceDef.FarthestGround} to {PlaceDef.FarthestGround}: how far down, the first tile and the last one."],
    ];

    /// <summary>Whoever can hold a lair from the first day has to fit into it. Elsewhere nobody ever joins the guards of nobody, so it would do nothing.</summary>
    private static IEnumerable<string> CheckMost(PlaceDef place, int most)
    {
        int largest = LairChecks.GroupsOf(place).Max(group => group.Count);
        return
        [
            .. place.Kind == PlaceKind.Lair ? (string[])[] : [$"{place.Id}: only a lair can have 'most', because nobody joins the guards of other places."],
            .. InRange(place.Id, "most", most, 1, MapFile.MostGuards),
            .. largest <= most ? (string[])[] : [$"{place.Id}: 'most' is {most}, but one of its groups of guards has {largest} squads."],
        ];
    }

    private static IEnumerable<string> CheckHamlet(PlaceDef place) =>
    [
        .. place is { Ceiling: 0, Recruits: 0, Followers: 0, Fame: 0 } ? (string[])[] : [$"{place.Id}: nobody builds, recruits or lives in a hamlet, so it cannot have 'ceiling', 'recruits', 'followers' or 'fame'."],
        .. place.Raw is null ? [] : InRange(place.Id, "raw.income", place.Raw.Income, 0, 10_000).Concat(CheckGoods(place.Id, "raw.yields", place.Raw.Yields)),
        .. place.Raw is { Income: 0 } raw && raw.Yields == default ? (string[])[$"{place.Id}: something has to come of its 'raw' goods."] : [],
    ];

    /// <summary>A step has to lead to something larger that can keep everything that stands there, and it always takes more followers than the one before.</summary>
    private static IEnumerable<string> CheckGrowth(PlaceDef place, GrowthDef growth, GameContent content) =>
    [
        .. InRange(place.Id, "grows.followers", growth.Followers, 1, 10_000),
        .. InRange(place.Id, "grows.price", growth.Price, 0, 1_000_000),
        .. InRange(place.Id, "grows.turns", growth.Turns, 1, BuildingDef.MostTurns),
        .. place.Ceiling > 0 ? (string[])[] : [$"{place.Id}: a place that grows needs room for buildings, so 'ceiling' must be at least 1."],
        .. content.Places.TryGetValue(growth.Into, out PlaceDef? larger) && larger.Kind == PlaceKind.Town && place.Kind is PlaceKind.Village or PlaceKind.Town
            && larger.Ceiling >= place.Ceiling && larger.Room >= place.Room && (larger.Grows is not { } next || next.Followers > growth.Followers)
            ? (string[])[] : [$"{place.Id}: cannot grow into '{growth.Into}'. It takes a town with as much room for buildings and guards, which needs more followers for its own next step."],
    ];

    /// <summary>Whoever pays for a larger castle gets more people who defend it, and loses nothing. So no castle can ever become one that it was before.</summary>
    private static IEnumerable<string> CheckImprovement(PlaceDef castle, GrowthDef growth, GameContent content) =>
    [
        .. growth.Followers == 0 ? (string[])[] : [$"{castle.Id}: nobody settles in a castle, so 'grows.followers' has to be 0."],
        .. InRange(castle.Id, "grows.price", growth.Price, 0, 1_000_000),
        .. InRange(castle.Id, "grows.turns", growth.Turns, 1, BuildingDef.MostTurns),
        .. content.Places.TryGetValue(growth.Into, out PlaceDef? larger) && larger.Kind == PlaceKind.Castle && larger.Home?.Count > castle.Home?.Count
            && (larger.Riders?.Count ?? 0) >= (castle.Riders?.Count ?? 0) && larger.Land >= castle.Land && larger.Slots >= castle.Slots
            ? (string[])[] : [$"{castle.Id}: cannot become '{growth.Into}'. It takes a castle that more squads defend, and with at least as many riders, land and slots."],
    ];

    /// <summary>All guards who could ever hold a place, with every building that could stand there. They all fight together.</summary>
    private static int LargestRoom(PlaceDef place, GameContent content) =>
        place.Room + content.Buildings.Values.Where(place.HasRoomFor).Sum(building => building.Room);

    /// <summary>What the buildings need from each other is checked by <see cref="BuildingChecks"/>.</summary>
    private static IEnumerable<string> CheckBuilding(BuildingDef building, GameContent content) =>
    [
        .. InRange(building.Id, "tier", building.Tier, 1, BuildingDef.HighestTier),
        .. InRange(building.Id, "price", building.Price, 1, 100_000),
        .. InRange(building.Id, "turns", building.Turns, 1, BuildingDef.MostTurns),
        .. IsHasty(building, content) ? [$"{building.Id}: costs twice as much as what it extends or more, so 'turns' must be at least {content.Buildings[building.After!].Turns}."] : (string[])[],
        .. InRange(building.Id, "income per worker", building.IncomePerWorker, 0, 1000),
        .. CheckGoods(building.Id, "yields per worker", building.YieldsPerWorker),
        .. CheckGoods(building.Id, "needs", building.Needs),
        .. InRange(building.Id, "training", building.Training, 0, 10),
        .. InRange(building.Id, "mana", building.Mana, 0, 1000),
        .. building.Crafts is { } crafts ? Kit.Kinds.SelectMany(kind => InRange(building.Id, $"crafts.{KitChecks.NameOf(kind)}", crafts.Of(kind), 0, KitChecks.MostSteps)) : [],
        .. building.Crafts == new CraftDef() ? (string[])[$"{building.Id}: 'crafts' says what is made better there, and it is empty."] : [],
        .. InRange(building.Id, "fame", building.Fame, 0, 100),
        .. InRange(building.Id, "enchants", building.Enchants, 0, KitChecks.MostSteps),
        .. InRange(building.Id, "healing", building.Healing, 0, FixedMath.Whole),
        .. InRange(building.Id, "room", building.Room, 0, MapFile.MostGuards),
        .. building.Hosts is { } hosts ? CheckHosts(building, hosts, content) : [],
        .. building.Spies is { } spies ? CheckSpies(building, spies, content) : [],
        .. InRange(building.Id, "scries", building.Scries, 0, MostStay),
        .. building.Scries > 0 && building.After is { } first && content.Buildings.TryGetValue(first, out BuildingDef? slower) && slower.Scries > 0 && slower.Scries <= building.Scries
            ? (string[])[$"{building.Id}: 'scries' has to be less than the {slower.Scries} turns of what it extends."] : [],
        .. SchoolChecks.CheckSchool(building, content),
    ];

    /// <summary>The more something is worth, the longer it takes. Small things that extend others can be done sooner.</summary>
    private static bool IsHasty(BuildingDef building, GameContent content) => building.After is { } before
        && content.Buildings.TryGetValue(before, out BuildingDef? extended) && building.Price >= 2 * extended.Price && building.Turns < extended.Turns;

    /// <summary>The first step of a tavern is one with nothing else to offer. Every further one has to add something.</summary>
    private static IEnumerable<string> CheckHosts(BuildingDef building, HostDef hosts, GameContent content) =>
    [
        .. InRange(building.Id, "hosts.turns", hosts.Turns, 0, MostStay),
        .. InRange(building.Id, "hosts.squads", hosts.Squads, 0, MapFile.MostSquads),
        .. hosts == new HostDef() && building.After is { } before && content.Buildings.TryGetValue(before, out BuildingDef? extended) && extended.Hosts is not null
            ? (string[])[$"{building.Id}: extends a tavern, so 'hosts' has to say what it adds."] : [],
    ];

    /// <summary>Nobody can guess the strength of armies of which nobody tells.</summary>
    private static IEnumerable<string> CheckSpies(BuildingDef building, SpyDef spies, GameContent content) =>
    [
        .. spies == new SpyDef() ? (string[])[$"{building.Id}: 'spies' says what they find out, and it is empty."] : [],
        .. spies is { Strength: true, Armies: false } && !TellOfArmies(building.After, content)
            ? (string[])[$"{building.Id}: spies who tell the 'strength' of armies have to know of 'armies', here or in what it extends."] : [],
    ];

    /// <summary>Whether a building or something that it extends tells of armies. What it extends is of a lower tier, so this comes to an end even where the rest is wrong.</summary>
    private static bool TellOfArmies(string? id, GameContent content, int below = int.MaxValue) => id is not null && content.Buildings.TryGetValue(id, out BuildingDef? building)
        && building.Tier < below && (building.Spies is { Armies: true } || TellOfArmies(building.After, content, building.Tier));

    private static IEnumerable<string> CheckGuild(UnitDef unit, GameContent content) =>
        unit.District is not { } district ? []
        : unit.Role != UnitRole.Champion || unit.Building is not null ? [$"{unit.Id}: only a hero can come with a whole district, and then without a building."]
        : content.Districts.ContainsKey(district) ? [] : [$"{unit.Id}: unknown district '{district}'."];

    /// <summary>A hero is always one of a kind, and the word would say nothing about them.</summary>
    private static IEnumerable<string> CheckElite(UnitDef unit) =>
        unit is { Elite: true, Role: UnitRole.Champion } ? [$"{unit.Id}: 'elite' is for squads, and not for a hero."] : [];

    private static IEnumerable<string> CheckSource(string id, string? building, GameContent content) =>
        building is null || content.Buildings.ContainsKey(building) ? [] : [$"{id}: unknown building '{building}'."];

    private static IEnumerable<string> CheckGoods(string id, string field, Goods goods) =>
    [
        .. InRange(id, $"{field}.food", goods.Food, 0, 1000),
        .. InRange(id, $"{field}.drink", goods.Drink, 0, 1000),
        .. InRange(id, $"{field}.armaments", goods.Armaments, 0, 1000),
        .. InRange(id, $"{field}.crystal", goods.Crystal, 0, 1000),
    ];

    private static IEnumerable<string> CheckUnit(UnitDef unit, GameContent content) =>
    [
        .. (unit.Follows ?? []).SelectMany(allegiance => CheckAllegiance(unit.Id, allegiance, content)),
        .. CheckSource(unit.Id, unit.Building, content),
        .. CheckGuild(unit, content),
        .. SchoolChecks.CheckStudent(unit, content),
        .. CheckElite(unit),
        .. InRange(unit.Id, "price", unit.Price, 10, 10_000),
        .. CheckGoods(unit.Id, "needs", unit.Needs),
        .. InRange(unit.Id, "figures", unit.Figures, 1, UnitDef.MaximumFigures),
        .. InRange(unit.Id, "health", unit.Health, 100, 100_000),
        .. InRange(unit.Id, "armour", unit.Armour, 0, Combat.MostArmour),
        .. InRange(unit.Id, "defence", unit.Defence, 0, Combat.MostDefence),
        .. InRange(unit.Id, "avoidance", unit.Avoidance, 0, content.Rules.MostAvoidance),
        .. InRange(unit.Id, "criticalChance", unit.CriticalChance ?? 0, 0, FixedMath.Whole),
        .. InRange(unit.Id, "speed", unit.Speed, 500, 8000),
        .. InRange(unit.Id, "radius", unit.Radius, 200, 1500),
        .. InRange(unit.Id, "march", unit.March, 100, 3000),
        .. InRange(unit.Id, "melee.attack", unit.Melee.Attack, 10, 10_000),
        .. InRange(unit.Id, "melee.intervalMs", unit.Melee.IntervalMs, 200, 10_000),
        .. InRange(unit.Id, "melee.accuracy", unit.Melee.Accuracy, 1, FixedMath.Whole),
        .. InRange(unit.Id, "melee.reach", unit.Melee.Reach, 100, 3000),
        .. InRange(unit.Id, "melee.force", unit.Melee.Force ?? 0, 0, 5 * FixedMath.Whole),
        .. InRange(unit.Id, "melee.offence", unit.Melee.Offence, 0, Combat.MostDefence),
        .. InRange(unit.Id, "mass", unit.Mass, 1, 100_000),
        .. unit.Ranged is { } ranged ? CheckRanged(unit.Id, ranged, content) : [],
        .. unit.Charge is { } charge ? CheckCharge(unit.Id, charge) : [],
        .. LargeCreatureChecks.Of(unit, content),
        .. InRange(unit.Id, "mana", unit.Mana, 0, 10_000),
        .. unit.Mana > 0 && unit.Figures > 1 ? (string[])[$"{unit.Id}: a caster fights alone, not in a squad of {unit.Figures}."] : [],
        .. unit.Glyph.Length is 1 or 2 ? (string[])[] : [$"{unit.Id}: glyph must be one or two letters."],
        .. unit.Look is { } look ? CheckLook(unit, look) : [],
    ];

    private static IEnumerable<string> CheckLook(UnitDef unit, LookDef look) =>
    [
        .. InRange(unit.Id, "look.size", look.Size, FixedMath.Whole / 4, 4 * FixedMath.Whole),
        .. InRange(unit.Id, "look.girth", look.Girth, FixedMath.Whole / 4, 4 * FixedMath.Whole),
        .. IsColor(unit.Id, look.Skin),
        .. IsColor(unit.Id, look.Hide),
        .. IsColor(unit.Id, look.Hair),
        .. look.Cloth is { } cloth ? IsColor(unit.Id, cloth) : [],
        .. look.Mount == BodyShape.Person ? (string[])[$"{unit.Id}: look.mount must be an animal."] : [],
        .. look is { Shines: true, Weapon: WeaponShape.None, Shot: WeaponShape.None } ? (string[])[$"{unit.Id}: look.shines is about its weapons, and it has none."] : [],
        .. look is { MountFalls: true, Mount: null } ? (string[])[$"{unit.Id}: look.mountFalls is about a mount, and there is none."] : [],
        .. look.Weapon.IsShot() || look.Weapon.IsThrown() ? (string[])[$"{unit.Id}: look.weapon is for hand to hand. What shoots or is thrown belongs to look.shot."] : [],
        .. look.Shot == WeaponShape.None || look.Shot.IsShot() || look.Shot.IsThrown() ? (string[])[] : [$"{unit.Id}: look.shot must be a bow, a crossbow, a javelin or a throwing axe."],
        .. look.Great && look.Shield != ShieldShape.None ? (string[])[$"{unit.Id}: look.great needs both hands, so there is none left for a look.shield."] : [],
        .. unit.Arms?.Never is { } never && never.Contains(look.Weapon) ? (string[])[$"{unit.Id}: look.weapon is one that arms.never forbids."] : [],
        .. look.Shot != WeaponShape.None && unit.Ranged is null ? (string[])[$"{unit.Id}: look.shot belongs to units that shoot."] : [],
        .. StyleChecks.CheckBody(unit, look),
    ];

    private static IEnumerable<string> CheckSpell(SpellDef spell, GameContent content) =>
    [
        .. spell.Faiths.Count > 0 ? (string[])[] : [$"{spell.Id}: no faith knows it."],
        .. spell.Faiths.Count == spell.Faiths.Distinct().Count() ? (string[])[] : [$"{spell.Id}: names a faith twice."],
        .. spell.Faiths.Where(faith => !content.Faiths.ContainsKey(faith)).Select(faith => $"{spell.Id}: unknown faith '{faith}' knows it."),
        .. spell.Faiths.Where(faith => content.Faiths.TryGetValue(faith, out FaithDef? known) && !known.Elements.Contains(spell.Element))
            .Select(faith => $"{spell.Id}: belongs to '{spell.Element}', which is not an element of '{faith}'."),
        .. CheckSource(spell.Id, spell.Building, content),
        .. InRange(spell.Id, "mana", spell.Mana, 1, 10_000),
        .. InRange(spell.Id, "castMs", spell.CastMs, 0, 20_000),
        .. InRange(spell.Id, "range", spell.Range, 0, 100_000),
        .. InRange(spell.Id, "radius", spell.Radius, 0, 100_000),
        .. InRange(spell.Id, "damage", spell.Damage, 0, 100_000),
        .. InRange(spell.Id, "healing", spell.Healing, 0, 100_000),
        .. spell.Damage == 0 && spell.Healing == 0 && spell.Change is null ? (string[])[$"{spell.Id}: does nothing."] : [],
        .. spell.Change is null ? [] : InRange(spell.Id, "durationMs", spell.DurationMs, 100, 600_000),
        .. CheckChange(spell.Id, "change", spell.Change),
        .. spell.Change is { Supply: not 0 } ? (string[])[$"{spell.Id}: change.supply is how many shots somebody brings to a battle, which no spell can change any more."] : [],
    ];

    private static IEnumerable<string> CheckArtifact(ArtifactDef artifact) =>
    [
        .. artifact with { Id = string.Empty, Name = string.Empty, Price = 0 } == new ArtifactDef(string.Empty, string.Empty) ? (string[])[$"{artifact.Id}: does nothing."] : [],
        .. InRange(artifact.Id, "price", artifact.Price, 0, 100_000),
        .. CheckBenefit(artifact.Id, artifact),
    ];

    private static IEnumerable<string> CheckSkill(SkillDef skill) =>
    [
        .. skill with { Id = string.Empty, Name = string.Empty, Shoots = null, SchoolOnly = false } == new SkillDef(string.Empty, string.Empty) ? (string[])[$"{skill.Id}: does nothing."] : [],
        .. CheckBenefit(skill.Id, skill),
    ];

    private static IEnumerable<string> CheckBenefit(string id, IBenefit benefit) =>
    [
        .. benefit.Shoots is not null && benefit.Army is null ? (string[])[$"{id}: 'shoots' says whom 'army' is for, and there is no 'army'."] : [],
        .. CheckChange(id, "army", benefit.Army),
        .. CheckChange(id, "bearer", benefit.Bearer),
        .. InRange(id, "march", benefit.March, 0, 1000),
        .. InRange(id, "sight", benefit.Sight, 0, 1000),
        .. InRange(id, "healing", benefit.Healing, 0, FixedMath.Whole),
        .. InRange(id, "mana", benefit.Mana, 0, 10_000),
        .. InRange(id, "loot", benefit.Loot, 0, FixedMath.Whole),
    ];

    internal static IEnumerable<string> CheckChange(string id, string part, SquadChange? change) => change is null ? [] :
    [
        .. InRange(id, $"{part}.speed", change.Speed, -FixedMath.Whole, FixedMath.Whole),
        .. InRange(id, $"{part}.attack", change.Attack, -FixedMath.Whole, FixedMath.Whole),
        .. InRange(id, $"{part}.armour", change.Armour, -300, 300),
        .. InRange(id, $"{part}.interval", change.Interval, -FixedMath.Whole, FixedMath.Whole),
        .. InRange(id, $"{part}.range", change.Range, -FixedMath.Whole, FixedMath.Whole),
        .. InRange(id, $"{part}.blows", change.Blows, -FixedMath.Whole, FixedMath.Whole),
        .. InRange(id, $"{part}.shots", change.Shots, -FixedMath.Whole, FixedMath.Whole),
        .. InRange(id, $"{part}.aim", change.Aim, -FixedMath.Whole, FixedMath.Whole),
        .. InRange(id, $"{part}.supply", change.Supply, -FixedMath.Whole, FixedMath.Whole),
    ];

    public static IEnumerable<string> CheckAllegiance(string id, AllegianceDef allegiance, GameContent content) =>
    [
        .. allegiance.Faith is { } faith && !content.Faiths.ContainsKey(faith) ? (string[])[$"{id}: follows unknown faith '{faith}'."] : [],
        .. allegiance.Culture is { } culture && !content.Cultures.ContainsKey(culture) ? (string[])[$"{id}: follows unknown culture '{culture}'."] : [],
    ];

    private static IEnumerable<string> CheckRanged(string id, RangedDef ranged, GameContent content) =>
    [
        .. InRange(id, "ranged.attack", ranged.Attack, 10, 10_000),
        .. InRange(id, "ranged.intervalMs", ranged.IntervalMs, 200, 10_000),
        .. InRange(id, "ranged.range", ranged.Range, 2000, 20_000),
        .. InRange(id, "ranged.shots", ranged.Shots, 1, 200),
        .. InRange(id, "ranged.projectileSpeed", ranged.ProjectileSpeed, 1000, 100_000),
        .. InRange(id, "ranged.accuracy", ranged.Accuracy, 100, FixedMath.Whole),
        .. InRange(id, "ranged.force", ranged.Force ?? 0, 0, 5 * FixedMath.Whole),
        .. InRange(id, "ranged.offence", ranged.Offence, 0, Combat.MostDefence),
        .. ranged.Element is { } element && !content.Elements.ContainsKey(element) ? (string[])[$"{id}: unknown element '{element}'."] : [],
        .. ranged is { Element: not null, Offence: > 0 } ? (string[])[$"{id}: ranged.offence goes through defence, and ranged.element ignores defence anyway. Leave one out."] : [],
        .. ranged.Burst is { } burst ? CheckBurst(id, burst) : [],
    ];

    /// <summary>With less than half a tile nobody but the victim stands in it, and with more than four one shot covers a whole army.</summary>
    private static IEnumerable<string> CheckBurst(string id, BurstDef burst) =>
    [
        .. InRange(id, "ranged.burst.radius", burst.Radius, 500, 4000),
        .. InRange(id, "ranged.burst.share", burst.Share, FixedMath.Whole / 10, FixedMath.Whole),
    ];

    private static IEnumerable<string> CheckCharge(string id, ChargeDef charge) =>
    [
        .. InRange(id, "charge.runUp", charge.RunUp, 500, 20_000),
        .. InRange(id, "charge.impact", charge.Impact, 10, 10_000),
    ];

    internal static IEnumerable<string> InRange(string id, string field, int value, int minimum, int maximum) =>
        value >= minimum && value <= maximum ? [] : [$"{id}: {field} is {value}, outside {minimum} to {maximum}."];

    internal static IEnumerable<string> IsColor(string id, string color) =>
        color.Length == 6 && color.All(char.IsAsciiHexDigit) ? [] : [$"{id}: color '{color}' must be six hex digits."];
}
