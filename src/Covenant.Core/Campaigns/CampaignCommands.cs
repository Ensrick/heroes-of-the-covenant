using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

/// <summary>The only way to change a campaign. Players, computer opponents and roaming creatures use the same commands.</summary>
public abstract record CampaignCommand;

/// <summary>Pillages or razes a place that the player has taken in this turn. Whoever gives no such order keeps it as it is. See <see cref="CampaignView.CanSack"/>.</summary>
public sealed record SackPlace(string Site, bool IsRazed) : CampaignCommand;

/// <summary>
/// An army beside a castle that somebody defends pays for siege equipment. It is ready some turns later, if any army of the player is still beside the
/// castle by then. Before that, nobody can attack the castle. See <see cref="CampaignView.CanBesiege"/>.
/// </summary>
public sealed record Besiege(int Army, string Castle) : CampaignCommand;

/// <summary>
/// Walks towards a tile, as far as this turn's movement allows. Entering an enemy tile starts a battle. The army stops on
/// the way when it sees something that its player did not know: an army of others, or stronger guards at its goal.
/// </summary>
/// <param name="Squads">Ids of those who march. The others stay behind. Null when everyone marches.</param>
public sealed record MoveArmy(int Army, GridPoint To, IReadOnlyList<int>? Squads = null) : CampaignCommand;

/// <summary>
/// Gives a squad another place in the order of its army, any time in the turn of its owner. The others move up. Where not everybody
/// finds room to fight, whoever stands first in the order comes first.
/// </summary>
/// <param name="Place">How many squads stand before it from now on. Whoever wants more than there are gets the last place.</param>
public sealed record ArrangeArmy(int Army, int Squad, int Place) : CampaignCommand;

/// <summary>
/// Those who wait in a castle to protect its land set out towards a tile. Nobody orders them to. Their castle does it when everybody has had their
/// turn, and from then on they go on with <see cref="MoveArmy"/>, until they are home again.
/// </summary>
/// <param name="Castle">Id of the <see cref="Site"/>.</param>
public sealed record RideOut(string Castle, GridPoint To) : CampaignCommand;

/// <summary>Lets the battle simulation play the pending battle with an AI on both sides.</summary>
public sealed record FightAutomatically : CampaignCommand;

/// <summary>
/// Pays for a new squad at a place of one's own. It joins the army that stands there, or forms a new one, and can
/// march at once.
/// </summary>
public sealed record RecruitSquad(string Site, string Unit) : CampaignCommand;

/// <summary>
/// Pays for a building in a town or a village of one's own, and begins it. It stands after as many turns as it takes, see
/// <see cref="BuildingDef.Turns"/>. Any number of them can be under way at the same place.
/// </summary>
public sealed record ConstructBuilding(string Site, string Building) : CampaignCommand;

/// <summary>
/// Begins to turn a village of one's own into a town, once enough followers live there. It takes gold and many turns, and until
/// then the village stays what it is. Whatever stands there stays, and so does everyone who lives there.
/// </summary>
public sealed record GrowSettlement(string Site) : CampaignCommand;

/// <summary>Ends what is being built at a place of one's own before it stands. See <see cref="CampaignView.RefundFor"/> for the gold that comes back.</summary>
/// <param name="Building">Id of the building, or null for the step to something larger.</param>
public sealed record CallOffBuilding(string Site, string? Building) : CampaignCommand;

/// <summary>
/// Remembers a building that the player wants at a place of their own, whatever else has to stand first, or puts it away. It costs
/// nothing and changes nothing but <see cref="Player.Goal"/>, which ends by itself when the building stands or the place is lost.
/// </summary>
/// <param name="Goal">Null to have none.</param>
public sealed record SetGoal(BuildingGoal? Goal) : CampaignCommand;

/// <summary>Decides if followers leave a village of one's own for a town by themselves, as they usually do when they have nothing to do.</summary>
/// <param name="Everyone">Whether all of them stay from now on, so that the village grows.</param>
public sealed record KeepFollowers(string Site, bool Everyone) : CampaignCommand;

/// <summary>Makes a champion the lord of their faction, which has none at the moment. Nothing else about them matters.</summary>
public sealed record PromoteLord(int Squad) : CampaignCommand;

