using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Covenant.Core.World;

namespace Covenant.Core.Campaigns;

public enum ChronicleKind
{
    /// <summary>One of the largest battles that the player fought.</summary>
    Battle,

    /// <summary>The player took a town or a temple.</summary>
    TownTaken,

    /// <summary>The player lost a town or a temple.</summary>
    TownLost,

    /// <summary>Somebody else took a town or a temple while the player saw it.</summary>
    TownSeenTaken,

    /// <summary>The player took villages or hamlets for the first time, all those of one turn together.</summary>
    PlacesTaken,

    /// <summary>The player lost villages or hamlets for the first time, all those of one turn together.</summary>
    PlacesLost,

    LordFell,

    /// <summary>A champion of the player followed the lord who had fallen.</summary>
    LordFollowed,

    RivalLordFell,
    RivalOut,

    /// <summary>Magical creatures joined the player who never had before.</summary>
    CreaturesCalled,

    FirstHero,

    /// <summary>A village of the player became a town.</summary>
    VillageGrew,

    /// <summary>The player freed somebody whom creatures held captive.</summary>
    CaptiveFreed,

    /// <summary>The player found weapons and armour for a whole squad where creatures were beaten.</summary>
    SetFound,

    /// <summary>A champion of the player fell who was not the lord.</summary>
    HeroFell,

    /// <summary>A temple of the player brought somebody back who had fallen.</summary>
    HeroReturned,
}

/// <summary>How strong an army is, or how strong one side came to a battle.</summary>
/// <param name="Strength">See <see cref="CampaignView.StrengthOf"/>.</param>
/// <param name="Lost">Figures who did not come back from the battle.</param>
public sealed record ArmyForce(int Strength, int Squads, int Figures, int Lost = 0)
{
    /// <summary>The same with its losses.</summary>
    /// <param name="after">The squads who came to the battle, as they are after it.</param>
    internal ArmyForce After(IEnumerable<Squad> after) => this with { Lost = Figures - after.Sum(squad => squad.FigureHealth.Count) };
}

/// <summary>Where something happened that a chronicle tells.</summary>
/// <param name="Name">What the place there was called then. Empty if there is none.</param>
/// <param name="IsPlain">Whether it only had the name that all places of its kind have.</param>
/// <param name="IsNear">Whether it happened near that place, not at it.</param>
/// <param name="IsHome">Whether the player began there. In most worlds the first towns of all players have the same name.</param>
public sealed record ChroniclePlace(GridPoint Position, string Name, bool IsPlain = false, bool IsNear = false, bool IsHome = false);

/// <param name="IsAttack">Whether the player attacked.</param>
/// <param name="IsWon">Null if nobody won.</param>
public sealed record ChronicleBattle(bool IsAttack, bool? IsWon, ArmyForce Ours, ArmyForce Theirs)
{
    /// <summary>A battle is as large as its weaker side. Otherwise every great army that meets a few wolves would make history.</summary>
    public int Size => Math.Min(Ours.Strength, Theirs.Strength);
}

/// <summary>
/// One thing that a chronicle tells. It holds the names of that time, so that nothing that changes later can change the story.
/// </summary>
/// <param name="Places">Where it happened, or which places it is about. Null if the player does not know.</param>
/// <param name="Who">The other side, or <see cref="Player.Nobody"/> for creatures, and for places that belonged to nobody.</param>
/// <param name="Units">Names of those who joined or were promoted, who fell or came back.</param>
/// <param name="IsFirstTown">Whether the town is the one where its owner began.</param>
/// <param name="IsAgain">Whether the player had the town and lost it before, or saw before how others took it.</param>
/// <param name="IsOurDeed">Whether the player brought it about.</param>
/// <param name="Craft">How well the weapons and armour were made that somebody found, see <see cref="Kit.Craft"/>.</param>
/// <param name="Ids">
/// Ids of creatures who joined. The content can give them another name later, and they are still the same. Null for everybody
/// else, and in saves from before.
/// </param>
public sealed record ChronicleEntry(
    int Turn, ChronicleKind Kind, IReadOnlyList<ChroniclePlace>? Places = null, int Who = Player.Nobody, IReadOnlyList<string>? Units = null, ChronicleBattle? Battle = null,
    bool IsFirstTown = false, bool IsAgain = false, bool IsOurDeed = false, int Craft = 0, IReadOnlyList<string>? Ids = null)
{
    /// <summary>Whether it holds everything that a story of its kind needs. A save from strangers may lack something.</summary>
    public bool IsWhole => Places is not { Count: 0 } && Kind switch
    {
        ChronicleKind.Battle => Battle is not null && Places is not null,
        ChronicleKind.LordFollowed or ChronicleKind.CreaturesCalled or ChronicleKind.FirstHero or ChronicleKind.HeroFell => Units is { Count: > 0 },
        ChronicleKind.CaptiveFreed or ChronicleKind.HeroReturned => Units is { Count: > 0 } && Places is not null,
        ChronicleKind.LordFell or ChronicleKind.RivalLordFell or ChronicleKind.RivalOut => true,
        _ => Places is not null,
    };

    /// <summary>
    /// Whether it tells that this unit joined, or another one of the same name. Whoever reads the story only sees the name, and
    /// would read twice that they joined for the first time.
    /// </summary>
    /// <param name="title">What the player calls them.</param>
    internal bool IsAbout(UnitDef unit, string title) => Units?.Contains(title) == true || Ids?.Contains(unit.Id) == true;
}

