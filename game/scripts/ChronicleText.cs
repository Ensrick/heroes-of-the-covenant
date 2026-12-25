using Covenant.Core.Campaigns;
using Godot;

namespace Covenant.Game;

/// <summary>What a chronicle tells, in plain words. See <see cref="ChronicleEntry"/>.</summary>
internal static class ChronicleText
{
    private static readonly Color Pale = new("b4b9c4");
    private static readonly Color Bad = new("ff9d85");

    /// <summary>The whole story of one entry. For a battle that is also how strong both sides were and what they lost.</summary>
    public static string Tell(GameSession session, ChronicleEntry entry) => entry.Battle is not { } battle ? Sum(session, entry)
        : $"{Sum(session, entry)} Strength {battle.Ours.Strength} against {battle.Theirs.Strength}. You lost {LossesOf(battle.Ours)}, they lost {LossesOf(battle.Theirs)}.";

    /// <summary>The same in one sentence.</summary>
    public static string Sum(GameSession session, ChronicleEntry entry)
    {
        string who = entry.Who == Player.Nobody ? "creatures" : session.NameOf(entry.Who);
        string from = entry.Who == Player.Nobody ? string.Empty : $" from {who}";
        string took = entry.IsAgain ? "took back" : "took";
        string units = EffectText.Listed([.. entry.Units ?? []]);
        return entry.Kind switch
        {
            ChronicleKind.Battle => SumOfBattle(entry, entry.Battle!, who),
            ChronicleKind.TownTaken when entry.IsFirstTown => entry.Places![0].IsPlain ? $"You {took} {Places(entry)} of {who}." : $"You {took} {Places(entry)}, the first town of {who}.",
            ChronicleKind.TownTaken or ChronicleKind.PlacesTaken => $"You {took} {Places(entry)}{from}.",
            ChronicleKind.TownLost when entry.IsAgain => $"You lost {Places(entry)} once more, to {who}.",
            ChronicleKind.TownLost when entry.IsFirstTown && !entry.Places![0].IsPlain => $"You lost {Places(entry)}, your first town, to {who}.",
            ChronicleKind.TownLost or ChronicleKind.PlacesLost => $"You lost {Places(entry)} to {who}.",
            ChronicleKind.TownSeenTaken => $"{who} took {Places(entry)}.",
            ChronicleKind.LordFell when entry.Places is null => "Your lord fell.",
            ChronicleKind.LordFell => $"Your lord fell{Where(entry)} against {who}.",
            ChronicleKind.HeroFell when entry.Places is null => $"Your {units} fell.",
            ChronicleKind.HeroFell => $"Your {units} fell{Where(entry)} against {who}.",
            ChronicleKind.HeroReturned => $"Your {units} came back from the dead{Where(entry)}.",
            ChronicleKind.LordFollowed => $"Your {units} became the new lord.",
            ChronicleKind.RivalLordFell => entry.IsOurDeed ? $"You defeated the lord of {who}{Where(entry)}." : $"The lord of {who} fell.",
            ChronicleKind.RivalOut => entry.IsOurDeed ? $"You drove {who} out of the game." : $"{who} is out of the game.",
            ChronicleKind.CreaturesCalled => $"The {units} joined you for the first time{Where(entry)}.",
            ChronicleKind.CaptiveFreed => $"You freed a captive{Where(entry)}: {units}.",
            ChronicleKind.SetFound => $"You found weapons and armour for a whole squad{Where(entry)}, +{entry.Craft}.",
            ChronicleKind.FirstHero => $"The {units} joined you{Where(entry)}, the first champion whom you recruited.",
            _ => Capitalized($"{Places(entry)} grew into a town."),
        };
    }

    public static SignShape SignOf(ChronicleEntry entry) => entry.Kind switch
    {
        ChronicleKind.Battle => SignShape.Strength,
        ChronicleKind.TownTaken or ChronicleKind.TownLost or ChronicleKind.TownSeenTaken or ChronicleKind.VillageGrew => SignShape.Town,
        ChronicleKind.PlacesTaken or ChronicleKind.PlacesLost => SignShape.House,
        ChronicleKind.LordFell or ChronicleKind.LordFollowed or ChronicleKind.RivalLordFell => SignShape.Crown,
        ChronicleKind.RivalOut => SignShape.BrokenFlag,
        ChronicleKind.CreaturesCalled => SignShape.Paw,
        _ => SignShape.Fame,
    };

    /// <summary>Losses stand out, and what happens in every game steps back.</summary>
    public static Color ColorOf(ChronicleEntry entry) => entry.Kind switch
    {
        ChronicleKind.TownLost or ChronicleKind.LordFell or ChronicleKind.HeroFell => Bad,
        ChronicleKind.Battle when entry.Battle!.IsWon == false => Bad,
        ChronicleKind.PlacesTaken or ChronicleKind.PlacesLost or ChronicleKind.TownSeenTaken => Pale,
        _ => Colors.White,
    };

    private static string SumOfBattle(ChronicleEntry entry, ChronicleBattle battle, string who)
    {
        // Those who hold a place of nobody are its defenders. On the march they are creatures.
        ChroniclePlace place = entry.Places![0];
        bool isAtPlace = place is { IsNear: false, Name.Length: > 0 };
        string them = isAtPlace && battle.IsAttack && entry.Who == Player.Nobody ? $"the defenders of {NameOf(place)}" : $"{who}{Where(entry)}";
        return battle switch
        {
            { IsWon: null } => $"You fought {them}, and nobody won.",
            { IsWon: true, IsAttack: false } when isAtPlace => $"You held {NameOf(place)} against {who}.",
            { IsWon: true, IsAttack: false } => $"You beat back {them}.",
            { IsWon: true } => $"You beat {them}.",
            { IsAttack: true } => $"You attacked {them} and lost.",
            _ => $"You lost to {them}.",
        };
    }

    private static string LossesOf(ArmyForce force) => force.Lost == 0 ? "nobody" : force.Lost == force.Figures ? $"all {force.Figures}" : $"{force.Lost} of {force.Figures}";

    private static string Places(ChronicleEntry entry) =>
        EffectText.Listed([.. entry.Places!.Select(NameOf).GroupBy(name => name).Select(same => same.Key + (same.Count() > 1 ? $" ({same.Count()})" : string.Empty))]);

    /// <summary>Begins with a space. Empty if the player does not know where it was.</summary>
    private static string Where(ChronicleEntry entry) => entry.Places is not [{ } place, ..] ? string.Empty
        : place.Name.Length == 0 ? " in the open" : place.IsNear ? $" near {NameOf(place)}" : $" at {NameOf(place)}";

    /// <summary>A place with a name of its own has no article.</summary>
    private static string NameOf(ChroniclePlace place) => !place.IsPlain ? place.Name : place.IsHome ? $"your {place.Name}" : $"the {place.Name}";

    private static string Capitalized(string text) => char.ToUpperInvariant(text[0]) + text[1..];
}
