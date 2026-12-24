using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>
/// Plays the sounds of the content packs. Whatever has none is silent, so nothing else has to know what there is. In a battle
/// far more happens than anyone can hear, so the same sound never begins twice at almost the same moment.
/// </summary>
internal sealed partial class SoundPlayer : Node
{
    /// <summary>How many sounds can be heard at once. More of them only become noise.</summary>
    private const int Voices = 20;

    /// <summary>How long the land takes to be heard or to fall silent, in seconds.</summary>
    private const float FadeTime = 1.5f;

    private readonly Dictionary<SoundCue, (AudioStream[] Streams, float Volume)> _sounds = [];

    /// <summary>Everything read so far, by its path. The next game has the same sounds most of the time.</summary>
    private readonly Dictionary<string, AudioStreamOggVorbis?> _files = [];
    private readonly Dictionary<SoundCue, (ulong At, int Stream)> _last = [];
    private readonly AudioStreamPlayer2D[] _voices = [.. Enumerable.Range(0, Voices).Select(_ => new AudioStreamPlayer2D { MaxDistance = 6000, PanningStrength = 0.7f })];
    private readonly AudioStreamPlayer _land = new();

    // One of its own, because the seeds of worlds come from that of the engine.
    private readonly RandomNumberGenerator _chance = new();
    private float _landVolume;
    private int _next;

    /// <summary>Whether the land can be heard.</summary>
    public bool HasLand { get; set; }

    /// <summary>How many sounds have begun so far.</summary>
    public int Played { get; private set; }

    /// <summary>What an order of the player sounds like. Null if the button was enough. A battle tells its result by itself.</summary>
    public static SoundCue? CueOf(CampaignCommand command, CommandResult result, int player) =>
        result.Refusal == Main.TooFar || command is FightAutomatically ? null
        : !result.IsDone ? SoundCue.Refused
        : result.Events.Any(happened => (happened is SiteTaken taken && taken.To == player) || (happened is ArtifactTaken found && found.Player == player)) ? SoundCue.Triumph
        : command switch
        {
            MoveArmy => SoundCue.March,
            RecruitSquad or HireMercenary or HireOnTheRoad or EnlistGuard or PromoteLord => SoundCue.Join,
            BuyArtifact or BuyTrade or BuyTradeOnTheRoad => SoundCue.Coins,
            ConstructBuilding or GrowSettlement => SoundCue.Build,
            EndTurn => SoundCue.Turn,
            _ => null,
        };

    public override void _Ready()
    {
        AddChild(_land);
        foreach (AudioStreamPlayer2D voice in _voices)
        {
            AddChild(voice);
        }
    }

    /// <summary>Gives everything back, because the engine looks for forgotten sounds when it closes.</summary>
    public override void _ExitTree()
    {
        Unload();
        foreach (AudioStreamOggVorbis? file in _files.Values)
        {
            file?.Dispose();
        }

        _files.Clear();
    }

    public override void _Process(double delta)
    {
        // The volume is that of the whole game. In the background it is silent, like on every other full screen.
        float volume = DisplayServer.WindowIsFocused() ? Settings.Volume / 100f : 0;
        AudioServer.SetBusVolumeLinear(0, volume);

        if (!_sounds.TryGetValue(SoundCue.Land, out (AudioStream[] Streams, float Volume) land))
        {
            return;
        }

        _landVolume = Mathf.MoveToward(_landVolume, HasLand ? 1 : 0, (float)delta / FadeTime);
        _land.VolumeLinear = _landVolume * land.Volume;
        if (_landVolume > 0 && !_land.Playing)
        {
            // It begins again when it ends.
            _land.Stream = land.Streams[_chance.RandiRange(0, land.Streams.Length - 1)];
            _land.Play();
        }
        else if (_landVolume <= 0 && _land.Playing)
        {
            _land.Stop();
        }
    }

    /// <summary>Takes the sounds of these packs from now on.</summary>
    public void Load(GameContent content)
    {
        Unload();
        foreach (SoundDef sound in content.Sounds.Values)
        {
            foreach (string file in sound.Files.Where(file => !_files.ContainsKey(file)))
            {
                _files[file] = AudioStreamOggVorbis.LoadFromFile(file);
            }

            AudioStreamOggVorbis[] streams = [.. sound.Files.Select(file => _files[file]).OfType<AudioStreamOggVorbis>()];
            if (streams.Length > 0)
            {
                _sounds[sound.Cue] = (streams, sound.Volume / 100f);
            }
        }
    }

    /// <param name="at">Where on the screen it happens. It is heard from there, and less when that is far outside. Null for the middle.</param>
    public void Play(SoundCue cue, Vector2? at = null)
    {
        ulong now = Time.GetTicksMsec();
        bool wasHeard = _last.TryGetValue(cue, out (ulong At, int Stream) last);
        if (!_sounds.TryGetValue(cue, out (AudioStream[] Streams, float Volume) sound) || (wasHeard && now - last.At < PauseAfter(cue)))
        {
            return;
        }

        // Never the same file twice in a row, if there are others.
        int stream = wasHeard && sound.Streams.Length > 1
            ? (last.Stream + _chance.RandiRange(1, sound.Streams.Length - 1)) % sound.Streams.Length
            : _chance.RandiRange(0, sound.Streams.Length - 1);
        _last[cue] = (now, stream);

        AudioStreamPlayer2D voice = _voices[_next];
        _next = (_next + 1) % Voices;
        voice.Stream = sound.Streams[stream];
        voice.VolumeLinear = sound.Volume;
        voice.PitchScale = cue >= SoundCue.Blow ? _chance.RandfRange(0.93f, 1.07f) : 1;
        voice.Position = at ?? GetViewport().GetVisibleRect().GetCenter();
        voice.Play();
        Played++;
    }

    /// <summary>Silence that lasts, because there is nothing left to play.</summary>
    public void Unload()
    {
        Silence();
        _sounds.Clear();
    }

    public void Silence()
    {
        _land.Stop();
        _land.Stream = null;
        foreach (AudioStreamPlayer2D voice in _voices)
        {
            voice.Stop();
            voice.Stream = null;
        }
    }

    /// <summary>How long a sound keeps others of its kind from beginning, in milliseconds.</summary>
    private static ulong PauseAfter(SoundCue cue) => cue switch
    {
        SoundCue.Death or SoundCue.GiantDeath or SoundCue.AnimalDeath => 220,
        SoundCue.Spell or SoundCue.RideDown => 150,
        SoundCue.Miss => 130,
        _ => 70,
    };
}