/// <summary>
/// The story of a game as one player lived it: what happened to them or where they saw it, and a few numbers. No rule reads it.
/// Only humans have one, because nobody else would ever look at it. See docs/design/world.md, "What is left of a game".
/// </summary>
public sealed class Chronicle
{
    /// <summary>More battles than this are not remembered. A larger one takes the place of the smallest.</summary>
    public const int MostBattles = 5;

    /// <summary>The fewest and the most lines that sum up a game, if it has as many.</summary>
    private const int FewestHighlights = 3;
    private const int MostHighlights = 5;

    /// <summary>A town that changes hands again within so many turns is still being fought for.</summary>
    private const int TurnsOfAStruggle = 3;

    /// <summary>So many lines of one kind, or of one turn, are enough to sum up a game.</summary>
    private const int MostAlike = 2;

    /// <summary>The turn in which it begins. That is a later one for a game that was saved before there were chronicles. 0 without any.</summary>
    public int Since { get; set; }

    /// <summary>The oldest first.</summary>
    public List<ChronicleEntry> Entries { get; init; } = [];

    public int BattlesWon { get; set; }

    public int BattlesLost { get; set; }

    /// <summary>The most places that the player had at the same time. Lairs do not count, since nobody holds them for long.</summary>
    public int MostPlaces { get; set; }

    /// <summary>The strongest army that the player ever had.</summary>
    public ArmyForce? StrongestArmy { get; set; }

    /// <summary>
    /// The few lines that sum up a game, the oldest first: rather the end of a rival than a town, rather a town than a hamlet, and
    /// rather what came last. No more than two of a kind or of the same turn, and nothing twice about a town, so that they tell more
    /// than how it ended. Only a game that is over after a turn or two needs more of one turn.
    /// </summary>
    /// <param name="besides">What is told already.</param>
    public IReadOnlyList<ChronicleEntry> Highlights(ChronicleEntry? besides = null)
    {
        ChronicleEntry? largest = Largest(entry => true);
        int[] byWeight = [.. Enumerable.Range(0, Entries.Count).Where(number => !ReferenceEquals(Entries[number], besides))
            .OrderByDescending(number => WeightOf(Entries[number], ReferenceEquals(Entries[number], largest))).ThenByDescending(number => number)];
        List<int> chosen = [];
        Choose(MostHighlights, MostAlike);
        Choose(FewestHighlights, FewestHighlights);
        return [.. chosen.Order().Select(number => Entries[number])];

        void Choose(int most, int mostOfATurn)
        {
            foreach (int number in byWeight.Except(chosen).ToArray())
            {
                ChronicleEntry entry = Entries[number];
                if (chosen.Count < (IsSmall(entry) ? FewestHighlights : most) && chosen.Count(other => Entries[other].Kind == entry.Kind) < MostAlike
                    && chosen.Count(other => Entries[other].Turn == entry.Turn) < mostOfATurn
                    && !chosen.Select(other => Entries[other]).Append(besides).Any(other => other?.Kind == entry.Kind && IsOfTown(other, entry.Places?[0].Position)))
                {
                    chosen.Add(number);
                }
            }
        }
    }

    /// <summary>
    /// What decided the game against a player who has nothing left: the loss of their first town, or else of their last one, of their
    /// largest battle or of their lord. Null if nothing of that ever happened.
    /// </summary>
    public ChronicleEntry? WhatDecidedTheLoss() =>
        LastTownLost(entry => entry.IsFirstTown) ?? LastTownLost(entry => true) ?? Largest(entry => entry.Battle is { IsWon: false }) ?? Entries.FindLast(entry => entry.Kind == ChronicleKind.LordFell);

    internal void Add(ChronicleEntry entry)
    {
        Entries.Add(entry);
        if (Entries.Count(other => other.Battle is not null) > MostBattles)
        {
            // Among equal ones the older one makes room.
            Entries.Remove(Entries.Where(other => other.Battle is not null).MinBy(other => other.Battle!.Size)!);
        }
    }

    /// <summary>
    /// Tells of a town. Two armies can take one from each other turn after turn. Then only how it began and how it ended stay: the
    /// first time that it was taken and lost, and the last time that it changed hands. What others do to it never takes the place
    /// of what the player did.
    /// </summary>
    internal void AddTown(ChronicleEntry entry)
    {
        Entries.RemoveAll(other => other.IsAgain && other.Turn >= entry.Turn - TurnsOfAStruggle && IsOfTown(other, entry.Places![0].Position)
            && (entry.Kind != ChronicleKind.TownSeenTaken || other.Kind == ChronicleKind.TownSeenTaken));
        Entries.Add(entry);
    }

