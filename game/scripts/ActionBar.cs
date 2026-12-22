using Covenant.Core.Battles;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>
/// The square buttons right above the orders of a battle, one for everything that the selected squads can do besides
/// moving and attacking: swap weapons, cast the spells of a selected caster, and let casters choose spells by themselves. What
/// they cannot do does not show, and the bar hides when that is everything.
/// </summary>
internal sealed partial class ActionBar : PanelContainer
{
    /// <summary>Between the bar and the panel below it.</summary>
    private const float Gap = 4;
    private const int Margin = 5;
    private const int Separation = 4;

    /// <summary>The digits 1 to 9 aim the first nine spells.</summary>
    private const int SpellKeys = 9;
    private const int LargestName = 13;

    /// <summary>Names of two words leave less room for the picture above them.</summary>
    private const int LargestLongName = 11;
    private const int SmallestName = 10;

    private static readonly Color Weapons = new("3d4a5c");
    private static readonly Color Wood = new("c8a165");
    private static readonly Color Steel = new("d8dde3");

    // The colours with which a spell lights up the squads that it reaches, only darker.
    private static readonly Color Helpful = Colors.Gold.Darkened(0.45f);
    private static readonly Color Harmful = Colors.MediumPurple.Darkened(0.45f);
    private static readonly Color Alone = new("2f4f4a");

    private readonly HFlowContainer _row = new() { Alignment = FlowContainer.AlignmentMode.Center };
    private readonly ActionButton _swap;
    private readonly Label _caster = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly ActionButton _alone;
    private readonly List<ActionButton> _spells = [];
    private readonly Action<int> _aimSpell;

    /// <summary>What the buttons show. They change only when it does.</summary>
    private (Battle Battle, int Shooters, int HandToHand, BattleSquad? Caster, int Mana, int? Aimed, int Casters, int Alone)? _shown;

    /// <param name="swapWeapons">Tells the selected shooters to fight hand to hand, or to shoot again.</param>
    /// <param name="switchCasting">Lets the selected champions choose spells by themselves, or stops that.</param>
    /// <param name="aimSpell">Lets the player choose the target of a spell of the caster, by its number.</param>
    public ActionBar(Action swapWeapons, Action switchCasting, Action<int> aimSpell)
    {
        _aimSpell = aimSpell;
        _swap = new ActionButton(swapWeapons) { Color = Weapons };
        _alone = new ActionButton(switchCasting) { Color = Alone };
        AddThemeStyleboxOverride("panel", new PanelFrame(Margin));

        // A click between the buttons would otherwise reach the battlefield and select nobody.
        MouseFilter = MouseFilterEnum.Stop;
        _row.AddThemeConstantOverride("h_separation", Separation);
        _row.AddThemeConstantOverride("v_separation", Separation);

        // Two lines of it fit beside a button.
        _caster.AddThemeFontSizeOverride("font_size", 14);
        _row.AddChild(_swap);
        _row.AddChild(_caster);
        _row.AddChild(_alone);
        AddChild(_row);
    }

    /// <summary>The buttons that show, from left to right.</summary>
    public IEnumerable<ActionButton> Buttons => ((ActionButton[])[_swap, _alone, .. _spells]).Where(button => button.IsVisibleInTree());

    /// <summary>
    /// The room that the bar takes above the panel below it. It stays the same while the bar hides, so that the
    /// battlefield keeps its size whatever is selected.
    /// </summary>
    public float Height => Math.Max(LeastHeight, Visible ? Gap + Size.Y : 0);

    /// <summary>With all buttons in one row.</summary>
    public const float LeastHeight = Gap + ActionButton.Side + (2 * Margin);

    /// <summary>Shows what the selected squads can do now.</summary>
    public void Refresh(BattleView view)
    {
        List<BattleSquad> shooters = [.. view.SelectedShooters];
        List<BattleSquad> casters = [.. view.SelectedCasters];
        BattleSquad? caster = view.Caster;
        (Battle Battle, int Shooters, int HandToHand, BattleSquad? Caster, int Mana, int? Aimed, int Casters, int Alone) shown =
            (view.Battle, shooters.Count, shooters.Count(squad => squad.FightsHandToHand), caster, caster?.Mana ?? 0, view.AimedSpell, casters.Count, casters.Count(squad => squad.CastsAlone));
        if (_shown == shown)
        {
            return;
        }

        _shown = shown;
        ShowWeapons(shown.Shooters, shown.HandToHand);
        ShowCasting(shown.Casters, shown.Alone);
        _caster.Visible = caster is not null;
        _caster.Text = caster is null ? string.Empty : $"{caster.Unit.Name}\n{caster.Mana} mana";
        while (_spells.Count < (caster?.Spells.Count ?? 0))
        {
            int number = _spells.Count;
            ActionButton button = new(() => _aimSpell(number));
            _spells.Add(button);
            _row.AddChild(button);
        }

        for (int number = 0; number < _spells.Count; number++)
        {
            _spells[number].Visible = caster is not null && number < caster.Spells.Count;
            if (caster is not null && number < caster.Spells.Count)
            {
                ShowSpell(_spells[number], view, caster, number);
            }
        }

        Visible = _swap.Visible || caster is not null;
    }

