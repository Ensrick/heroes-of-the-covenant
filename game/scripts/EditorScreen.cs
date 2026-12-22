using Covenant.Content;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>
/// Here a player makes a map, with the tools below it and what it still needs above. Every change goes into the file, so
/// there is nothing to save and nothing to lose.
/// </summary>
internal sealed partial class EditorScreen : Node
{
    public const string Instructions = "The left mouse button paints or places what is chosen below. Right-click what stands there to change it or take it away. "
        + "Hold the right button to move the map, and turn the wheel to zoom.";

    /// <summary>Painting changes the map many times a second. The file and the search for problems can wait that long.</summary>
    private const double SecondsBetweenFiles = 0.3;

    private static readonly int[] BrushSizes = [1, 3, 5, 9, 17];

    private readonly GameContent _content;
    private readonly MapFolder _folder;
    private readonly Dialog _dialog;
    private readonly Stills _stills;
    private readonly MapEditor _editor;
    private readonly EditorView _view;
    private readonly CanvasLayer _interface = new();
    private readonly PanelContainer _top = Widgets.Panel();
    private readonly PanelContainer _bottom = Widgets.Panel();
    private readonly ScrollContainer _toolbox;
    private readonly LineEdit _name = new() { CustomMinimumSize = new Vector2(180, 0), MaxLength = 40, SelectAllOnFocus = true };
    private readonly Button _undo;
    private readonly Button _redo;
    private readonly Button _play;
    private readonly Label _message = new()
    {
        SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        HorizontalAlignment = HorizontalAlignment.Right,
        AutowrapMode = TextServer.AutowrapMode.WordSmart,
        MouseFilter = Control.MouseFilterEnum.Stop,
    };

    private readonly List<Tool> _tools = [];
    private readonly List<Button> _brushes = [];
    private Tool _tool;
    private int _brush = BrushSizes[2];

    /// <summary>Whom the maker of the map has put together last.</summary>
    private FactionWish _lastFaction = FactionWish.Any;

    /// <summary>Where the map is kept. Null for a new one, until its first change.</summary>
    private string? _file;

    /// <summary>The map as it is in the file.</summary>
    private MapFile _written;
    private double _sinceFile;

    /// <param name="stills">Pictures of units.</param>
    /// <param name="play">What to do when the player wants to try the map.</param>
    /// <param name="openMenu">What to do when they want something else.</param>
    public EditorScreen(GameContent content, MapFolder folder, MapFile map, string? file, Dialog dialog, Stills stills, Action<MapFile> play, Action openMenu)
    {
        (_content, _folder, _file, _dialog, _stills, _written) = (content, folder, file, dialog, stills, map);
        _editor = new MapEditor(content, map);
        _view = new EditorView(content, map) { FreeArea = AreaBetweenBars };
        _view.Touched += Use;
        _view.Opened += Open;
        if (map.Starts is [MapStart first, ..])
        {
            _view.Focus(new GridPoint(first.X, first.Y));
        }

        AddChild(_view);
        AddChild(_interface);

        _name.Text = map.Name;
        _name.TextSubmitted += _ => _name.ReleaseFocus();
        _name.FocusExited += Rename;
        _undo = Widgets.Button("Undo", () => Change(_editor.Undo));
        _undo.TooltipText = "Ctrl+Z";
        _redo = Widgets.Button("Redo", () => Change(_editor.Redo));
        _redo.TooltipText = "Ctrl+Y";
        _play = Widgets.Button("Play", () => play(_editor.Map));
        HBoxContainer row = new();
        foreach (Control control in (Control[])[_name, _undo, _redo, _play, Widgets.Button("Menu (Esc)", openMenu), _message])
        {
            row.AddChild(control);
        }

        _top.AddChild(row);
        _toolbox = Widgets.Scroll(Toolbox());
        _bottom.AddChild(_toolbox);
        _bottom.GrowVertical = Control.GrowDirection.Begin;
        foreach ((PanelContainer panel, Control.LayoutPreset edge) in ((PanelContainer, Control.LayoutPreset)[])[(_top, Control.LayoutPreset.TopWide), (_bottom, Control.LayoutPreset.BottomWide)])
        {
            _interface.AddChild(panel);
            panel.SetAnchorsAndOffsetsPreset(edge);
        }

        _tool = _tools[0];
        Choose(_tool);
        Change(Nothing);
        ShowProblems();
    }

