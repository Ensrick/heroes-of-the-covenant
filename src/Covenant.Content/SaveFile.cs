using System.Text.Json;
using Covenant.Core.Balance;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Content;

/// <summary>
/// A saved game. It holds the whole map and state, so it does not depend on the map file still being
/// there, and it never replays commands, so a rule change cannot alter what already happened.
/// </summary>
public sealed record SaveFile(int FormatVersion, MapFile Map, CampaignState State)
{
    public const int CurrentVersion = 26;

    /// <summary>Far more followers than any game has in one place. Beyond this, sums of them would no longer fit into a number.</summary>
    private const int MostFollowers = 1_000_000;

    /// <summary>Far longer than better trade ever lasts.</summary>
    private const int LongestDeal = 1000;

    /// <summary>Far longer than anybody studies, also when the place is damaged again and again.</summary>
    private const int LongestStudy = 1000;

    /// <summary>No realm is on watch for more turns than this, and no place is damaged for more than the next one says.</summary>
    internal const int LongestWatch = 50;
    internal const int LongestRest = 20;

    public static void Write(string file, MapFile map, CampaignState state) =>
        ContentJson.Write(file, JsonSerializer.Serialize(new SaveFile(CurrentVersion, map, state), ContentJson.Options), waitsForDisk: true);

