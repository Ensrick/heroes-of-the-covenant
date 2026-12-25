using System.Collections.Concurrent;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>
/// How everybody lies who can die in a battle: the last frame of their death, seen from every side. The sheets that show how
/// somebody falls come and go, because all of them together are too large, see <see cref="SpriteStore"/>. A body lies there until
/// the end, whether the player looks at it or not. So these single frames are cut out when the battle begins, and stay. One of
/// them takes about a third of a megabyte, and a unit has eight.
/// </summary>
internal sealed class BodyPictures : IDisposable
{
    /// <summary>So many get to the graphics card for one picture of the battle. They are small.</summary>
    private const int AtOnce = 4;

    private readonly Dictionary<(string File, int Frame), Texture2D?> _pictures = [];
    private readonly List<(SpriteSheet Sheet, int Frame)> _wanted = [];
    private readonly ConcurrentQueue<((string File, int Frame) Key, Image? Picture)> _cut = new();
    private Task _cutting = Task.CompletedTask;
    private volatile bool _isOver;
    private int _missing;

    /// <summary>Whether all of them are there.</summary>
    public bool IsReady => _wanted.Count == 0 && _missing == 0;

    /// <summary>How much memory they take, in bytes.</summary>
    public long Size { get; private set; }

    /// <summary>Asks for the frame of a sheet. The next <see cref="Update"/> begins to cut it.</summary>
    public void Add(SpriteSheet sheet, int frame)
    {
        if (_pictures.TryAdd((sheet.File, frame), null))
        {
            _wanted.Add((sheet, frame));
        }
    }

    /// <summary>The picture, or null while it is not there, and for a file that is broken.</summary>
    public Texture2D? Find(SpriteSheet sheet, int frame) => _pictures.GetValueOrDefault((sheet.File, frame));

    /// <summary>Has to be called for every picture of the battle.</summary>
    public void Update()
    {
        if (_wanted.Count > 0)
        {
            Begin();
        }

        for (int count = 0; count < AtOnce && _cut.TryDequeue(out ((string File, int Frame) Key, Image? Picture) done); count++)
        {
            _missing--;
            if (done.Picture is { } picture)
            {
                _pictures[done.Key] = ImageTexture.CreateFromImage(picture);
                Size += picture.GetDataSize();
                picture.Dispose();
            }
        }
    }

    public void Dispose()
    {
        // The one that is being cut takes a few hundredths of a second. Nobody may read a picture after the game has ended.
        _isOver = true;
        _cutting.Wait();
        while (_cut.TryDequeue(out ((string File, int Frame) Key, Image? Picture) done))
        {
            done.Picture?.Dispose();
        }

        foreach (Texture2D? picture in _pictures.Values)
        {
            picture?.Dispose();
        }

        _pictures.Clear();
    }

    /// <summary>
    /// Cuts what somebody has asked for since the last time, in the background and one after the other, so that whatever the battle
    /// shows first does not have to wait for them. Whoever joins the battle later comes after all others.
    /// </summary>
    private void Begin()
    {
        (SpriteSheet Sheet, int Frame)[] wanted = [.. _wanted];
        _wanted.Clear();
        _missing += wanted.Length;
        Task before = _cutting;
        _cutting = Task.Run(() =>
        {
            before.Wait();
            foreach ((SpriteSheet sheet, int frame) in wanted)
            {
                if (_isOver)
                {
                    return;
                }

                using Image? whole = SpriteStore.Read(sheet.File);
                _cut.Enqueue(((sheet.File, frame), whole is null ? null : SheetPress.Cut(whole, SheetPress.PlaceOf(sheet, frame))));
            }
        });
    }
}