    /// <summary>The map as it is now.</summary>
    public MapFile Map => _editor.Map;

    /// <summary>Everything that has to fit on the screen.</summary>
    public IEnumerable<Control> Panels => [_top, _bottom];

    internal EditorView View => _view;

    /// <summary>Closed while the player tries the map in a game.</summary>
    public bool IsOpen
    {
        get => _view.Visible;
        set
        {
            _interface.Visible = value;
            _view.Visible = value;
            ProcessMode = value ? ProcessModeEnum.Inherit : ProcessModeEnum.Disabled;
            Write();
        }
    }

    public override void _Process(double delta)
    {
        FitToolbox();
        _sinceFile += delta;
        if (_sinceFile >= SecondsBetweenFiles)
        {
            Write();
        }
    }

    /// <summary>The window can be closed at any time.</summary>
    public override void _ExitTree() => Write();

    /// <summary>Undo and redo.</summary>
    /// <returns>Whether the key meant something here.</returns>
    public bool Press(InputEvent key)
    {
        Action? action = key.IsActionPressed("ui_undo", allowEcho: true, exactMatch: true) ? _editor.Undo
            : key.IsActionPressed("ui_redo", allowEcho: true, exactMatch: true) ? _editor.Redo
            : null;
        if (action is null)
        {
            return false;
        }

        Change(action);
        return true;
    }

    /// <summary>Puts the map into its file, if it has changed since the last time.</summary>
    public void Write()
    {
        if (_written != _editor.Map)
        {
            ShowProblems();
            WriteTo(() => _file is null ? _folder.WriteAs(_editor.Map, before: null) : _editor.Map.Write(_file));
        }
    }

    private static void Nothing()
    {
    }

    private void WriteTo(Func<string> write)
    {
        _sinceFile = 0;
        _written = _editor.Map;
        try
        {
            _file = write();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning(error.ToString());
            _message.Text = $"This map could not be saved. {error.Message}";
        }
    }

    private void ShowProblems()
    {
        IReadOnlyList<string> problems = _editor.Map.Check(_content);
        _play.Disabled = problems.Count > 0;
        _message.Text = problems.Count switch
        {
            0 => "Ready to play.",
            1 => $"Not ready to play: {problems[0]}",
            _ => $"Not ready to play: {problems[0]} And {problems.Count - 1} more.",
        };
        _message.TooltipText = string.Join('\n', problems);
    }

    private void Change(Action change)
    {
        change();
        _view.Map = _editor.Map;
        _undo.Disabled = !_editor.CanUndo;
        _redo.Disabled = !_editor.CanRedo;
    }

    /// <summary>The name of the map is also that of its file, so no two maps can share one.</summary>
    private void Rename()
    {
        string name = _name.Text.Trim();
        if (name.Length > 0 && name != _editor.Map.Name)
        {
            if (_folder.IsFree(name, _file))
            {
                Change(() => _editor.Rename(name));
                WriteTo(() => _folder.WriteAs(_editor.Map, _file));
            }
            else
            {
                _dialog.Ask("This name is taken", $"You have another map that is called \"{name}\".", Nothing, ("Back", Nothing));
            }
        }

        _name.Text = _editor.Map.Name;
    }

    private void Use(GridPoint tile, bool isFirst)
    {
        // A click on the map also ends the writing of its name.
        GetViewport().GuiReleaseFocus();
        if (isFirst)
        {
            _editor.BeginStep();
        }

        if (isFirst || _tool.IsBrush)
        {
            Change(() => _tool.Use(tile));
        }
    }

