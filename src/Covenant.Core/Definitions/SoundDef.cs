namespace Covenant.Core.Definitions;

/// <summary>What a sound belongs to. No rule asks for it.</summary>
public enum SoundCue
{
    /// <summary>Any button.</summary>
    Button,

    /// <summary>An order that nobody can carry out.</summary>
    Refused,

    /// <summary>News that the player has to read.</summary>
    Message,

    /// <summary>The player ends their turn.</summary>
    Turn,

    /// <summary>An army of the player sets out.</summary>
    March,

    /// <summary>Somebody joins an army, or becomes a lord.</summary>
    Join,

    /// <summary>The player buys something else.</summary>
    Coins,

    /// <summary>A new building.</summary>
    Build,

    /// <summary>A place now belongs to the player, or an artifact is found.</summary>
    Triumph,

    /// <summary>Two armies have met.</summary>
    Battle,
    Victory,
    Defeat,
    Blow,
    BlowOnArmour,

    /// <summary>A critical hit. It is heard together with the blow.</summary>
    Critical,
    Parry,
    Miss,
    Shot,
    RideDown,
    Death,
    GiantDeath,
    AnimalDeath,
    Spell,

    /// <summary>What the land sounds like. It goes on for as long as the player sees the world or a battle.</summary>
    Land,
}

/// <summary>The sound of something. Every time, chance picks one of its files.</summary>
/// <param name="Files">Ogg Vorbis files, from the folder of the pack. Once loaded, they are whole paths.</param>
/// <param name="Volume">In percent of how loud the files are.</param>
public sealed record SoundDef(SoundCue Cue, IReadOnlyList<string> Files, int Volume = 100);
