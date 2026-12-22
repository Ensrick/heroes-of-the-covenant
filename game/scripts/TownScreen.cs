using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>
/// The inside of a town. Every district has a lot with a house for each building that can stand there: filled once it is
/// built, framed while it can be bought, and dark while it waits for what it extends. Until each town has a picture of its
/// own, this stands in for it. The panel at the side buys what the chosen district offers. Below the districts the player
/// recruits, and decides what the followers and guards of the town do.
/// </summary>
public partial class TownScreen : Control
{
    private const int HouseSize = 14;
    private const int SideWidth = 250;

    /// <summary>Three lots fit side by side even with the largest text, so that the parts below them come into sight.</summary>
    private const int LotWidth = 164;
    private const int LotMargin = 6;
    private const int HouseGap = 3;

    /// <summary>Between two lots, and between the parts below them.</summary>
    private const int Gap = 8;
    private const int GroundMargin = 12;
    private const int PanelMargin = 10;

    /// <summary>The two parts below the lots stand side by side when each of them can be this wide.</summary>
    private const int LeastWidth = 380;
    private static readonly Color Built = new("d9b46a");
    private static readonly Color Framed = new("8fa3c2");
    private static readonly Color Waiting = new("2c3340");

    private readonly GridContainer _lots = new();
    private readonly Label _name = new();
    private readonly Label _about = LongLabel();
    private readonly Label _districtName = new();
    private readonly VBoxContainer _offers = new();

    // Below the lots: whom the town recruits, and what its followers and guards do.
    private readonly GridContainer _people = new();
    private readonly Label _aboutRecruits = LongLabel();
    private readonly HFlowContainer _races = new();
    private readonly VBoxContainer _recruits = new();
    private readonly Label _aboutFollowers = LongLabel();
    private readonly HFlowContainer _guards = new();
    private readonly HFlowContainer _sending = new();
    private readonly SpinBox _howMany = Widgets.NumberField(1, 1, 1);
    private readonly HFlowContainer _waysToGuard = new();
    private readonly HFlowContainer _switch = new();

    /// <summary>The choices of each part. Those of one part are all as wide as each other.</summary>
    private readonly List<List<Button>> _choices = [];

    private PanelContainer _ground = null!;
    private PanelContainer _side = null!;
    private ScrollContainer _scroll = null!;
    private Button _travellers = null!;
    private Site? _town;
    private string? _district;
    private float _width;

    public GameSession Session { get; set; } = null!;

    /// <summary>The part of the screen that the town may cover.</summary>
    public Func<Rect2> FreeArea { get; set; } = null!;

    /// <summary>What a building would add, and what it would cost every turn, one line each.</summary>
    public Func<Site, BuildingDef, string> EffectsOf { get; set; } = null!;

    public Action<Site, BuildingDef> Build { get; set; } = null!;

    /// <summary>Whom the player can recruit in a town.</summary>
    public Func<Site, RecruitChoices> RecruitsOf { get; set; } = null!;

    /// <summary>What the player can do with the followers and guards of a town.</summary>
    public Func<Site, FollowerChoices> FollowersOf { get; set; } = null!;

    /// <summary>As whom followers of a town can guard it, once they know how many of them.</summary>
    public Func<Site, Func<int>, IEnumerable<Choice>> WaysToGuard { get; set; } = null!;

    /// <summary>Asks where so many followers of a town go.</summary>
    public Action<Site, int> SendElsewhere { get; set; } = null!;

    /// <summary>Hires mercenaries who stay in the town, or buys from a merchant there.</summary>
    public Action Travellers { get; set; } = null!;

    public Action NextTown { get; set; } = null!;

    public Action Leave { get; set; } = null!;

    /// <summary>The town on show, or nobody while the screen is hidden.</summary>
    public Site? Town => Visible ? _town : null;

    /// <summary>The ground with everything on it that can be scrolled, and the panel beside it. Both have to fit on the screen.</summary>
    public IEnumerable<Control> Panels => [_ground, _side];

