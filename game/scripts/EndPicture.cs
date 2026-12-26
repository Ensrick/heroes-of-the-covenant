using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>
/// The last picture of a game: whoever rules now in front of their castle, with their people around them, and all lords who
/// have lost on the ground.
/// </summary>
internal sealed partial class EndPicture : Control
{
    private readonly EndPainter _painter = new();
    private readonly bool _isBright;
    private readonly EndPainter.Lord? _first;
    private readonly IReadOnlyList<Person> _people;
    private readonly IReadOnlyList<EndPainter.Lord> _others;
    private readonly BuildStyle _houses;
    private readonly LandTint? _tint;
    private double _time;

    /// <param name="first">Number of the player who stands in the middle, or null if nobody is left.</param>
    /// <param name="isBright">Whether it is a good end for whoever looks at it.</param>
    public EndPicture(PlayerView view, Stills stills, int? first, bool isBright)
    {
        GameContent content = view.Content;
        IReadOnlyList<Player> players = view.State.Players;
        _isBright = isBright;
        _first = first is { } ruler ? LordOf(ruler) : null;
        _people = first is null ? [] : [.. content.StartingArmyOf(players[first.Value].Faction)
            .Select(squad => content.Units[content.VersionFor(players[first.Value].Faction, squad.Unit)])
            .Where(unit => unit.Role != UnitRole.Champion)
            .Select(unit => PersonOf(unit, players[first.Value].Faction))];
        _others = [.. players.Index().Where(other => other.Index != first).Select(other => LordOf(other.Index))];
        _houses = first is null ? HouseShape.Gabled : content.StyleOf(players[first.Value].Faction).Building;
        _tint = first is null ? null : content.LandAround(players[first.Value].Faction);
        CustomMinimumSize = new Vector2(600, 240);
        ClipContents = true;
        MouseFilter = MouseFilterEnum.Ignore;

        // Pictures of a pack are much larger than they are here.
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;

        // Where nobody knows a lord by sight, they look like the one with whom their people began.
        EndPainter.Lord LordOf(int number)
        {
            Player player = players[number];
            if (view.ArmyOfLord(number)?.Squads.Find(squad => squad.Id == player.Lord) is { } squad)
            {
                return new EndPainter.Lord(PersonOf(content.Units[squad.Unit], player.Faction, squad.Kit, squad.Faith, isLord: true), IsStanding: true);
            }

            UnitDef lord = content.StartingArmyOf(player.Faction).Select(squad => content.Units[squad.Unit]).FirstOrDefault(unit => unit.Role == UnitRole.Champion)
                ?? content.Units[content.VersionFor(player.Faction, content.StartingArmyOf(player.Faction)[0].Unit)];
            bool isLord = lord.Role == UnitRole.Champion && (player.IsDefeated || player.Lord is not null);
            return new EndPainter.Lord(PersonOf(lord, player.Faction, isLord: isLord, isDead: player.IsDefeated), !player.IsDefeated);
        }

        Person PersonOf(UnitDef unit, FactionDef faction, Kit? kit = null, string? faith = null, bool isLord = false, bool isDead = false)
        {
            Color cloth = new(faction.Color);
            return new Person(content.LookOf(unit, faction, kit, faith), cloth, stills.Of(content.PicturesOf(unit, faction, kit, isLord), cloth, isDead));
        }
    }

    /// <summary>For the test: the pictures of a pack that show whoever rules, their people and all other lords.</summary>
    internal (Still? First, IReadOnlyList<Still?> People, IReadOnlyList<Still?> Others) Stills =>
        (_first?.Person.Still, [.. _people.Select(person => person.Still)], [.. _others.Select(lord => lord.Person.Still)]);

    public override void _Process(double delta)
    {
        _time += delta;
        QueueRedraw();
    }

    public override void _Draw()
    {
        _painter.Paint(Size, _isBright, _first, _people, _others, _houses, _tint, (float)_time);
        _painter.DrawOn(this);
    }
}

/// <summary>Draws the end of a game into a box. Real art will replace it.</summary>
internal sealed class EndPainter
{
    /// <summary>Height of the box for which everything has its usual size.</summary>
    private const float UsualHeight = 256;

    /// <summary>Room for the flag of the castle, which is the highest thing.</summary>
    private const float Sky = 16;
    private const float CastleSize = 1.32f;
    private const float RulerSize = 1.15f;
    private const float PeopleSize = 0.78f;
    private const float OthersSize = 0.82f;

    /// <summary>So many of the people of the ruler stand on each side.</summary>
    private const int PeopleOnASide = 5;

    /// <summary>How dark whoever lies there is.</summary>
    private const float Shade = 0.35f;
    private readonly Brush _brush = new();