    /// <summary>Tells of a village or a hamlet once, together with the others of the same turn. Many change hands so often that nobody would read on.</summary>
    internal void AddSmall(ChronicleEntry entry, ChroniclePlace place)
    {
        if (Tells(entry.Kind, place.Position))
        {
            return;
        }

        int same = Entries.FindIndex(other => (other.Turn, other.Kind, other.Who) == (entry.Turn, entry.Kind, entry.Who));
        if (same < 0)
        {
            Entries.Add(entry with { Places = [place] });
        }
        else
        {
            Entries[same] = Entries[same] with { Places = [.. Entries[same].Places!, place] };
        }
    }

    /// <summary>Whether something of this kind has happened to a place before.</summary>
    internal bool Tells(ChronicleKind kind, GridPoint position) => Entries.Exists(entry => entry.Kind == kind && entry.Places!.Any(place => place.Position == position));

    internal void AddTo(StateHash hash)
    {
        if (Since == 0)
        {
            return;
        }

        hash.Add(Since);
        hash.Add(BattlesWon);
        hash.Add(BattlesLost);
        hash.Add(MostPlaces);
        AddForce(hash, StrongestArmy);
        foreach (ChronicleEntry entry in Entries)
        {
            hash.Add(entry.Turn);
            hash.Add((int)entry.Kind);
            hash.Add(entry.Who);
            hash.Add((entry.IsFirstTown ? 1 : 0) + (entry.IsAgain ? 2 : 0) + (entry.IsOurDeed ? 4 : 0));
            hash.Add(entry.Craft);
            foreach (ChroniclePlace place in entry.Places ?? [])
            {
                hash.Add(place.Position.X);
                hash.Add(place.Position.Y);
                hash.Add(place.Name);
                hash.Add((place.IsPlain ? 1 : 0) + (place.IsNear ? 2 : 0) + (place.IsHome ? 4 : 0));
            }

            foreach (string unit in (entry.Units ?? []).Concat(entry.Ids ?? []))
            {
                hash.Add(unit);
            }

            if (entry.Battle is { } battle)
            {
                hash.Add((battle.IsAttack ? 1 : 0) + (battle.IsWon switch { null => 0, false => 2, true => 4 }));
                AddForce(hash, battle.Ours);
                AddForce(hash, battle.Theirs);
            }
        }

        static void AddForce(StateHash hash, ArmyForce? force)
        {
            hash.Add(force?.Strength ?? -1);
            hash.Add(force?.Squads ?? -1);
            hash.Add(force?.Figures ?? -1);
            hash.Add(force?.Lost ?? -1);
        }
    }

    /// <summary>Whether an entry tells that this town changed hands.</summary>
    private static bool IsOfTown(ChronicleEntry entry, GridPoint? town) =>
        entry.Kind is ChronicleKind.TownTaken or ChronicleKind.TownLost or ChronicleKind.TownSeenTaken && entry.Places![0].Position == town;

    private ChronicleEntry? Largest(Predicate<ChronicleEntry> counts) => Entries.Where(entry => entry.Battle is not null && counts(entry)).MaxBy(entry => entry.Battle!.Size);

    /// <summary>The last town that the player lost and never took back.</summary>
    private ChronicleEntry? LastTownLost(Predicate<ChronicleEntry> counts)
    {
        HashSet<GridPoint> takenBack = [];
        foreach (ChronicleEntry entry in Enumerable.Reverse(Entries))
        {
            if (entry.Kind == ChronicleKind.TownTaken)
            {
                takenBack.Add(entry.Places![0].Position);
            }
            else if (entry.Kind == ChronicleKind.TownLost && counts(entry) && !takenBack.Contains(entry.Places![0].Position))
            {
                return entry;
            }
        }

        return null;
    }

    /// <summary>What only fills the lines when there is little else to tell.</summary>
    private static bool IsSmall(ChronicleEntry entry) => entry.Kind is ChronicleKind.PlacesTaken or ChronicleKind.PlacesLost or ChronicleKind.TownSeenTaken;

    /// <summary>How much a line says about a whole game.</summary>
    private static int WeightOf(ChronicleEntry entry, bool isLargestBattle) => entry.Kind switch
    {
        ChronicleKind.RivalOut => 10,
        ChronicleKind.TownLost or ChronicleKind.TownTaken when entry.IsFirstTown => 9,
        ChronicleKind.LordFell => 8,
        ChronicleKind.Battle when isLargestBattle => 7,
        ChronicleKind.RivalLordFell => 6,
        ChronicleKind.TownLost or ChronicleKind.TownTaken => 5,
        ChronicleKind.VillageGrew or ChronicleKind.LordFollowed => 4,
        ChronicleKind.CreaturesCalled or ChronicleKind.Battle or ChronicleKind.HeroFell => 3,
        ChronicleKind.FirstHero or ChronicleKind.CaptiveFreed or ChronicleKind.HeroReturned => 2,
        ChronicleKind.PlacesLost or ChronicleKind.TownSeenTaken or ChronicleKind.SetFound => 1,
        _ => 0,
    };
}