    /// <summary>
    /// What a save is about, without a look at all of it. Null if it is broken or comes from another version of the game. Only
    /// <see cref="Load"/> knows if it can really be played, and says what is wrong with it.
    /// </summary>
    public static SaveSummary? Describe(string file)
    {
        try
        {
            using FileStream stream = File.OpenRead(file);
            using JsonDocument document = JsonDocument.Parse(stream, ContentJson.DocumentOptions);
            if (ContentLoader.FormatVersion(document.RootElement) != CurrentVersion)
            {
                return null;
            }

            JsonElement state = document.RootElement.GetProperty("state");
            JsonElement human = state.GetProperty("players").EnumerateArray().First(player => player.GetProperty("isHuman").GetBoolean());
            return new SaveSummary(human.GetProperty("faction").GetProperty("name").GetString() ?? string.Empty, state.GetProperty("turn").GetInt32(), state.GetProperty("seed").GetUInt64());
        }
        catch (Exception error) when (error is JsonException or IOException or UnauthorizedAccessException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    public static (MapFile Map, Campaign Campaign) Load(string file, GameContent content)
    {
        SaveFile save;
        try
        {
            save = ContentLoader.Parse<SaveFile>(file, CurrentVersion);
        }
        catch (JsonException error)
        {
            // Where the file breaks off helps nobody who only wants to play. The log has it.
            throw new ContentException(["This saved game is damaged and cannot be loaded."], error);
        }
        catch (Exception error) when (error is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            throw new ContentException([$"{Path.GetFileName(file)}: {error.Message}"], error);
        }

        // Only the land still matters. The armies and guards the map began with may long be gone.
        MapFile map = save.Map.JoinRaces(content);
        List<string> problems = [.. map.CheckLand(content)];
        if (problems.Count > 0)
        {
            throw new ContentException(problems);
        }

        // What the content has learned since the game began comes first, because the checks only know how it is now.
        Campaign campaign = new(content, map.BuildWorld(content), save.State);
        campaign.JoinRaces();
        campaign.CatchUp();
        problems.AddRange(Check(campaign).Select(problem => $"This save cannot be played: {problem}"));
        if (problems.Count > 0)
        {
            throw new ContentException(problems);
        }

        // Nobody has any in a save that is older than skills. Their champions choose now what they could have learned until today.
        campaign.NameSpecializations();
        campaign.FillBands();
        campaign.FitSquads();
        NameBuilders(save.State, campaign.Map.Grid);
        if (save.State.Sites.Exists(site => site.HomeBack is null))
        {
            // The same for those who defend their homes. Such a save does not say how many of them its level leaves to the computer.
            save.State.Players.FindAll(player => !player.IsHuman).ForEach(player =>
                player.Home ??= content.Rules.Difficulties.FirstOrDefault(level => level.Income == player.Income && level.RivalOdds == player.RivalOdds)?.Home);
            campaign.CallUpHomes();
        }

        campaign.ForgetMana();
        return (map, campaign);
    }

    /// <summary>
    /// Finds out who has built the places of a save that does not say it: the people of a town, and for all others whoever began the
    /// closest to them. What players remember of a place is like the place itself. It changes nothing but the pictures.
    /// </summary>
    private static void NameBuilders(CampaignState state, Torus grid)
    {
        foreach (Site site in state.Sites.Concat(state.RememberedSites()).Where(site => site.BuiltBy is null))
        {
            site.BuiltBy = site.People is { } people ? Builders.Of(people)
                : state.Starts.Count > 0 ? Builders.Of(state.Players[grid.ClosestTo(site.Position, state.Starts)].Faction)
                : null;
        }
    }

    /// <summary>
    /// Finds everything that would crash the game or leave it stuck, because saves may come from strangers.
    /// Numbers that only look odd are fine: a save may be older than the last change to the balance.
    /// </summary>
    private static IEnumerable<string> Check(Campaign campaign)
    {
        CampaignState state = campaign.State;
        bool IsPlayer(int index) => index >= 0 && index < state.Players.Count;
        bool IsOwner(int index) => index == Player.Nobody || IsPlayer(index);
        bool IsPlace(GridPoint point) => campaign.Map.Grid.Wrap(point) == point && campaign.Map.TerrainAt(point).IsPassable;
        bool IsCount(int number, int least) => number >= least && number <= MostFollowers;
        bool IsSite(string id) => state.Sites.Count(site => site.Id == id) == 1;

        // Whatever it is, nobody can have waited for it from before the game began, or has to wait until long after it. While a place
        // is damaged, all work there takes longer.
        bool IsBuilding(Site site) => site.UnderWay.DistinctBy(work => work.Building).Count() == site.UnderWay.Count
            && site.UnderWay.TrueForAll(work => work.Begun >= 0 && work.Begun <= state.Turn && work.Stands > work.Begun && work.Stands <= state.Turn + BuildingDef.MostTurns + site.Rests && work.Paid >= 0
                && (work.Building is { } building ? campaign.Content.Buildings.ContainsKey(building) && !site.Buildings.Contains(building)
                    : campaign.Content.Places.TryGetValue(site.Place, out PlaceDef? place) && place.Grows is not null));

        // Players remember places as they were, but nobody who lives there ever changes.
        IEnumerable<Site> towns = state.Sites.Concat(state.RememberedSites());
        foreach (string problem in state.Players.Select(player => player.Faction).Concat(towns.Select(site => site.People).OfType<FactionDef>())
            .SelectMany(faction => ContentChecks.CheckFaction(faction, campaign.Content, isPlaying: true)).Distinct())
        {
            yield return problem;
        }

        if (state.Edition != CampaignState.NewestEdition)
        {
            yield return "it comes from a newer version of the game.";
        }

        if (!IsOwner(state.ActivePlayer) || !state.Players.Exists(player => player.IsHuman))
        {
            yield return "it has no human player, or it is nobody's turn.";
        }

        if (state.Winner is { } winner ? !IsOwner(winner) : state.Players.TrueForAll(player => player.IsDefeated))
        {
            yield return "nobody is left to play, but the game has no end.";
        }

        if (state.Armies.Exists(army => !IsOwner(army.Owner)) || state.Sites.Exists(site => !IsOwner(site.Owner)))
        {
            yield return "something belongs to a player who does not exist.";
        }

        if (state.Starts.Count != state.Players.Count || !state.Starts.TrueForAll(IsPlace))
        {
            yield return "a player has started where nobody can be.";
        }

        // Squads that march off to attack stand beside those they leave, until the battle is over.
        Army? leaving = state.Pending is { } waiting ? campaign.FindArmy(waiting.AttackingArmy) : null;
        List<Army> others = [.. state.Armies.Where(army => army != leaving)];
        if (!state.Armies.TrueForAll(army => IsPlace(army.Position)) || !state.Sites.TrueForAll(site => IsPlace(site.Position))
            || others.DistinctBy(army => army.Position).Count() < others.Count
            || others.Exists(army => army.Position == leaving?.Position && army.Owner != leaving.Owner)
            || state.Sites.DistinctBy(site => site.Position).Count() < state.Sites.Count
            || state.Armies.Exists(army => campaign.SiteAt(army.Position) is { } site && site.Owner != army.Owner))
        {
            yield return "an army or a site is where it cannot be.";
        }

        if (state.Sites.DistinctBy(site => site.Id).Count() < state.Sites.Count)
        {
            yield return "two places have the same id.";
        }

        if (state.Armies.Exists(army => army.Squads.Count == 0))
        {
            yield return "an army has no squads.";
        }

        if (Enumerable.Range(0, state.Players.Count).Any(index => state.Players[index].Lord is not null && campaign.ArmyOfLord(index) is null))
        {
            yield return "a lord is in none of their own armies.";
        }

        foreach (string problem in ContentChecks.CheckEvents(state.Events, campaign.Content)
            .Concat(ContentChecks.CheckCauses(state.Events, state.Players.Count, [.. state.Sites.Select(site => site.Id)])))
        {
            yield return problem;
        }

        if (state.Events.Exists(planned => !IsPlace(planned.Position) && planned.Then is { Troops.Count: > 0 } or { Creatures.Count: > 0 }))
        {
            yield return "an event brings an army where nobody can go.";
        }

        // What the players remember is drawn on their maps, so it has to be as sound as the world itself.
        int tiles = campaign.Map.Grid.Count;
        List<Site> remembered = [.. state.RememberedSites()];
        List<Army> passed = [.. state.RememberedArmies()];
        if (state.Players.Exists(player => player.Knowledge.Seen.Length != Knowledge.None(tiles).Seen.Length
                || player.Knowledge.Sites.DistinctBy(seen => seen.Site.Id).Count() < player.Knowledge.Sites.Count)
            || remembered.Exists(seen => !IsOwner(seen.Owner) || !state.Sites.Exists(site => site.Id == seen.Id && site.Position == seen.Position))
            || passed.Exists(army => !IsOwner(army.Owner) || !IsPlace(army.Position) || army.Squads.Count == 0))
        {
            yield return "a player remembers something that cannot be.";
        }

        // It names those who took part, and shows where it was.
        if (!state.Players.TrueForAll(player => player.Chronicle.Entries.TrueForAll(entry => entry.IsWhole && IsOwner(entry.Who) && (entry.Places ?? []).All(place => IsPlace(place.Position)))))
        {
            yield return "the story of the game tells of somebody or somewhere that does not exist.";
        }

        List<Site> sites = [.. state.Sites, .. remembered];
        if (!sites.TrueForAll(site => IsCount(site.Followers, 0) && site.Settled >= 0 && site.Settled <= site.Followers)
            || !state.Players.TrueForAll(player => IsCount(player.FameLeftOver, 0))
            || !state.Journeys.TrueForAll(journey => IsOwner(journey.Owner) && IsCount(journey.Followers, 1) && IsSite(journey.From) && IsSite(journey.To)))
        {
            yield return "followers are too many or too few, or on their way to a place that does not exist.";
        }

        if (!sites.TrueForAll(site => site.Work.TrueForAll(order => IsCount(order.Workers, 0)) && site.Work.DistinctBy(order => order.District).Count() == site.Work.Count))
        {
            yield return "too many or too few followers work in a town, or a district of it has two orders.";
        }

        // Those who were sent away have left their side, so they neither guard anybody nor stay for anybody who sent them.
        if (state.Journeys.Exists(journey => journey.Owner == Player.Nobody && (journey.Guard is not null || journey.Settles)))
        {
            yield return "followers who belong to nobody are on their way to stand guard or to stay.";
        }

        foreach (string unit in state.Journeys.Select(journey => journey.Guard).OfType<string>().Distinct().Where(unit => !campaign.Content.Units.ContainsKey(unit)))
        {
            yield return $"no loaded pack provides the unit '{unit}'.";
        }

        if (state.Journeys.Exists(journey => journey.Guard is not null && journey.Followers != 1))
        {
            yield return "a squad of guards is on its way with more or fewer followers than one.";
        }

        foreach (string place in sites.Select(site => site.Place).Distinct().Where(place => !campaign.Content.Places.ContainsKey(place)))
        {
            yield return $"no loaded pack provides the place '{place}'.";
        }

        if (sites.Exists(site => !site.Buildings.TrueForAll(campaign.Content.Buildings.ContainsKey) || site.Buildings.Distinct().Count() < site.Buildings.Count))
        {
            yield return "a town has the same building twice, or one that no loaded pack provides.";
        }

        if (sites.Exists(site => !IsBuilding(site)))
        {
            yield return "a town builds something that stands already, that no loaded pack provides, or that takes an impossible time.";
        }

        if (state.Players.Index().Any(player => player.Item.Goal is { } goal && !(campaign.Content.Buildings.ContainsKey(goal.Building)
            && state.Sites.Exists(site => site.Id == goal.Site && site.Owner == player.Index && !site.Buildings.Contains(goal.Building)))))
        {
            yield return "a player wants a building that stands already or that no loaded pack provides, or at a place that is not theirs.";
        }

        string[] carried = [.. state.Travellers.Select(traveller => traveller.Artifact).OfType<string>()];
        foreach (string artifact in state.Artifacts.Select(artifact => artifact.Id).Concat(carried).Distinct().Where(artifact => !campaign.Content.Artifacts.ContainsKey(artifact)))
        {
            yield return $"no loaded pack provides the artifact '{artifact}'.";
        }

        if (carried.Distinct().Count() < carried.Length || carried.Any(artifact => state.Artifacts.Exists(other => other.Id == artifact)))
        {
            yield return "a merchant sells an artifact that is somewhere else too.";
        }

        if (!state.Travellers.TrueForAll(traveller => IsPlayer(traveller.Host) && (traveller.Site is null || IsSite(traveller.Site)))
            || state.Travellers.Exists(traveller => traveller.Kind == TravellerKind.Merchant ? traveller.Squads.Count > 0 : traveller.Artifact is not null))
        {
            yield return "a traveller visits a player or a place that does not exist, or brings what they cannot.";
        }

        if (state.Travellers.Exists(traveller => traveller.Sets.Count > KitChecks.MostWares || (traveller.Sets.Count > 0 && traveller.Kind != TravellerKind.Merchant)
            || !traveller.Sets.TrueForAll(set => IsMade(set, campaign.Content))))
        {
            yield return "somebody sells weapons and armour that cannot exist, or that they cannot have.";
        }

        // Those who stay stand at their place, and those on the way walk to one that exists.
        if (!state.Travellers.TrueForAll(traveller => IsPlace(traveller.Position) && (traveller.Site is null
                ? traveller.Goal is null || IsSite(traveller.Goal)
                : traveller.Goal is null && state.Sites.Exists(site => site.Id == traveller.Site && site.Position == traveller.Position))))
        {
            yield return "a traveller is where nobody can be, or on the way to a place that does not exist.";
        }

        if (state.Travellers.Exists(traveller => traveller.SeenPlaces.Select(seen => seen.Turn).Concat(traveller.SeenArmies.Select(seen => seen.Turn)).Any(turn => turn < 1 || turn > state.Turn)))
        {
            yield return "a traveller has seen something in a turn that has not come yet.";
        }

        if (!state.Players.TrueForAll(player => player.WatchUntil >= 0 && player.WatchUntil <= state.Turn + LongestWatch)
            || !sites.TrueForAll(site => site.WatchUntil >= 0 && site.WatchUntil <= state.Turn + LongestWatch && site.Rests is >= 0 and <= LongestRest))
        {
            yield return "somebody is on watch, or a place is damaged, for an impossible time.";
        }

        if (!state.Sites.TrueForAll(site => site.Vision is null || (site.Vision.Turn >= 1 && site.Vision.Turn <= state.Turn && campaign.Map.Grid.Wrap(site.Vision.Spot) == site.Vision.Spot)))
        {
            yield return "a player has looked at a spot that does not exist, or in a turn that has not come yet.";
        }

        if (!state.Players.TrueForAll(player => player.TradeDeal is >= 0 and <= LongestDeal))
        {
            yield return "a player trades with a merchant for an impossible time.";
        }

        List<Squad> squads = [.. state.Armies.SelectMany(army => army.Squads), .. state.Sites.SelectMany(site => site.Defenders()), .. state.Travellers.SelectMany(traveller => traveller.Squads)];
        FallenHero[] fallen = [.. state.Players.SelectMany(player => player.Fallen)];
        Squad[] dead = [.. fallen.Select(entry => entry.Hero)];
        foreach (Squad squad in squads.Concat(remembered.SelectMany(site => site.Defenders())).Concat(passed.SelectMany(army => army.Squads)).Concat(dead))
        {
            if (!campaign.Content.Units.TryGetValue(squad.Unit, out UnitDef? unit))
            {
                yield return $"no loaded pack provides the unit '{squad.Unit}'.";
            }
            else if (squad.Faith is { } faith && !campaign.Content.Faiths.ContainsKey(faith))
            {
                yield return $"squad {squad.Id} has an unknown faith, '{faith}'.";
            }
            else if (squad.Culture is { Length: > 0 } culture && !campaign.Content.Cultures.ContainsKey(culture))
            {
                yield return $"squad {squad.Id} has an unknown culture, '{culture}'.";
            }
            else if ((squad.HomeTown is { } home && !IsSite(home)) || !squad.Taught.TrueForAll(campaign.Content.Buildings.ContainsKey) || squad.Taught.Distinct().Count() < squad.Taught.Count)
            {
                yield return $"squad {squad.Id} has learned in a town that does not exist, or in a building that no loaded pack provides.";
            }
            else if (squad.Skills.Concat(squad.Studied).Append(squad.Specialization).Append(squad.Study?.Skill).OfType<string>().FirstOrDefault(skill => !campaign.Content.Skills.ContainsKey(skill)) is { } skill)
            {
                yield return $"no loaded pack provides the skill '{skill}'.";
            }
            else if (((string?[])[squad.Path, squad.Study?.Path]).OfType<string>().FirstOrDefault(path => !campaign.Content.Paths.ContainsKey(path)) is { } path)
            {
                yield return $"no loaded pack provides the path '{path}'.";
            }
            else if (unit.Role != UnitRole.Champion && (squad.Path is not null || squad.Study?.Path is not null))
            {
                yield return $"squad {squad.Id} is on a path, and only champions take any.";
            }
            else if (squad.Path is null ? squad.PathStep != 0 : squad.PathStep < 1 || squad.Study?.Path is not null)
            {
                yield return $"squad {squad.Id} has taken an impossible step of a path.";
            }
            else if (squad.Study is { } lesson && (lesson.Skill is null) == (lesson.Path is null))
            {
                yield return $"squad {squad.Id} studies two things at once, or nothing.";
            }
            else if (unit.Role != UnitRole.Champion && (squad.Specialization is not null || squad.Skills.Count > 0 || squad.Studied.Count > 0 || squad.Study is not null))
            {
                yield return $"squad {squad.Id} has skills, and only champions learn any.";
            }
            else if (squad.Study is { } study && !(study.Paid >= 0 && study.Until > 0 && study.Until <= state.Turn + LongestStudy && state.Armies.Exists(army => army.Squads.Contains(squad)
                && state.Sites.Exists(site => site.Id == study.Site && site.Position == army.Position && site.Owner == army.Owner))))
            {
                yield return $"squad {squad.Id} studies somewhere else than where it is, or for an impossible time.";
            }
            else if (squad.Kit is { } kit && !IsWorn(kit, unit, campaign.Content))
            {
                yield return $"squad {squad.Id} carries weapons and armour that it cannot have.";
            }
            else if (Array.IndexOf(dead, squad) >= 0)
            {
                if (unit.Role != UnitRole.Champion || squad.FigureHealth.Count > 0 || !HasPossibleLevel(squad))
                {
                    yield return $"squad {squad.Id} is remembered as a fallen champion, which it cannot be.";
                }
            }
            else if (!IsAlive(squad, unit, campaign.Content.Rules))
            {
                yield return $"squad {squad.Id} has an impossible level, size, health or mana.";
            }
        }

        if (state.Players.Index().Any(player => player.Item.NewSets.Exists(set => !IsMade(set.Set, campaign.Content)
            || !state.Armies.Exists(army => army.Owner == player.Index && army.Squads.Exists(squad => squad.Id == set.Squad)))))
        {
            yield return "a player has found weapons and armour that cannot exist, or that nobody can put on.";
        }

        if (Array.Exists(fallen, entry => entry.Turn < 1 || entry.Turn > state.Turn))
        {
            yield return "a champion has fallen in a turn that has not come yet.";
        }

        int[] ids = [.. state.Armies.Select(army => army.Id), .. squads.Select(squad => squad.Id), .. dead.Select(squad => squad.Id)];
        if (ids.Distinct().Count() < ids.Length || ids.Any(id => id >= state.NextId))
        {
            yield return "two squads or armies have the same id, or will have.";
        }

        if (state.Pending is { } battle
            && !(campaign.FindArmy(battle.AttackingArmy) is { } attacker && attacker.Owner == state.ActivePlayer && campaign.IsHostile(attacker.Owner, battle.Target)))
        {
            yield return "the battle that is waiting has no attacker or no defender.";
        }
    }

    /// <summary>Whether a kit is better than plain things, and as good as they can be made. Only the weapons of races are ever found.</summary>
    private static bool IsMade(Kit kit, GameContent content) => Kit.Kinds.Any(kind => kit.StepsOf(kind) >= 1) && IsPossible(kit, content);

    private static bool IsPossible(Kit kit, GameContent content) =>
        Kit.Kinds.Select(kit.StepsOf).Concat(Kit.Kinds.Select(kit.EnchantmentOf)).All(steps => steps >= 0 && steps <= content.Rules.Equipment.Best) && kit.Weapon?.HasFamily() != false;

    /// <summary>Plain things can be enchanted as well. Not every pack has the same races and types. So a weapon that a squad could not take today is no reason to lose the game.</summary>
    private static bool IsWorn(Kit kit, UnitDef unit, GameContent content) =>
        Kit.Kinds.Any(kind => kit.StepsOf(kind) > 0 || kit.EnchantmentOf(kind) > 0) && IsPossible(kit, content) && unit.Arms is { } arms && (arms.Hands || (kit.Weapon is null && kit.Grip is null));

    private static bool HasPossibleLevel(Squad squad) => squad.Level is >= 1 and <= Combat.MaximumLevel && squad.Mana is >= 0 and <= Combat.MostMana;

    private static bool IsAlive(Squad squad, UnitDef unit, GameRules rules)
    {
        if (!HasPossibleLevel(squad) || squad.FigureHealth.Count is 0 or > UnitDef.MaximumFigures)
        {
            return false;
        }

        // Generous, so that a unit can become weaker in a later version without making old saves unreadable. One figure of a race that has
        // joined another one can have been as much as a whole squad is now. All of them together still have to fit into a number.
        long most = 10L * Combat.AtLevel(rules, unit, unit.Health, squad.Level) * unit.Figures;
        return squad.FigureHealth.TrueForAll(health => health > 0 && health <= most) && squad.FigureHealth.Sum(health => (long)health) <= int.MaxValue;
    }
}

/// <summary>Enough to recognize a saved game.</summary>
/// <param name="Leader">Name of the faction that the player leads.</param>
/// <param name="Seed">Every game has one of its own, so two saves with the same one come from the same game.</param>
public sealed record SaveSummary(string Leader, int Turn, ulong Seed);