    public override void _Ready()
    {
        HBoxContainer row = new();
        AddChild(row);
        row.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        VBoxContainer town = new();
        town.AddThemeConstantOverride("separation", Gap);
        Label about = LongLabel();
        about.Text = "What helps your whole realm counts once, however many towns have it. Numbers in brackets are gold per turn.";
        town.AddChild(about);
        town.AddChild(_lots);
        town.AddChild(_people);
        AddRecruits();
        AddFollowers();
        foreach (Container separated in (Container[])[_lots, _people])
        {
            separated.AddThemeConstantOverride("h_separation", Gap);
            separated.AddThemeConstantOverride("v_separation", Gap);
        }

        _scroll = Widgets.Scroll(town);
        _ground = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        StyleBoxFlat earth = new() { BgColor = new Color("4a5a3a") };
        earth.SetContentMarginAll(GroundMargin);
        _ground.AddThemeStyleboxOverride("panel", earth);
        _ground.AddChild(_scroll);
        row.AddChild(_ground);

        _side = Widgets.Panel();
        _side.CustomMinimumSize = new Vector2(SideWidth, 0);
        VBoxContainer column = new();
        _name.AddThemeFontSizeOverride("font_size", 22);
        column.AddChild(_name);
        column.AddChild(_about);
        column.AddChild(new HSeparator());
        column.AddChild(_districtName);
        ScrollContainer offers = Widgets.Scroll(_offers);
        offers.SizeFlagsVertical = SizeFlags.ExpandFill;
        column.AddChild(offers);
        _travellers = Widgets.Button("Travellers", () => Travellers());
        column.AddChild(_travellers);
        HBoxContainer buttons = new();
        foreach (Button button in (Button[])[Widgets.Button("Next town (P)", () => NextTown()), Widgets.Button("Leave (Esc)", () => Leave())])
        {
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            buttons.AddChild(button);
        }

        column.AddChild(buttons);

        _side.AddChild(column);
        row.AddChild(_side);
    }

    public override void _Process(double delta)
    {
        Rect2 area = FreeArea();
        (Position, Size) = (area.Position, area.Size);
        if (Visible && area.Size.X != _width)
        {
            FitTo(area.Size.X);
        }
    }

    /// <summary>Opens the screen on a town of the player, with the district that was chosen last if it has one.</summary>
    public void Show(Site town)
    {
        if (!Visible)
        {
            _scroll.ScrollVertical = 0;
        }

        _town = town;
        Show();
        Refresh();

        // As many as there is room for, because that is what the buttons right below the number are for.
        _howMany.Value = Math.Clamp(Session.View.FreeRoomAt(town), 1, _howMany.MaxValue);
    }

    /// <summary>Shows what stands in the town now. Nothing happens while the screen is hidden.</summary>
    public void Refresh()
    {
        if (Town is not { } town)
        {
            return;
        }

        PlayerView campaign = Session.View;
        int gold = campaign.State.Players[Session.HumanPlayer].Gold;
        List<(DistrictDef District, List<BuildingDef> Buildings)> districts =
        [
            .. campaign.BuildingsFor(town).GroupBy(building => building.District)
                .Select(district => (Session.Content.Districts[district.Key], district.ToList()))
                .OrderBy(district => district.Item1.Name, StringComparer.Ordinal),
        ];
        if (!districts.Exists(district => district.District.Id == _district))
        {
            _district = districts.Count > 0 ? districts[0].District.Id : null;
        }

        IReadOnlyList<BuildingDef> offers = campaign.OffersAt(town);
        Clear(_lots);
        foreach ((DistrictDef district, List<BuildingDef> buildings) in districts)
        {
            _lots.AddChild(Lot(town, district, buildings, offers));
        }

        _name.Text = town.Name;
        PlaceDef place = campaign.PlaceOf(town);
        IReadOnlyList<Traveller> travellers = campaign.TravellersAt(town);
        _travellers.Visible = travellers.Count > 0;
        _about.Text = $"You have {EffectText.Gold(gold)} gold. Followers here: {town.Followers}. "
            + (town.HasBuilt ? "The town can build again next turn." : "The town can build one thing this turn, and it stands at once.")
            + (EffectText.Visitors(travellers) is { Length: > 0 } visitors ? $" {visitors}" : string.Empty);
        _about.TooltipText = $"Room for buildings up to tier {place.Ceiling} of {BuildingDef.HighestTier}.";
        _about.MouseFilter = MouseFilterEnum.Stop;
        Clear(_offers);
        _districtName.Text = "Nothing can be built here.";
        foreach ((DistrictDef district, List<BuildingDef> buildings) in districts.Where(district => district.District.Id == _district))
        {
            _districtName.Text = district.Name;
            foreach (BuildingDef building in buildings)
            {
                _offers.AddChild(Offer(town, building, offers, gold));
            }
        }

        _choices.Clear();
        ShowRecruits(RecruitsOf(town));
        ShowFollowers(town, FollowersOf(town));
        FitTo(FreeArea().Size.X);
    }