/// <summary>A champion of one's own who has gained a level learns a skill, or the next rank of one. See <see cref="CampaignView.ChoicesLeft"/>.</summary>
/// <param name="Skill">Id of the <see cref="Definitions.SkillDef"/>, one of <see cref="CampaignView.LearnableBy"/>.</param>
public sealed record LearnSkill(int Squad, string Skill) : CampaignCommand;

/// <summary>
/// A champion of one's own begins to study the next rank of a skill at a school of the place where they stand. That costs gold at once,
/// and they know it after some turns. If they march before that, or the place is lost, it was for nothing.
/// See <see cref="CampaignView.StudyAt"/>.
/// </summary>
/// <param name="Squad">Id of the champion.</param>
/// <param name="Skill">Id of the <see cref="Definitions.SkillDef"/>, one of those that <see cref="CampaignView.StudiesAt"/> names.</param>
public sealed record StudySkill(string Site, int Squad, string Skill) : CampaignCommand;

/// <summary>
/// Sends followers from a place of one's own to another place, those with nothing to do first. They arrive like all followers. At a
/// place of one's own they come to live there, and stay, or each of them stands guard as one squad. Those who go to a place of
/// others leave their side at once, and live there for whoever holds it when they arrive.
/// </summary>
/// <param name="Followers">How many of them set out. Those who come to stand guard need as much room.</param>
/// <param name="Guard">
/// The unit as which each of them stands guard, one that the guilds of that place train or else those of the place that they
/// come from. Null for those who come to live there.
/// </param>
public sealed record SendFollowers(string From, string To, int Followers, string? Guard = null) : CampaignCommand;

/// <summary>
/// A squad of guards at a place of one's own joins the army there, or forms a new one, and can march at once. It costs what
/// recruiting it would cost, and counts as the squad that the place recruits this turn. Its follower comes along, so it takes
/// no new one.
/// </summary>
public sealed record EnlistGuard(string Site, int Squad) : CampaignCommand;

/// <summary>
/// Hires a squad of a band of mercenaries who stay at a place of one's own, for what it is worth at its level. It takes no
/// follower and no recruit of the place. It joins the army there, or forms a new one, and can march at once.
/// </summary>
public sealed record HireMercenary(string Site, int Squad) : CampaignCommand;

/// <summary>
/// Buys the artifact of a merchant who stays at a place of one's own. A champion in the army there takes it at once. Otherwise
/// it lies there, like one in a lair, until a champion comes.
/// </summary>
public sealed record BuyArtifact(string Site, string Artifact) : CampaignCommand;

/// <summary>
/// Buys weapons and armour for a whole squad from a merchant who stays at a place of one's own, for the army that stands
/// there. Whoever gains the most takes them, and puts them on when the turn ends.
/// </summary>
/// <param name="Number">Which of all sets at the place it is, see <see cref="CampaignView.SetOffersAt"/>.</param>
public sealed record BuySet(string Site, int Number) : CampaignCommand;

/// <summary>Pays a merchant who stays at a place of one's own for better trade, for a number of turns. It cannot be bought while it lasts.</summary>
public sealed record BuyTrade(string Site) : CampaignCommand;

/// <summary>
/// Hires a squad of a band of mercenaries on the road, with an army of one's own that stands with them, for the same price as at
/// a place. It joins that army, which needs room for it. See <see cref="CampaignView.TravellersWith"/>.
/// </summary>
public sealed record HireOnTheRoad(int Army, int Squad) : CampaignCommand;

/// <summary>Buys the artifact of a merchant on the road. There is no place where it could wait, so a champion in the army has to take it.</summary>
public sealed record BuyArtifactOnTheRoad(int Army, string Artifact) : CampaignCommand;

/// <summary>Buys weapons and armour for a whole squad from a merchant on the road, like <see cref="BuySet"/>.</summary>
/// <param name="Number">Which of all sets there it is, see <see cref="CampaignView.SetOffersFor"/>.</param>
public sealed record BuySetOnTheRoad(int Army, int Number) : CampaignCommand;

/// <summary>Pays a merchant on the road for better trade, like <see cref="BuyTrade"/>.</summary>
public sealed record BuyTradeOnTheRoad(int Army) : CampaignCommand;

/// <summary>
/// Decides how many followers work in a district of a town of one's own. They stay until the owner decides something else, or
/// loses the town. Recruits take those with nothing to do first.
/// </summary>
/// <param name="Workers">Null lets them go to work there by themselves again, unless the owner sends all followers on their own.</param>
public sealed record AssignWorkers(string Site, string District, int? Workers) : CampaignCommand;