    /// <summary>Asks what to do with whatever is on a tile.</summary>
    private void Open(GridPoint tile)
    {
        if (_editor.StartAt(tile) is { } start)
        {
            LineEdit name = Widgets.TextField(start.Faction.Name);
            SquadList army = new(_content, start.Squads);
            OptionButton kind = Widgets.Choice(["can lead them, or bring their own faction", "can lead them", "cannot lead them"], (int)start.Kind);
            MapSite? home = _editor.SiteAt(tile);
            Ask(
                "Start",
                "The first champion of the army is the lord." + (home is null ? string.Empty : $" {home.Name} belongs to them from the beginning, with its whole garrison."),
                Widgets.Form(("Name", name), ("Army", army), ("Players", kind)),
                () => _editor.Set(start with { Faction = start.Faction with { Name = NameIn(name, start.Faction.Name) }, Squads = army.Squads, Kind = (StartKind)kind.Selected }),
                tile,
                home is null ? [] : [($"Change {home.Name}", () => Open(home, taken: null))]);
        }
        else if (_editor.SiteAt(tile) is { } site)
        {
            Open(site, tile);
        }
        else if (_editor.EventAt(tile) is { } planned)
        {
            EventForm form = new(_content, _editor.Map, planned);
            Ask("Event", string.Empty, form, () => _editor.Set(form.Event), tile);
        }
    }

    /// <param name="taken">Where it can be taken away. Null while somebody starts there.</param>
    private void Open(MapSite site, GridPoint? taken)
    {
        LineEdit name = Widgets.TextField(site.Name);
        SpinBox gold = Widgets.NumberField(site.Loot, 0, 100_000, step: 10);
        SquadList guards = new(_content, site.Guards);
        Ask(
            _content.Places[site.Place].Name,
            taken is null ? "These guards and the gold are only there if nobody starts here." : "Whoever beats the guards finds the gold.",
            Widgets.Form(("Name", name), ("Gold", gold), ("Guards", guards)),
            () => _editor.Set(site with { Name = NameIn(name, site.Name), Loot = Widgets.NumberIn(gold), Guards = guards.Squads }),
            taken);
    }

    private static string NameIn(LineEdit field, string before) => field.Text.Trim() is { Length: > 0 } name ? name : before;

    private void Choose(Tool tool)
    {
        _tool = tool;
        _tools.ForEach(other => other.Button.SetPressedNoSignal(other.Button == tool.Button));
        ChooseBrush(_brush);
    }

    private void ChooseBrush(int size)
    {
        _brush = size;
        for (int index = 0; index < _brushes.Count; index++)
        {
            _brushes[index].Disabled = !_tool.IsBrush;
            _brushes[index].SetPressedNoSignal(BrushSizes[index] == size);
        }

        _view.PaintsLand = _tool.IsBrush;
        _view.Reach = _tool.IsBrush ? Reach : 0;
    }

    /// <summary>Half a tile more than the straight way to its edge, which makes the brush round.</summary>
    private int Reach => (_brush / 2 * Torus.StraightStep) + (Torus.StraightStep / 2);

    /// <summary>With large text there are more lines of tools than fit below the middle of the map. Then they scroll.</summary>
    private void FitToolbox()
    {
        const float MostOfScreen = 0.42f;
        float all = _toolbox.GetChild<Control>(0).GetCombinedMinimumSize().Y;
        _toolbox.CustomMinimumSize = new Vector2(0, Math.Min(all, MostOfScreen * _view.GetViewportRect().Size.Y));
    }