    /// <summary>How wide the bar becomes at most in a battle, whoever is selected.</summary>
    public float WidestIn(Battle battle, int side)
    {
        BattleSquad[] squads = [.. battle.Squads.Where(squad => squad.Side == side)];
        int buttons = squads.Max(squad => (int?)squad.Spells.Count) ?? 0;
        Font font = _caster.GetThemeFont("font");
        float name = squads.Where(squad => squad.Spells.Count > 0).Max(squad => (float?)font.GetStringSize(squad.Unit.Name, fontSize: 14).X + Separation) ?? 0;
        return ((buttons + (buttons > 0 ? 2 : 1)) * (ActionButton.Side + Separation)) + name + (2 * Margin);
    }

    /// <summary>Puts the bar in the middle, right above the panel below it. With many buttons it wraps rather than cover the cards beside it.</summary>
    /// <param name="aside">What the cards need at each end of the panel.</param>
    public void Place(Control below, float aside)
    {
        float wanted = ((Control[])[_swap, _caster, _alone, .. _spells]).Where(child => child.Visible).Sum(child => child.GetCombinedMinimumSize().X + Separation) - Separation;
        _row.CustomMinimumSize = new Vector2(Math.Clamp(wanted, 0, Math.Max(ActionButton.Side, below.Size.X - (2 * (Gap + Margin + aside)))), 0);

        // Shrinks it to what it holds now.
        Size = Vector2.Zero;
        Position = new Vector2(below.Position.X + ((below.Size.X - Size.X) / 2), below.Position.Y - Gap - Size.Y);
    }

    /// <summary>The picture shows whether the selected shooters shoot, fight hand to hand, or some of each.</summary>
    private void ShowWeapons(int shooters, int handToHand)
    {
        _swap.Visible = shooters > 0;
        _swap.IsOn = shooters > 0 && handToHand == shooters;
        (_swap.Picture, string now, string then) = handToHand == 0
            ? ((Action<CanvasItem, Rect2>)Bow, "The selected shooters shoot while they have shots.", "Swap to fight hand to hand and keep the shots.")
            : handToHand == shooters
            ? (Sword, "The selected shooters fight hand to hand and keep their shots.", "Swap to shoot again.")
            : (BowAndSword, "Some of the selected shooters shoot, the others fight hand to hand.", "Swap to make all of them fight hand to hand.");
        _swap.Explain("F", "Swap Weapons", now, then);
    }

    /// <summary>A star that shines while all selected champions choose spells by themselves, with a word below it that says so.</summary>
    private void ShowCasting(int casters, int alone)
    {
        _alone.Visible = casters > 0;
        _alone.IsOn = casters > 0 && alone == casters;
        (string state, string now, string then) = alone == casters
            ? ("On", $"{(casters == 1 ? "This champion chooses spells alone" : "The selected champions choose spells alone")}, like your captains do. Your orders come first.", "Turn it off to cast every spell yourself.")
            : alone == 0
            ? ("Off", $"{(casters == 1 ? "This champion only casts" : "The selected champions only cast")} what you tell them to.", "Turn it on to let them choose spells alone.")
            : ("Some", "Some of the selected champions choose spells alone, the others only cast what you tell them to.", "Turn it on for all of them.");
        _alone.Picture = (canvas, square) => DrawCasting(canvas, square, state, alone > 0);
        _alone.Explain("C", CastAlone, now, then);
    }

    /// <summary>What the switch for champions who choose spells by themselves is called.</summary>
    internal const string CastAlone = "Cast Alone";

    private static void DrawCasting(CanvasItem canvas, Rect2 square, string state, bool isShining)
    {
        float free = DrawName(canvas, square, state);
        Vector2 middle = square.Position + new Vector2((square.Size.X / 2) + 4, (free / 2) + 2);
        float size = free * 0.46f;
        Vector2[] star = [.. Enumerable.Range(0, 8).Select(corner => middle + (Vector2.FromAngle(corner * Mathf.Tau / 8) * (corner % 2 == 0 ? size : size * 0.36f)))];
        canvas.DrawColoredPolygon(star, isShining ? Colors.Gold : new Color("7d8488"));
        canvas.DrawPolyline([.. star, star[0]], new Color(Colors.Black, 0.7f), 1, antialiased: true);
    }

    /// <summary>Shows a spell of the caster with its key, and greys it out while there is not enough mana for it.</summary>
    private static void ShowSpell(ActionButton button, BattleView view, BattleSquad caster, int number)
    {
        SpellDef spell = caster.Spells[number];
        bool isTooDear = caster.Mana < spell.Mana;
        button.Disabled = isTooDear;
        button.IsOn = view.AimedSpell == number;
        Picture(button, spell, view.Session.Content.Elements[spell.Element]);
        button.Explain(
            number < SpellKeys ? $"{number + 1}" : null,
            spell.Name,
            EffectText.Describe(spell, value => view.Battle.StrengthOf(caster, value)),
            isTooDear ? $"It costs {spell.Mana} mana, and only {caster.Mana} are left. Mana returns at the start of your turn."
                : $"It costs {spell.Mana} of the {caster.Mana} mana left.");
    }