/// <summary>
/// Turns off that followers go to work and on guard by themselves, or on again. Whoever works then goes on until the player
/// decides something else with <see cref="AssignWorkers"/>. Turning it on again ends all of those decisions.
/// </summary>
/// <param name="ByHand">Whether the player sends all of them on their own from now on.</param>
public sealed record DirectFollowers(bool ByHand) : CampaignCommand;

/// <summary>
/// Gives weapons and armour that the player has found in this turn to another squad of the same army. Whoever has them when the
/// turn ends puts them on. If the other one has found something as well, the two swap.
/// </summary>
/// <param name="From">Id of the squad that would put them on now.</param>
public sealed record GiveSet(int From, int To) : CampaignCommand;

/// <summary>
/// Pays the workshops at a place of one's own to equip a squad of the army that stands there, as well as they can. It carries the
/// new things at once, and stays there for the rest of the turn. See <see cref="CampaignView.CraftAt"/>.
/// </summary>
/// <param name="Squad">Its id.</param>
/// <param name="Grip">What infantry fights with from now on, a shield or both hands. Null for what it does already. It means nothing to others, and only whoever makes weapons can change it.</param>
/// <param name="Kinds">What the squad pays for. What is not made there does not count.</param>
public sealed record ForgeKit(string Site, int Squad, Grip? Grip = null, GearKinds Kinds = GearKinds.All) : CampaignCommand;

/// <summary>
/// Pays the Enchanter at a place of one's own to enchant what a squad of the army that stands there carries, as often as it can. The squad
/// stays there for the rest of the turn. See <see cref="CampaignView.EnchantmentAt"/>.
/// </summary>
/// <param name="Squad">Its id.</param>
/// <param name="Kinds">What the squad pays for. What cannot be enchanted there does not count.</param>
public sealed record EnchantKit(string Site, int Squad, GearKinds Kinds = GearKinds.All) : CampaignCommand;

/// <summary>
/// Pays the healers at a place of one's own to heal the army that stands there, once in a turn and on top of its rest. Whoever is
/// healed stays there for the rest of the turn. See <see cref="CampaignView.HealingOfferAt"/>.
/// </summary>
public sealed record HealArmy(string Site) : CampaignCommand;

/// <summary>
/// Looks at a spot through the magic of a town of one's own. Until the end of the turn the player sees the land around it, and who is
/// there, but for whoever hides. See <see cref="CampaignView.ScryingAt"/> for how often, and <see cref="CampaignView.CanScry"/> for where.
/// </summary>
public sealed record Scry(string Site, GridPoint Spot) : CampaignCommand;

/// <summary>
/// Pays the temple at a place of one's own to bring back a champion who has fallen, with all that they have learned, but hardly
/// alive. They join the army there, or form a new one, and stay for the rest of the turn. See <see cref="CampaignView.BringsBack"/> for
/// who can come back where, and <see cref="CampaignView.PriceOfReturn"/>.
/// </summary>
/// <param name="Hero">Id of the squad, one of <see cref="Player.Fallen"/>.</param>
public sealed record BringBackHero(string Site, int Hero) : CampaignCommand;

/// <summary>
/// Sends a champion to steal from a place of others or to damage it, from an army that stands close enough. The rest of their march
/// is gone afterwards. See <see cref="CampaignView.DeedAt"/>.
/// </summary>
/// <param name="Squad">Id of the champion.</param>
/// <param name="Ability">Id of the <see cref="AbilityDef"/>, which is a <see cref="AbilityKind.Deed"/>.</param>
public sealed record DoDeed(int Army, int Squad, string Ability, string Site) : CampaignCommand;

public sealed record EndTurn : CampaignCommand;

public abstract record CampaignEvent;

public sealed record ArmyMoved(int Army, GridPoint From, GridPoint To) : CampaignEvent;

/// <summary>An army has stopped before its goal, because its player did not know what is on this tile.</summary>
public sealed record ArmyHalted(int Army, GridPoint Sighted) : CampaignEvent;

/// <param name="Part">The new army that marches off. Those who stay keep the old one.</param>
public sealed record ArmySplit(int Army, int Part) : CampaignEvent;

public sealed record ArmiesMerged(int Army, int Into) : CampaignEvent;