    private VBoxContainer Toolbox()
    {
        VBoxContainer rows = new();
        HFlowContainer land = AddRow(rows, "Land");
        foreach (TerrainDef terrain in _content.Terrains.Values.OrderBy(terrain => !terrain.IsPassable).ThenBy(terrain => terrain.MoveCost).ThenBy(terrain => terrain.Id, StringComparer.Ordinal))
        {
            string hint = terrain.IsPassable ? $"A step costs {terrain.MoveCost} movement." : "Nobody can go there.";
            AddTool(land, terrain.Name, hint, terrain.Color, isBrush: true, tile => _editor.Paint(tile, Reach, terrain.Id));
        }

        // Together in a box, so that they move to the next line together when there is not enough room.
        HBoxContainer brush = new();
        brush.AddChild(new VSeparator());
        brush.AddChild(new Label { Text = "Brush" });
        foreach (int size in BrushSizes)
        {
            Button button = Widgets.Toggle($"{size}", () => ChooseBrush(size));
            button.TooltipText = size == 1 ? "One tile" : $"{size} tiles wide";
            _brushes.Add(button);
            brush.AddChild(button);
        }

        land.AddChild(brush);

        HFlowContainer places = AddRow(rows, "Places");
        foreach (PlaceDef place in _content.Places.Values.OrderByDescending(place => place.Kind).ThenBy(place => place.Tier).ThenBy(place => place.Id, StringComparer.Ordinal))
        {
            AddTool(places, place.Name, EffectText.Describe(_content, place), color: null, isBrush: false, tile => _editor.PutPlace(tile, place));
        }

        HFlowContainer starts = AddRow(rows, "Starts");
        foreach (FactionDef faction in _content.ReadyMadeFactions())
        {
            AddTool(
                starts, faction.Name, "Every faction starts once. Another click moves it. If it starts in a town, the town is its own.", faction.Color, isBrush: false, tile => _editor.PutStart(tile, faction));
        }

        Tool another = null!;
        another = AddTool(starts, "Another faction", "Make a faction of your own, and let it start here too.", color: null, isBrush: false, _ => { });
        another.Button.Pressed += () => AskWhoStarts(another);
        starts.AddChild(new VSeparator());
        AddTool(starts, "Event", "When this happens, do that. Players cannot see where it is.", color: null, isBrush: false, PlanEvent);
        return rows;
    }

    /// <summary>The map gets a new event only when its maker has said what happens. Where something stands already, that opens instead.</summary>
    private void PlanEvent(GridPoint tile)
    {
        if (!_editor.IsFree(tile))
        {
            Open(tile);
            return;
        }

        EventForm form = new(_content, _editor.Map, _editor.NewEventAt(tile));
        Ask("New event", string.Empty, form, () => _editor.Set(form.Event), taken: null);
    }

    /// <param name="taken">Where it stands and can be taken away. Null for something new.</param>
    private void Ask(string title, string text, Control form, Action change, GridPoint? taken, params (string Text, Action Pressed)[] more) => _dialog.Ask(
        title,
        text,
        Nothing,
        Widgets.Scroll(form),
        [
            ("Done", () => Change(change)),
            .. more,
            .. taken is { } tile ? [("Take it away", () => Change(() => _editor.Clear(tile)))] : ((string, Action)[])[],
            ("Cancel", Nothing),
        ]);

    private static HFlowContainer AddRow(VBoxContainer rows, string name)
    {
        HFlowContainer row = new();
        row.AddChild(new Label { Text = name, CustomMinimumSize = new Vector2(55, 0) });
        rows.AddChild(row);
        return row;
    }

    /// <param name="color">A spot of this colour goes in front of the name.</param>
    private Tool AddTool(HFlowContainer row, string name, string hint, string? color, bool isBrush, Action<GridPoint> use)
    {
        Tool tool = null!;
        Button button = Widgets.Toggle(name, () => Choose(tool));
        button.TooltipText = hint;
        if (color is not null)
        {
            Image spot = Image.CreateEmpty(14, 14, useMipmaps: false, Image.Format.Rgba8);
            spot.Fill(new Color(color));
            button.Icon = ImageTexture.CreateFromImage(spot);
        }

        tool = new Tool(button, isBrush, use);
        _tools.Add(tool);
        row.AddChild(button);
        return tool;
    }

    private Rect2 AreaBetweenBars()
    {
        Vector2 screen = _view.GetViewportRect().Size;
        return new Rect2(0, _top.Size.Y, screen.X, screen.Y - _top.Size.Y - _bottom.Size.Y);
    }

    private void AskWhoStarts(Tool tool)
    {
        FactionForm form = new(_content, _lastFaction, _stills);
        _dialog.Ask("Another faction", "Choose who starts here, and then click on the map.", Nothing, form, ("Choose", () =>
        {
            _lastFaction = form.Wish;
            FactionDef faction = Factions.Distinguish(_content, form.Faction, _editor.Map.Starts.Select(start => start.Faction));
            Choose(tool with { Use = tile => _editor.PutStart(tile, faction) });
        }), ("Cancel", Nothing));
    }

    /// <param name="IsBrush">Whether it paints with the brush and while the mouse moves. Everything else is placed once for every click.</param>
    /// <param name="Use">What a click on a tile does.</param>
    private sealed record Tool(Button Button, bool IsBrush, Action<GridPoint> Use);
}