    /// <summary>The part where the player recruits. Every group of troops begins a new line, and the heroes come last.</summary>
    private void AddRecruits()
    {
        _recruits.AddThemeConstantOverride("separation", Gap);
        AddPart("Recruit", _aboutRecruits, _races, _recruits);
    }

    /// <summary>The part where guards join the army, and where followers go on guard or elsewhere.</summary>
    private void AddFollowers()
    {
        // The field gets every key while the player writes in it. These two mean the same as everywhere in the town.
        LineEdit field = _howMany.GetLineEdit();
        field.GuiInput += pressed =>
        {
            Action? order = pressed.IsActionPressed("ui_cancel") ? Leave : pressed.IsActionPressed("next_place") ? NextTown : null;
            if (order is not null)
            {
                field.AcceptEvent();
                field.ReleaseFocus();
                order();
            }
        };
        _sending.AddChild(new Label { Text = "How many followers" });
        _sending.AddChild(_howMany);
        _sending.AddChild(Widgets.Button("Send elsewhere", () => SendElsewhere(_town!, Widgets.NumberIn(_howMany))));
        AddPart("Followers and guards", _aboutFollowers, _guards, new HSeparator(), _sending, _waysToGuard, _switch);
    }

    private void AddPart(string title, params Control[] rows)
    {
        VBoxContainer column = new();
        Label heading = new() { Text = title };
        heading.AddThemeFontSizeOverride("font_size", 20);
        column.AddChild(heading);
        foreach (Control row in rows)
        {
            column.AddChild(row);
        }

        PanelContainer part = Widgets.Panel();
        part.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        part.AddChild(column);
        _people.AddChild(part);
    }

    private void ShowRecruits(RecruitChoices recruits)
    {
        _aboutRecruits.Text = recruits.Text;
        Clear(_races);
        _races.Visible = recruits.Races.Count > 1;
        foreach ((string name, bool isShown, Action show) in recruits.Races)
        {
            Button race = Widgets.Toggle(name, show);
            race.ButtonPressed = isShown;
            _races.AddChild(race);
        }

        Clear(_recruits);
        List<Button> all = [];
        foreach (IReadOnlyList<Choice> group in recruits.Troops.Append(recruits.Heroes).Where(group => group.Count > 0))
        {
            HFlowContainer line = new();
            _recruits.AddChild(line);
            all.AddRange(Fill(line, group));
        }

        _choices.Add(all);
    }

    private void ShowFollowers(Site town, FollowerChoices followers)
    {
        _aboutFollowers.Text = followers.Text;
        _choices.Add(Fill(_guards, followers.Guards));

        // What the player has written counts, even when something else changes before they use it.
        int wanted = Widgets.NumberIn(_howMany);
        _howMany.MaxValue = Math.Max(1, town.Followers);
        _howMany.Value = wanted;
        _sending.Visible = followers.CanSend;
        _choices.Add(Fill(_waysToGuard, WaysToGuard(town, () => Widgets.NumberIn(_howMany))));
        Fill(_switch, [followers.Switch]);
    }