public sealed record BattleBegan(int Army, GridPoint Target) : CampaignEvent;

/// <param name="Squad">The champion who carries it now.</param>
public sealed record ArtifactTaken(int Player, string Artifact, int Squad) : CampaignEvent;

/// <param name="Attacker">Player who attacked, or <see cref="Player.Nobody"/> for roaming creatures.</param>
/// <param name="Defender">Player who was attacked, or <see cref="Player.Nobody"/>.</param>
/// <param name="AttackerExperience">
/// The share in the experience that each squad of the attacker had who was on the field, or 0 when none of them is left. Ordinary
/// squads keep <see cref="CampaignView.ExperienceShareOf(int, Squad)"/> of it.
/// </param>
/// <param name="Loot">Gold found by the attacker.</param>
/// <param name="Left">What is left of every squad that fought, first of the attacker's. An army that got away is left too, but not guards who did.</param>
public sealed record BattleResolved(
    int Attacker, int Defender, GridPoint Target, BattleOutcome Outcome, int AttackerExperience, int DefenderExperience, int Loot,
    IReadOnlyList<SquadLeft> Left) : CampaignEvent
{
    /// <summary>How strong the attacker came to the battle, and what was lost there. Those who cannot flee are lost, too.</summary>
    public required ArmyForce Attacking { get; init; }

    /// <summary>The same of the army and the guards who were attacked.</summary>
    public required ArmyForce Defending { get; init; }

    /// <summary>
    /// What every squad has learned who was on the field, by its id. The fallen have learned nothing. Whoever is missing here only
    /// waited for a place on the field.
    /// </summary>
    public required IReadOnlyDictionary<int, int> Learned { get; init; }
}

/// <summary>What there is of a squad at one moment.</summary>
/// <param name="Figures">How many of them are alive, or 0 when the squad is lost.</param>
/// <param name="Health">All of theirs together.</param>
/// <param name="IsInjured">Whether all of it went down in a battle that its side has won, and it lives all the same.</param>
public sealed record SquadLeft(int Squad, int Level, int Figures, int Health, int Mana, bool IsInjured = false)
{
    public static SquadLeft Of(Squad squad) => new(squad.Id, squad.Level, squad.FigureHealth.Count, squad.FigureHealth.Sum(), squad.Mana);
}

public sealed record SquadLevelled(int Squad, int Level) : CampaignEvent;

/// <param name="Army">The army it belongs to, which may be new.</param>
public sealed record SquadRecruited(int Player, string Site, int Army, GridPoint Position, int Squad, string Unit) : CampaignEvent;

/// <summary>A squad of guards has left its place to join an army.</summary>
/// <param name="Army">The army it belongs to now, which may be new.</param>
public sealed record GuardEnlisted(int Player, string Site, int Army, GridPoint Position, int Squad) : CampaignEvent;

/// <summary>A player has sent followers on their way. Only that player hears of it.</summary>
/// <param name="Guard">See <see cref="SendFollowers.Guard"/>.</param>
/// <param name="Arrives">The turn in which they arrive.</param>
public sealed record FollowersSent(int Player, string From, string To, int Followers, string? Guard, int Arrives) : CampaignEvent;

/// <summary>
/// Something that has happened to followers of a player on their way. Only that player hears of it. Those whom a player has
/// sent away belong to nobody on the way, so nobody hears of them.
/// </summary>
public abstract record FollowerEvent(int Player) : CampaignEvent;

/// <summary>Followers of a player have arrived at a place of their side.</summary>
/// <param name="From">See <see cref="Journey.From"/>.</param>
/// <param name="Guard">
/// The unit as which the one of them stands guard there now. Null for those who live there, also when one came to stand guard
/// and found all room taken.
/// </param>
public sealed record FollowersArrived(int Player, string Site, string From, int Followers, string? Guard) : FollowerEvent(Player);

/// <summary>Followers of a player have found the place that they went to lost, and go on to another place of their side.</summary>
/// <param name="Lost">The place that they went to.</param>
/// <param name="To">The place that they go to now.</param>
/// <param name="Arrives">The turn in which they arrive there.</param>
public sealed record FollowersWentOn(int Player, string Lost, string To, int Followers, int Arrives) : FollowerEvent(Player);