    /// <summary>Those whom a content pack shows in pictures, and how much was painted before each of them.</summary>
    private readonly List<(int Mark, Still Still, Rect2 Place, float Shade)> _stills = [];

    /// <param name="IsStanding">Whether they still have a realm.</param>
    public readonly record struct Lord(Person Person, bool IsStanding);

    public void DrawOn(CanvasItem item)
    {
        int from = 0;
        foreach ((int mark, Still still, Rect2 place, float shade) in _stills)
        {
            _brush.DrawOn(item.GetCanvasItem(), (from, mark));
            item.DrawTextureRect(still.Texture, place, tile: false, Colors.White.Darkened(BattleActor.Darkness * shade));
            from = mark;
        }

        _brush.DrawOn(item.GetCanvasItem(), (from, _brush.Mark));
    }

    /// <param name="first">Who rules now. Null if nobody is left.</param>
    /// <param name="people">Their troops. Each of them comes again until there are enough.</param>
    /// <param name="tint">How the land around their home differs, or null.</param>
    /// <param name="time">In seconds. Whoever cheers moves their arms.</param>
    public void Paint(Vector2 size, bool isBright, Lord? first, IReadOnlyList<Person> people, IReadOnlyList<Lord> others, BuildStyle houses, LandTint? tint, float time)
    {
        _brush.Clear();
        _stills.Clear();
        float scale = size.Y / UsualHeight;
        Vector2 middle = new(size.X / 2, Sky * scale);
        (Color far, Color near, Color glow) = isBright
            ? (LandColors.Fit(new Color("8fae5c"), tint, LandShape.Meadow), LandColors.Fit(new Color("4d7034"), tint, LandShape.Meadow), new Color("ffe9a3"))
            : (new Color("4a4a42"), new Color("23251f"), new Color("c2502a"));
        _brush.Move(Vector2.Zero, 1);
        _brush.Quad(Vector2.Zero, new Vector2(size.X, 0), size, new Vector2(0, size.Y), far, near);

        // Light of the sun or of a fire from behind the castle.
        _brush.Move(middle + new Vector2(0, 74 * scale), scale);
        _brush.Disc(Vector2.Zero, 3.6f, glow with { A = 0.5f }, glow with { A = 0 });
        Scenery scenery = new(_brush) { Outline = 1, Fog = isBright ? 0 : 0.25f };
        _brush.Move(middle + new Vector2(0, 112 * scale), CastleSize * scale);
        scenery.Place(PlaceShape.Castle, Vector2.Zero, first?.Person.Cloth ?? new Color("696969"), kind: 0, houses);

        FigureModel figures = new(_brush) { Outline = 1.6f };
        if (first is { } ruler)
        {
            for (int number = 0; number < PeopleOnASide * 2 && people.Count > 0; number++)
            {
                int side = number % 2 == 0 ? -1 : 1;
                int row = number / 2;
                Vector2 feet = middle + (new Vector2(side * (92 + (row * 37)), 146 + (row % 2 * 15)) * scale);
                float cheer = 0.62f + (0.38f * MathF.Sin((time * 4.5f) + (number * 1.9f)));
                Stand(people[row % people.Count], feet, PeopleSize, new FigurePose { Facing = Towards(-side), Cast = cheer, Breath = time + number });
            }

            Stand(ruler.Person, middle + (new Vector2(0, 196) * scale), RulerSize, new FigurePose { Facing = Towards(0), Cast = 0.85f + (0.15f * MathF.Sin(time * 2.5f)), Breath = time });
        }

        foreach ((int number, Lord lord) in others.Index())
        {
            int side = number % 2 == 0 ? 1 : -1;
            Vector2 feet = middle + (new Vector2(side * (112 + (number / 2 * 78)), 212 - (number / 2 % 2 * 14)) * scale);
            Stand(lord.Person, feet, OthersSize, lord.IsStanding
                ? new FigurePose { Facing = Towards(-side), Breath = time + number }
                : new FigurePose { Facing = Towards(-side), Fall = 1, Shade = Shade });
        }

        void Stand(Person person, Vector2 feet, float usual, in FigurePose pose)
        {
            _brush.Move(feet, usual * scale);
            _brush.Disc(Vector2.Zero, pose.Fall > 0 ? 0.75f : 0.45f, new Color(0, 0, 0, 0.35f), new Color(0, 0, 0, 0), corners: 16);
            if (person.Still is { } still)
            {
                _stills.Add((_brush.Mark, still, new Rect2(feet - (still.Feet * usual * scale), still.Size * usual * scale), pose.Shade));
                return;
            }

            figures.Draw(person.Look, pose, Vector2.Zero, person.Cloth);
        }
    }

    /// <summary>As an angle on the ground, for somebody who looks to the left, to the right, or at whoever sees the picture.</summary>
    private static float Towards(int side) => (Mathf.Pi / 4) - (side * 0.7f);
}