    /// <summary>Puts a button for each choice into a row, in place of those that were there.</summary>
    private static List<Button> Fill(HFlowContainer row, IEnumerable<Choice> choices)
    {
        Clear(row);
        List<Button> buttons = [.. choices.Select(choice => Widgets.Button(choice, pressed => pressed()))];
        foreach (Button button in buttons)
        {
            row.AddChild(button);
        }

        row.Visible = buttons.Count > 0;
        return buttons;
    }

    /// <summary>Puts as much side by side as the width of the town allows.</summary>
    private void FitTo(float width)
    {
        _width = width;

        // The margins of the ground and room for its scroll bar come off.
        float ground = width - SideWidth - (2 * GroundMargin) - 16;
        _lots.Columns = Math.Max(1, (int)((ground + Gap) / (LotWidth + Gap)));
        _people.Columns = ground >= (2 * LeastWidth) + Gap ? 2 : 1;
        float part = ((ground + Gap) / _people.Columns) - Gap - (2 * PanelMargin);
        foreach (List<Button> choices in _choices.Where(choices => choices.Count > 0))
        {
            const int Between = 4;
            float widest = choices.Max(choice => choice.GetMinimumSize().X);
            int columns = Math.Max(1, (int)((part + Between) / (widest + Between)));
            float each = MathF.Floor((part + Between) / columns) - Between;
            choices.ForEach(choice => choice.CustomMinimumSize = new Vector2(each, 0));
        }
    }

    private PanelContainer Lot(Site town, DistrictDef district, List<BuildingDef> buildings, IReadOnlyList<BuildingDef> offers)
    {
        VBoxContainer lot = new();
        Button name = Widgets.Toggle($"{district.Name}\n{buildings.Count(building => town.Buildings.Contains(building.Id))} of {buildings.Count} built", () => Choose(district.Id));
        name.ButtonPressed = district.Id == _district;
        lot.AddChild(name);
        HFlowContainer houses = new();
        houses.AddThemeConstantOverride("h_separation", HouseGap);
        houses.AddThemeConstantOverride("v_separation", HouseGap);
        foreach (BuildingDef building in buildings)
        {
            bool isBuilt = town.Buildings.Contains(building.Id);
            bool isOffered = offers.Contains(building);
            Panel house = new()
            {
                CustomMinimumSize = new Vector2(HouseSize, HouseSize),
                MouseFilter = MouseFilterEnum.Stop,
                TooltipText = $"{building.Name}: {StateOf(building, isBuilt, isOffered)}\n{EffectsOf(town, building)}".TrimEnd(),
            };
            StyleBoxFlat look = new() { BgColor = isBuilt ? Built : isOffered ? Colors.Transparent : Waiting, BorderColor = Framed };
            look.SetBorderWidthAll(isOffered ? 2 : 0);
            house.AddThemeStyleboxOverride("panel", look);
            houses.AddChild(house);
        }

        lot.AddChild(houses);
        PanelContainer framed = new() { CustomMinimumSize = new Vector2(LotWidth, 0) };
        framed.AddThemeStyleboxOverride("panel", Widgets.Background(LotMargin));
        framed.AddChild(lot);
        return framed;
    }

    private Button Offer(Site town, BuildingDef building, IReadOnlyList<BuildingDef> offers, int gold)
    {
        bool isBuilt = town.Buildings.Contains(building.Id);
        bool isOffered = offers.Contains(building);
        Button button = Widgets.Button($"{building.Name}\n{StateOf(building, isBuilt, isOffered)}", () => Build(town, building));
        button.Disabled = !isOffered || building.Price > gold || town.HasBuilt;
        button.TooltipText = EffectsOf(town, building);
        button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        return button;
    }

    private string StateOf(BuildingDef building, bool isBuilt, bool isOffered) =>
        isBuilt ? "built" : isOffered ? $"{building.Price} gold" : $"needs {Session.Content.Buildings[building.After!].Name}";

    private void Choose(string district)
    {
        _district = district;
        Refresh();
    }

    private static Label LongLabel() => new() { AutowrapMode = TextServer.AutowrapMode.WordSmart };

    private static void Clear(Node parent)
    {
        foreach (Node child in parent.GetChildren())
        {
            parent.RemoveChild(child);
            child.QueueFree();
        }
    }
}