/// <summary>Followers of a player have found the place that they went to lost, and no other place of their side to go to, so they are lost.</summary>
/// <param name="From">See <see cref="Journey.From"/>.</param>
/// <param name="To">The place that they went to.</param>
public sealed record FollowersLost(int Player, string From, string To, int Followers) : FollowerEvent(Player);

/// <summary>Followers of a player have fled from a place that their side has lost.</summary>
/// <param name="To">Where they go, or null when their side has no town or village left for them, so that they are lost.</param>
/// <param name="Arrives">The turn in which they arrive there, or null when they are lost.</param>
public sealed record FollowersFled(int Player, string From, string? To, int Followers, int? Arrives) : FollowerEvent(Player);

/// <summary>A player had neither enough food nor the gold to buy it, so followers have left or starved, and soldiers have lost health.</summary>
/// <param name="Left">Followers who are gone.</param>
/// <param name="Starved">Followers who have died.</param>
/// <param name="Weakened">Squads that have lost health, guards among them.</param>
public sealed record HungerStruck(int Player, Hunger Hunger, int Left, int Starved, int Weakened) : FollowerEvent(Player);

/// <summary>A player has paid for something that is being built from now on.</summary>
/// <param name="Building">See <see cref="Construction.Building"/>.</param>
/// <param name="Stands">See <see cref="Construction.Stands"/>.</param>
public sealed record BuildingBegan(int Player, string Site, string? Building, int Stands) : CampaignEvent;

/// <summary>A player does not go on with something that they were building.</summary>
/// <param name="Building">See <see cref="Construction.Building"/>.</param>
/// <param name="Refund">Gold that they got back.</param>
public sealed record BuildingCalledOff(int Player, string Site, string? Building, int Refund) : CampaignEvent;

/// <summary>A building stands from now on, as the turn of its owner begins.</summary>
public sealed record BuildingFinished(int Player, string Site, string Building) : CampaignEvent;

/// <summary>A settlement has become something larger.</summary>
/// <param name="From">Id of the <see cref="Definitions.PlaceDef"/> that it was.</param>
/// <param name="Into">Id of the one that it is now.</param>
public sealed record SettlementGrew(int Player, string Site, string From, string Into) : CampaignEvent;

/// <summary>Mercenaries or a merchant have come to a place of a player, and stay there. Only that player hears of it.</summary>
/// <param name="Leaves">The turn in which they leave again.</param>
public sealed record TravellerArrived(int Player, string Site, TravellerKind Kind, int Leaves) : CampaignEvent;

/// <summary>Travellers who have come to a tavern tell what they saw on the way. Only the owner of the place hears of it.</summary>
/// <param name="Rumours">What they tell that the player did not know: the strongest army first, and then the newest.</param>
public sealed record RumoursHeard(int Player, string Site, TravellerKind Kind, IReadOnlyList<Rumour> Rumours) : CampaignEvent;

/// <summary>Something that a traveller has seen on the way.</summary>
/// <param name="Turn">When that was. It can have changed since.</param>
/// <param name="Place">The place there as they saw it. Null for an army that was on the march.</param>
/// <param name="Army">The army of a player that stood there. Null if they saw none.</param>
public sealed record Rumour(int Turn, GridPoint Position, Site? Place, Army? Army);

/// <param name="Site">The place where they stayed, or null on the road.</param>
/// <param name="Army">The army it belongs to now, which may be new.</param>
public sealed record MercenaryHired(int Player, string? Site, int Army, GridPoint Position, int Squad, string Unit) : CampaignEvent;

/// <summary>Somebody whom the creatures of a lair held captive joins the player who has beaten them.</summary>
/// <param name="Army">The army they belong to now, which may be new.</param>
public sealed record CaptiveFreed(int Player, string Site, int Army, GridPoint Position, int Squad, string Unit, int Level) : CampaignEvent;

/// <summary>A player has found weapons and armour for a whole squad where creatures were beaten.</summary>
/// <param name="Squad">Id of the squad that puts them on when the turn ends, unless the player gives them to another one.</param>
/// <param name="Set">See <see cref="NewSet.Set"/>.</param>
public sealed record SetFound(int Player, string Site, int Squad, Kit Set) : CampaignEvent;

/// <summary>Workshops have equipped a squad.</summary>
/// <param name="Squad">Its id.</param>
/// <param name="Kit">What it carries now.</param>
/// <param name="Before">What it carried until then instead of the usual things, or null.</param>
public sealed record KitImproved(int Player, string Site, int Squad, Kit Kit, Kit? Before = null) : CampaignEvent;

