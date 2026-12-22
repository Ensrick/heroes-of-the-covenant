using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>
/// The inside of a town. A picture shows what stands in its districts. The panel at the side buys what the chosen one offers.
/// Below the picture the player recruits, and decides who works and what the other followers and the guards of the town do.
/// </summary>
public partial class TownScreen : Control
{
    private const int SideWidth = 250;

    /// <summary>Between the picture and the parts below it, and between those.</summary>
    private const int Gap = 8;
    private const int GroundMargin = 12;
    private const int PanelMargin = 10;

    /// <summary>The two parts below the picture stand side by side when each of them can be this wide.</summary>
    private const int LeastWidth = 380;

    private readonly TownPicture _picture = new();
    private readonly Label _name = Widgets.Heading(28);
    private readonly Label _about = LongLabel();
    private readonly Label _districtName = new();
    private readonly VBoxContainer _offers = new();

    // Below the picture: whom the town recruits, who works, and what its other followers and its guards do.
    private readonly GridContainer _people = new();
    private readonly VBoxContainer _followers = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill };
    private readonly Label _aboutWork = LongLabel();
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

    private WorkTable _work = null!;
    private PanelContainer _ground = null!;
    private PanelContainer _side = null!;
    private ScrollContainer _scroll = null!;
    private Button _travellers = null!;
    private Site? _town;
    private string? _district;

    /// <summary>The buildings of the chosen district, each with its button in the list, in the order of the plots.</summary>
    private readonly List<ChoiceButton> _offered = [];
    private int _chosen = -1;
    private float _width;

    public GameSession Session { get; set; } = null!;

    /// <summary>The part of the screen that the town may cover.</summary>
    public Func<Rect2> FreeArea { get; set; } = null!;

    /// <summary>What a building would add, and what it would cost every turn, one line each.</summary>
    public Func<Site, BuildingDef, string> EffectsOf { get; set; } = null!;

    public Action<Site, BuildingDef> Build { get; set; } = null!;

    /// <summary>Whom the player can recruit in a town.</summary>
    public Func<Site, RecruitChoices> RecruitsOf { get; set; } = null!;

    /// <summary>Sends so many followers to work in a district of a town, or lets them go by themselves without a number.</summary>
    public Action<Site, string, int?> Assign { get; set; } = null!;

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

    /// <summary>What stands in the town.</summary>
    internal TownPicture Picture => _picture;

    /// <summary>Who works in the town.</summary>
    internal WorkTable Work => _work;

    /// <summary>How many followers go on guard or elsewhere.</summary>
    internal SpinBox HowMany => _howMany;

    /// <summary>The ground with everything on it that can be scrolled, and the panel beside it. Both have to fit on the screen.</summary>
    public IEnumerable<Control> Panels => [_ground, _side];

    public override void _Ready()
    {
        HBoxContainer row = new();
        AddChild(row);
        row.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        VBoxContainer town = new();
        town.AddThemeConstantOverride("separation", Gap);
        town.AddChild(_picture);
        town.AddChild(_people);
        AddRecruits();
        AddWork();
        AddFollowers();
        _followers.AddThemeConstantOverride("separation", Gap);
        _people.AddChild(_followers);
        _people.AddThemeConstantOverride("h_separation", Gap);
        _people.AddThemeConstantOverride("v_separation", Gap);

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
        column.AddChild(_name);
        column.AddChild(_about);
        column.AddChild(new HSeparator());
        _districtName.MouseFilter = MouseFilterEnum.Stop;
        _districtName.TooltipText = "What helps your whole realm counts once, however many towns have it.\nNumbers in brackets are gold per turn.";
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

        if (!Visible || _town?.Id != town.Id)
        {
            _picture.Forget();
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
        _chosen = districts.FindIndex(district => district.District.Id == _district);
        _picture.Choose = number => Choose(districts[number].District.Id);
        _picture.Explain = (number, plot) => DescribeAt(town, districts[number].Buildings[plot], offers);
        _picture.Describe = (number, plot) => (districts[number].Buildings[plot].Name, StateOf(town, districts[number].Buildings[plot], offers));
        _picture.Build = (number, plot) => Build(town, districts[number].Buildings[plot]);
        _picture.Points = LightUp;
        _picture.Show(
            [.. districts.Select(district => new TownLot(district.District.Name, district.District.Shape, PlotsOf(town, district.Buildings, offers, gold)))],
            _chosen,
            Session.ColorOf(town.Owner),
            campaign.PlaceOf(town).Appearance == PlaceShape.Castle,
            town.Followers,
            [.. town.Guards.Select(guard => BattleActor.LookOf(Session.Content.Units[guard.Unit]))]);

        _name.Text = town.Name;
        PlaceDef place = campaign.PlaceOf(town);
        IReadOnlyList<Traveller> travellers = campaign.TravellersAt(town);
        _travellers.Visible = travellers.Count > 0;
        _about.Text = $"You have {EffectText.Gold(gold)} gold. Followers here: {town.Followers}. "
            + (town.HasBuilt ? $"Built this turn: {Session.Content.Buildings[town.Buildings[^1]].Name}." : "The town can build one thing this turn, and it stands at once.")
            + (EffectText.Visitors(travellers) is { Length: > 0 } visitors ? $" {visitors}" : string.Empty);
        _about.TooltipText = $"Room for buildings up to tier {place.Ceiling} of {BuildingDef.HighestTier}.";
        _about.MouseFilter = MouseFilterEnum.Stop;
        Clear(_offers);
        _offered.Clear();
        _districtName.Text = "Nothing can be built here.";
        foreach ((DistrictDef district, List<BuildingDef> buildings) in districts.Where(district => district.District.Id == _district))
        {
            _districtName.Text = $"{district.Name}: {buildings.Count(building => town.Buildings.Contains(building.Id))} of {buildings.Count} built";
            foreach (BuildingDef building in buildings)
            {
                ChoiceButton offer = Offer(town, building, offers, gold);
                _offers.AddChild(offer);
                _offered.Add(offer);
            }
        }

        _choices.Clear();
        ShowRecruits(RecruitsOf(town));
        ShowWork(town);
        ShowFollowers(town, FollowersOf(town));
        FitTo(FreeArea().Size.X);
    }

    /// <summary>The part where the player recruits. Every group of troops begins a new line, and the heroes come last.</summary>
    private void AddRecruits()
    {
        _recruits.AddThemeConstantOverride("separation", Gap);
        AddPart(_people, "Recruit", _aboutRecruits, _races, _recruits);
    }

    /// <summary>The part where the player decides how many followers work in each industry.</summary>
    private void AddWork()
    {
        _work = new WorkTable(KeepKeysOf) { Assign = (district, workers) => Assign(_town!, district, workers) };
        AddPart(_followers, "Work", _aboutWork, _work);
    }

    /// <summary>The part where guards join the army, and where followers go on guard or elsewhere.</summary>
    private void AddFollowers()
    {
        KeepKeysOf(_howMany.GetLineEdit());
        _sending.AddChild(new Label { Text = "How many followers" });
        _sending.AddChild(_howMany);
        _sending.AddChild(Widgets.Button("Send elsewhere", () => SendElsewhere(_town!, Widgets.NumberIn(_howMany))));
        AddPart(_followers, "Followers and guards", _aboutFollowers, _guards, new HSeparator(), _sending, _waysToGuard, _switch);
    }

    /// <summary>A field gets every key while the player writes in it. These two mean the same as everywhere in the town.</summary>
    private void KeepKeysOf(LineEdit field) => field.GuiInput += pressed =>
    {
        Action? order = pressed.IsActionPressed("ui_cancel") ? Leave : pressed.IsActionPressed("next_place") ? NextTown : null;
        if (order is not null)
        {
            field.AcceptEvent();
            field.ReleaseFocus();
            order();
        }
    };

    private static void AddPart(Container into, string title, params Control[] rows)
    {
        VBoxContainer column = new();
        column.AddChild(Widgets.Heading(24, title));
        foreach (Control row in rows)
        {
            column.AddChild(row);
        }

        PanelContainer part = Widgets.Panel();
        part.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        part.AddChild(column);
        into.AddChild(part);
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

    private void ShowWork(Site town)
    {
        PlayerView campaign = Session.View;
        IReadOnlyList<Industry> industries = campaign.WorkAt(town);
        int working = industries.Sum(industry => industry.Workers);
        string[] kinds = [.. campaign.BuildingsFor(town).Where(building => building.Pays).Select(building => Session.Content.Districts[building.District].Name).Distinct()];
        bool isByHand = campaign.State.Players[Session.HumanPlayer].DirectsFollowers;
        _aboutWork.Text = industries.Count > 0
            ? $"{working} of {town.Followers} followers work. "
                + (isByHand ? "You send all followers yourself, so nobody else begins to work until you say so." : "Recruits take those who have nothing to do first.")
            : $"There is no work here yet. Followers find it once something stands in one of these districts: {string.Join(", ", kinds)}.";
        _work.Fill(Session.Content, industries, town.Followers, isByHand);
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
        const float LeastHeight = 300;
        _picture.CustomMinimumSize = new Vector2(0, Mathf.Clamp(ground * 0.43f, LeastHeight, Math.Max(LeastHeight, FreeArea().Size.Y - (2 * GroundMargin))));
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

    /// <summary>What each plot of a district looks like.</summary>
    /// <param name="buildings">Everything that can stand there, in the order of the plots.</param>
    private Plot[] PlotsOf(Site town, List<BuildingDef> buildings, IReadOnlyList<BuildingDef> offers, int gold) =>
        [.. buildings.Select(building => new Plot(
            town.Buildings.Contains(building.Id) ? PlotState.Built
                : !offers.Contains(building) ? PlotState.Waiting
                : town.HasBuilt || building.Price > gold ? PlotState.Later : PlotState.Offered,
            building.Tier, Session.Content.UseOf(building), building.After is not null))];

    private string DescribeAt(Site town, BuildingDef building, IReadOnlyList<BuildingDef> offers) =>
        $"{building.Name}: {StateOf(town, building, offers)}\n{EffectsOf(town, building)}".TrimEnd();

    /// <summary>A building in the list: what stands already is bright, and what waits for another one is dark.</summary>
    private ChoiceButton Offer(Site town, BuildingDef building, IReadOnlyList<BuildingDef> offers, int gold)
    {
        bool isBuilt = town.Buildings.Contains(building.Id);
        bool isOffered = offers.Contains(building);
        ChoiceButton button = Widgets.Button(
            new Choice(
                $"{building.Name}\n{StateOf(town, building, offers)}",
                !isOffered || building.Price > gold || town.HasBuilt ? null : () => Build(town, building),
                EffectsOf(town, building),
                Look: isBuilt ? ChoiceState.Done : isOffered ? ChoiceState.NotNow : ChoiceState.Locked,
                IsTooDear: isOffered && building.Price > gold),
            pressed => pressed());
        button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        button.Alignment = HorizontalAlignment.Left;
        int plot = _offered.Count;
        button.MouseEntered += () => _picture.PointAt((_chosen, plot));
        button.MouseExited += () => _picture.PointAt(null);
        return button;
    }

    private string StateOf(Site town, BuildingDef building, IReadOnlyList<BuildingDef> offers) =>
        town.Buildings.Contains(building.Id) ? "built" : offers.Contains(building) ? $"{building.Price} gold" : $"needs {Session.Content.Buildings[building.After!].Name}";

    /// <summary>Lights up the button of the building under the mouse in the picture, if its district is open.</summary>
    private void LightUp((int Lot, int Plot)? at)
    {
        for (int plot = 0; plot < _offered.Count; plot++)
        {
            _offered[plot].IsLit = at == (_chosen, plot);
        }
    }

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