    /// <summary>Gives a button the picture of a spell: its sign beside the key and above the name, so that nothing lies across anything else.</summary>
    internal static void Picture(ActionButton button, SpellDef spell, ElementDef element)
    {
        const float KeyWidth = 12;
        button.Color = spell.Target == SpellTarget.Friend ? Helpful : Harmful;
        button.Picture = (canvas, square) =>
        {
            float free = DrawName(canvas, square, spell.Name);
            Brush brush = new();
            new SpellPainter(brush).DrawSign(element, square.Position + new Vector2((square.Size.X + KeyWidth) / 2, (free / 2) + 1), free * 0.42f);
            brush.DrawOn(canvas);
        };
    }

    private static void Bow(CanvasItem canvas, Rect2 square) => DrawBow(canvas, square.GetCenter(), square.Size.X * 0.8f);

    private static void Sword(CanvasItem canvas, Rect2 square) => DrawSword(canvas, square.GetCenter(), square.Size.X * 0.8f);

    private static void BowAndSword(CanvasItem canvas, Rect2 square)
    {
        // A little low, clear of the key in the corner.
        Vector2 aside = new(square.Size.X / 4, 0);
        Vector2 centre = square.GetCenter() + new Vector2(0, square.Size.Y / 12);
        DrawBow(canvas, centre - aside, square.Size.X * 0.5f);
        DrawSword(canvas, centre + aside, square.Size.X * 0.5f);
    }

    /// <summary>A bow with an arrow on the string, pointing to the right.</summary>
    private static void DrawBow(CanvasItem canvas, Vector2 centre, float size)
    {
        float width = Math.Max(1, size / 14);
        canvas.DrawLine(At(-0.35f, -0.8f), At(-0.35f, 0.8f), Colors.LightGray, width / 2);

        // An arc through both ends of the string that bulges out to 0.35.
        canvas.DrawArc(At(-0.457f, 0), 0.807f * size / 2, -1.438f, 1.438f, 24, Wood, width);
        canvas.DrawLine(At(-0.6f, 0), At(0.8f, 0), Steel, width / 2);
        canvas.DrawLine(At(0.8f, 0), At(0.58f, -0.16f), Steel, width / 2);
        canvas.DrawLine(At(0.8f, 0), At(0.58f, 0.16f), Steel, width / 2);

        Vector2 At(float x, float y) => centre + (new Vector2(x, y) * size / 2);
    }

    /// <summary>A sword, point up.</summary>
    private static void DrawSword(CanvasItem canvas, Vector2 centre, float size)
    {
        float width = Math.Max(1, size / 14);
        canvas.DrawLine(At(0, -0.85f), At(0, 0.3f), Steel, width * 1.5f);
        canvas.DrawLine(At(-0.35f, 0.3f), At(0.35f, 0.3f), Wood, width);
        canvas.DrawLine(At(0, 0.3f), At(0, 0.68f), Wood.Darkened(0.3f), width);
        canvas.DrawCircle(At(0, 0.78f), size / 16, Wood);

        Vector2 At(float x, float y) => centre + (new Vector2(x, y) * size / 2);
    }

    /// <summary>The name of a spell at the lower edge of its button, a word on each line, as large as it fits.</summary>
    /// <returns>How much of the height is free above it.</returns>
    private static float DrawName(CanvasItem canvas, Rect2 square, string name)
    {
        Font font = ThemeDB.FallbackFont;
        float room = square.Size.X - 4;
        string[] words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        int size = words.Length > 1 ? LargestLongName : LargestName;
        while (size > SmallestName && Array.Exists(words, word => font.GetStringSize(word, fontSize: size).X > room))
        {
            size--;
        }

        // The lines are as close as their letters allow.
        float last = square.End.Y - (size / 3f);
        for (int index = 0; index < words.Length; index++)
        {
            string word = Fitted(font, words[index], size, room);
            Vector2 at = new(square.Position.X, last - ((words.Length - 1 - index) * size));
            canvas.DrawStringOutline(font, at, word, HorizontalAlignment.Center, square.Size.X, size, 3, Colors.Black);
            canvas.DrawString(font, at, word, HorizontalAlignment.Center, square.Size.X, size, Colors.White);
        }

        // Capital letters are not as high as a line.
        return last - ((words.Length - 0.2f) * size) - square.Position.Y;
    }

    /// <summary>Cuts a word that is too long even in the smallest letters, and marks the cut with a dot.</summary>
    private static string Fitted(Font font, string word, int size, float room)
    {
        if (font.GetStringSize(word, fontSize: size).X <= room)
        {
            return word;
        }

        string cut = word;
        do
        {
            cut = cut[..^1];
        }
        while (cut.Length > 1 && font.GetStringSize(cut + ".", fontSize: size).X > room);
        return cut + ".";
    }
}