/// <summary>An Enchanter has worked on what a squad carries.</summary>
/// <param name="Squad">Its id.</param>
/// <param name="Kit">What it carries now.</param>
/// <param name="Before">What it carried until then instead of the usual things, or null.</param>
public sealed record KitEnchanted(int Player, string Site, int Squad, Kit Kit, Kit? Before = null) : CampaignEvent;

/// <summary>Healers have healed an army.</summary>
/// <param name="Squads">How many of its squads they have worked for.</param>
public sealed record ArmyHealed(int Player, string Site, int Army, int Squads) : CampaignEvent;

/// <summary>A player looks at a spot through magic. Nobody else hears of it, not even whoever is there.</summary>
public sealed record SpotScried(int Player, string Site, GridPoint Spot) : CampaignEvent;

/// <summary>A champion who had fallen has come back in a temple.</summary>
/// <param name="Army">The army they belong to now, which may be new.</param>
public sealed record HeroReturned(int Player, string Site, int Army, GridPoint Position, int Squad, string Unit, int Level) : CampaignEvent;

/// <summary>A player has bought the artifact of a merchant. Unless a champion has taken it at once, it lies at the place.</summary>
/// <param name="Site">The place where the merchant stayed, or null on the road.</param>
public sealed record ArtifactBought(int Player, string? Site, string Artifact) : CampaignEvent;

/// <summary>A player has bought weapons and armour for a whole squad from a merchant.</summary>
/// <param name="Site">The place where the merchant stayed, or null on the road.</param>
/// <param name="Squad">Who takes them.</param>
public sealed record SetBought(int Player, string? Site, int Squad, Kit Set) : CampaignEvent;

/// <summary>A player has paid a merchant for better trade.</summary>
/// <param name="Site">The place where the merchant stayed, or null on the road.</param>
/// <param name="Turns">For how many turns it lasts.</param>
public sealed record TradeImproved(int Player, string? Site, int Turns) : CampaignEvent;

/// <summary>
/// Somebody has tried to steal from a place or to damage it. Only the two sides hear of it, and the victim learns who it was only if
/// they were caught.
/// </summary>
/// <param name="Squad">Id of the champion who did it.</param>
/// <param name="Unit">Who that is, because the victim does not see everybody.</param>
/// <param name="Ability">See <see cref="DoDeed.Ability"/>.</param>
/// <param name="Victim">The owner of the place, or <see cref="Player.Nobody"/> for a lair.</param>
/// <param name="IsCaught">Whether it went wrong, so that nothing has happened to the place.</param>
/// <param name="Gold">What the champion brings home.</param>
/// <param name="Lost">What the owner has lost of it, who may not have had as much.</param>
public sealed record DeedDone(int Player, int Squad, string Unit, string Ability, string Site, int Victim, bool IsCaught, int Gold, int Lost) : CampaignEvent;

/// <summary>A lair has sent out creatures that roam the world.</summary>
public sealed record BandSetOut(int Army, GridPoint Position, IReadOnlyList<string> Units) : CampaignEvent;

/// <summary>Raiders have pillaged or razed a place, and are on their way home.</summary>
/// <param name="Victim">Its owner, who still holds it.</param>
/// <param name="Gold">What they have taken.</param>
/// <param name="Turns">For how many turns the place brings nothing now.</param>
public sealed record PlaceRaided(string Site, int Victim, int Gold, bool IsRazed, int Turns) : CampaignEvent;

/// <summary>A player has pillaged or razed a place that they have just taken, and that they still hold.</summary>
/// <param name="Gold">What they have got for it.</param>
/// <param name="Turns">For how many turns the place brings nothing now.</param>
public sealed record PlaceSacked(string Site, int Player, int Gold, bool IsRazed, int Turns) : CampaignEvent;

/// <summary>A player has begun to besiege a castle.</summary>
/// <param name="Ready">See <see cref="Siege.Ready"/>.</param>
public sealed record SiegeBegan(string Site, int Player, int Ready) : CampaignEvent;

/// <summary>No army of whoever besieged a castle is beside it any more, so the siege equipment is lost.</summary>
public sealed record SiegeEnded(string Site, int Player) : CampaignEvent;

