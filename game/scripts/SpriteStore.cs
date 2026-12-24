using Godot;

namespace Covenant.Game;

/// <summary>
/// Loads the sheets of a battle in the background, because reading one takes longer than the game has for a frame. All sheets of
/// a unit together can be larger than the memory of a graphics card, so those that nobody has needed for a while make room.
/// </summary>
/// <param name="room">How much memory the sheets may take, in bytes.</param>
internal sealed class SpriteStore(long room) : IDisposable
{
    /// <summary>As much as a battle needs.</summary>
    public const long UsualRoom = 768L << 20;

    /// <summary>What somebody only might need does not fill all of the room, or it would push out what they need first.</summary>
    private readonly long _roomToPrepare = room / 4 * 3;
    private const int AtOnce = 3;

    /// <summary>Whatever was on the screen this recently stays, even if there is no room for it. In milliseconds.</summary>
    private const ulong Patience = 3000;

    private readonly Dictionary<string, Sheet> _sheets = [];

    /// <summary>What to load next. The lowest number comes first, and is below zero for what somebody needs now.</summary>
    private readonly PriorityQueue<string, int> _waiting = new();
    private readonly List<(string File, Task<Image?> Reading)> _reading = [];
    private int _asked;
    private long _size;

    /// <summary>Whether there is nothing left to load.</summary>
    public bool IsIdle => _reading.Count == 0 && !HasNext;

    /// <summary>Whether a sheet is there. Asking does not keep it there.</summary>
    public bool Has(string file) => _sheets.TryGetValue(file, out Sheet? sheet) && sheet.Texture is not null;

    private bool HasNext => _waiting.TryPeek(out _, out int order) && (order < 0 || _size < _roomToPrepare);

    /// <summary>The sheet, or null while it is not there. Then it is loaded before all those that somebody only might need.</summary>
    public Texture2D? Find(string file)
    {
        if (!_sheets.TryGetValue(file, out Sheet? sheet))
        {
            Add(file, -++_asked);
            return null;
        }

        sheet.Used = Time.GetTicksMsec();
        if (sheet is { Texture: null, IsUrgent: false })
        {
            sheet.IsUrgent = true;
            _waiting.Enqueue(file, -++_asked);
        }

        return sheet.Texture;
    }

    /// <summary>Loads a sheet that will be needed soon. Those that are asked for first come first.</summary>
    public void Prepare(string file)
    {
        if (!_sheets.ContainsKey(file))
        {
            Add(file, ++_asked);
        }
    }

    /// <summary>Has to be called for every frame. A new sheet takes a moment to get to the graphics card, so only one of them goes there.</summary>
    public void Update()
    {
        int done = _reading.FindIndex(sheet => sheet.Reading.IsCompleted);
        if (done >= 0)
        {
            (string file, Task<Image?> reading) = _reading[done];
            _reading.RemoveAt(done);
            using Image? image = reading.Result;
            if (image is not null)
            {
                Sheet sheet = _sheets[file];
                (sheet.Texture, sheet.Size, sheet.Used) = (ImageTexture.CreateFromImage(image), image.GetDataSize(), Time.GetTicksMsec());
                _size += sheet.Size;
            }
        }

        while (_reading.Count < AtOnce && HasNext)
        {
            string next = _waiting.Dequeue();
            // Some wait here twice, and may have come and gone since.
            if (_sheets.TryGetValue(next, out Sheet? sheet) && !sheet.IsRead)
            {
                sheet.IsRead = true;
                _reading.Add((next, Task.Run(() => Read(next))));
            }
        }

        while (_size > room && _sheets.Where(sheet => sheet.Value.Texture is not null).MinBy(sheet => sheet.Value.Used) is { Value: { } oldest } pair
            && Time.GetTicksMsec() - oldest.Used > Patience)
        {
            _size -= oldest.Size;
            oldest.Texture!.Dispose();
            _sheets.Remove(pair.Key);
        }
    }

    public void Dispose()
    {
        // This takes a few hundredths of a second. The game may be about to end, and nobody may read a picture after that.
        foreach ((_, Task<Image?> reading) in _reading)
        {
            reading.Result?.Dispose();
        }

        foreach (Sheet sheet in _sheets.Values)
        {
            sheet.Texture?.Dispose();
        }

        _reading.Clear();
        _waiting.Clear();
        _sheets.Clear();
    }

    private void Add(string file, int order)
    {
        _sheets[file] = new Sheet { Used = Time.GetTicksMsec(), IsUrgent = order < 0 };
        _waiting.Enqueue(file, order);
    }

    /// <summary>Null for a file that is broken. The engine says so in the log. The colours are those times their opacity.</summary>
    public static Image? Read(string file)
    {
        Image image = new();
        bool isPressed = file.EndsWith(".dds", StringComparison.Ordinal);
        if ((isPressed ? image.LoadDdsFromBuffer(Godot.FileAccess.GetFileAsBytes(file)) : image.Load(file)) != Error.Ok)
        {
            image.Dispose();
            return null;
        }

        if (!isPressed)
        {
            SheetPress.Prepare(image);
        }

        return image;
    }

    private sealed class Sheet
    {
        public ImageTexture? Texture { get; set; }

        /// <summary>In bytes.</summary>
        public long Size { get; set; }

        /// <summary>When it was last on the screen.</summary>
        public ulong Used { get; set; }

        public bool IsUrgent { get; set; }

        /// <summary>Whether somebody has begun to read it. A broken file is not read again.</summary>
        public bool IsRead { get; set; }
    }
}