/// <summary>New creatures have moved into a lair that had been cleared.</summary>
/// <param name="From">Whoever had cleared it, or <see cref="Player.Nobody"/>.</param>
public sealed record LairFilled(string Site, int From) : CampaignEvent;

/// <param name="From">The last owner, or <see cref="Player.Nobody"/>.</param>
/// <param name="To">The new one. Creatures that take a place stay there as its guards, and it belongs to nobody.</param>
public sealed record SiteTaken(string Site, int From, int To) : CampaignEvent;

/// <summary>The lord of a castle now serves a player who has done all that they asked for. A <see cref="SiteTaken"/> comes before it.</summary>
public sealed record CastleJoined(string Site, int Player) : CampaignEvent;

/// <summary>The lord of a castle has thanked an army of a player for beating the creatures of a lair in their land.</summary>
/// <param name="Gold">What they gave. Nothing if a <see cref="SetFound"/> comes next, because then it was weapons and armour.</param>
public sealed record LordRewarded(int Player, string Castle, string Lair, int Gold) : CampaignEvent;

public sealed record ArmyDestroyed(int Army) : CampaignEvent;

/// <param name="IsPaid">False when the player's gold did not cover the upkeep, so that nobody healed.</param>
public sealed record TurnBegan(int Turn, int Player, bool IsPaid) : CampaignEvent;

/// <summary>A faction has lost its lord. That is not the end of it.</summary>
public sealed record LordFell(int Player) : CampaignEvent;

/// <summary>A champion of a player is dead. They stay in <see cref="Player.Fallen"/> until a temple brings them back.</summary>
/// <param name="IsLord">Whether they led their side. Then a <see cref="LordFell"/> follows.</param>
public sealed record HeroFell(int Player, int Squad, string Unit, int Level, bool IsLord) : CampaignEvent;

public sealed record LordPromoted(int Player, int Squad) : CampaignEvent;

/// <param name="Rank">How well the champion knows the skill now.</param>
public sealed record SkillLearned(int Player, int Squad, string Skill, int Rank) : CampaignEvent;

/// <summary>A champion has begun to study at a school.</summary>
/// <param name="Until">See <see cref="Study.Until"/>.</param>
public sealed record StudyBegan(int Player, string Site, int Squad, string Skill, int Until) : CampaignEvent;

/// <param name="Rank">How well the champion knows the skill now.</param>
public sealed record StudyFinished(int Player, string Site, int Squad, string Skill, int Rank) : CampaignEvent;

/// <summary>A champion has left the school before they knew what they were studying, or somebody has taken it. Nobody hears of those who have fallen.</summary>
/// <param name="Paid">Gold that is lost with it.</param>
public sealed record StudyEnded(int Player, string Site, int Squad, string Skill, int Paid) : CampaignEvent;

/// <summary>A player has neither an army left nor a town whose people would join them.</summary>
public sealed record PlayerDefeated(int Player) : CampaignEvent;

/// <summary>Something that the maker of the map has planned.</summary>
/// <param name="Event">Id of the <see cref="Definitions.MapEvent"/>.</param>
public sealed record EventHappened(int Player, string Event) : CampaignEvent;

/// <param name="Winner">See <see cref="CampaignState.Winner"/>.</param>
public sealed record CampaignEnded(int Winner) : CampaignEvent;

/// <param name="Refusal">Why nothing happened, as a text key, or null when the command was carried out.</param>
public sealed record CommandResult(string? Refusal, IReadOnlyList<CampaignEvent> Events)
{
    public bool IsDone => Refusal is null;
}

/// <summary>How many went without food, when there was no gold either.</summary>
/// <param name="Needed">Food that everybody together needs in a turn.</param>
/// <param name="Missing">How much of it there is not. Zero as long as nobody goes hungry.</param>
public readonly record struct Hunger(int Needed, int Missing);

/// <param name="ReachableSteps">How many of the path's steps fit in this turn.</param>
/// <param name="EndsAtGate">
/// Whether the last step leads into a castle that the army cannot enter, because its lord lives in peace, or before there is siege equipment. So it
/// stops beside it.
/// </param>
public sealed record TravelPlan(TravelPath Path, int ReachableSteps, bool EndsInBattle, bool EndsAtGate = false)
{
    /// <summary>How many steps the army goes in all.</summary>
    public int Steps => Path.Steps.Count - (EndsAtGate ? 1 : 0);
}
