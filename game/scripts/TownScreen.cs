using Covenant.Content;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>What the strip of a town can show.</summary>
internal enum TownPart
{
    /// <summary>Only on a low screen, where the picture and the other parts have to take turns.</summary>
    Picture,
    Recruit,
    Work,
    Guards,
}

/// <summary>
/// The inside of a town. A picture shows what stands in its districts, and the player builds in it or in the list beside it.
/// The strip below recruits, decides who works, or what the other followers and the guards do, one of them at a time. So
/// everything is in sight at once, and only a strip with more than it has room for can be scrolled.
/// </summary>
public partial class TownScreen : Control
{
    /// <summary>The list of buildings gets a share of a wide screen, so that most cards say in one line what a building does.</summary>
    private const float LeastSide = 250;
    private const float MostSide = 320;
    private const float ShareOfSide = 0.18f;
    private const int Gap = 4;
    private const int PanelMargin = 10;

    /// <summary>With less room than this, the picture and the strip would both be too low, so they take turns.</summary>
    private const float LowScreen = 540;
    private const float LeastStrip = 236;
    private const float MostStrip = 360;

    /// <summary>Of the height of the screen.</summary>
    private const float ShareOfStrip = 0.35f;

    /// <summary>More buttons in a row would be hard to find one's way in.</summary>
    private const int MostColumns = 5;

    /// <summary>Two halves of the strip stand side by side when each of them can be this wide.</summary>
    private const int LeastHalf = 400;

    /// <summary>How much of the picture shows on every side of the panel of a recruit, at least.</summary>
    private const float AroundPanel = 16;
    private const float WidestPanel = 1200;
    private const float HighestPanel = 620;

    /// <summary>With more than this under way, the last line of the list only counts the others.</summary>
    private const int MostUnderWay = 4;

    // Beside the picture: what the town is, what is being built there, and what the chosen district offers.
    private readonly TownPicture _picture = new();
    private readonly Label _name = Widgets.Heading(28);
    private readonly Label _about = LongLabel();
    private readonly VBoxContainer _underWay = new();
    private readonly List<(Button Line, string Name, int Turns)> _works = [];
    private readonly Label _districtName = LongLabel();
    private readonly VBoxContainer _offers = new();

    /// <summary>The buildings of the chosen district, each with its button in the list.</summary>
    private readonly List<(BuildingDef Building, BuildingCard Card)> _offered = [];

    /// <summary>What can stand in each district of the town, and on which plots, in the order of the lots of its picture.</summary>
    private List<(DistrictDef District, List<BuildingDef> Buildings, TownPlots Plots)> _all = [];

    // Below the offers: what a village still needs to become a town.
    private readonly VBoxContainer _growing = new();
    private readonly Label _aboutGrowth = LongLabel();
    private Button _keep = null!;
    private Button _grow = null!;

    // Below the picture: whom the town recruits, who works, and what its other followers and its guards do.
    private readonly Dictionary<TownPart, Button> _tabs = [];
    private readonly HFlowContainer _tabRow = new();
    private readonly HBoxContainer _races = new();
    private readonly SignLabel _living = new(SignShape.Followers);
    private readonly VBoxContainer _recruiting = new();
    private readonly Label _aboutRecruits = LongLabel();
    private readonly HFlowContainer _recruits = new();

    /// <summary>On a low screen: keeps the room of the panel free, between the tabs and the cards.</summary>
    private readonly Control _spared = new() { MouseFilter = MouseFilterEnum.Ignore };
    private readonly VBoxContainer _working = new();
    private readonly Label _aboutWork = LongLabel();
    private readonly GridContainer _guarding = new();
    private readonly Label _aboutFollowers = LongLabel();
    private readonly HFlowContainer _guards = new();
    private readonly HFlowContainer _sending = new();
    private readonly SpinBox _howMany = Widgets.NumberField(1, 1, 1);
    private readonly HFlowContainer _waysToGuard = new();

    /// <summary>The choices of each part. Those of one part are all as wide as each other.</summary>
    private readonly List<(IReadOnlyList<ChoiceButton> Buttons, bool IsHalf)> _choices = [];

    // Above the picture: all about the recruit whose card the player has clicked. Beside it nobody can click anything but that.
    private readonly PanelContainer _aboutOne = Widgets.Panel();
    private readonly Control _beside = new();
    private RecruitPicker _picker = null!;

    /// <summary>How far the cards were scrolled before the panel opened.</summary>
    private int _scrolledBefore;

    private WorkTable _work = null!;
    private Control _ground = null!;
    private PanelContainer _strip = null!;
    private PanelContainer _side = null!;
    private ScrollContainer _scroll = null!;
    private CheckButton _switch = null!;
    private Button _travellers = null!;
    private Button _equip = null!;
    private Button _healers = null!;
    private Button _study = null!;
    private Button _scry = null!;
    private Button _returns = null!;
    private Site? _town;

    /// <summary>What kind of place it was when the picture was drawn last.</summary>
    private string? _place;

    /// <summary>The district that each town showed last, by the ids of both. No save keeps it, because it is only for convenience.</summary>
    private readonly Dictionary<string, string> _districts = [];
    private GameSession _session = null!;
    private int _chosen = -1;
    private TownPart _part = TownPart.Recruit;

    /// <summary>On a low screen: whether the picture has its turn.</summary>
    private bool _showsPicture = true;
    private Vector2 _room;

    public GameSession Session
    {
        get => _session;
        set
        {
            // The towns of another game can have the same ids.
            _session = value;
            _districts.Clear();
        }
    }

    /// <summary>The part of the screen that the town may cover.</summary>
    public Func<Rect2> FreeArea { get; set; } = null!;

    /// <summary>What a unit of a player looks like, with what it carries if that is not the usual things, and with its faith if that is not the one of the player.</summary>
    public Func<UnitDef, int, Kit?, string?, Person> PersonOf { get; set; } = null!;

    public Action<Site, BuildingDef> Build { get; set; } = null!;

    /// <summary>Makes a building the goal of the player that cannot begin yet, or puts the goal away if it is that one already.</summary>
    public Action<Site, BuildingDef> Aim { get; set; } = null!;

    /// <summary>Makes a town of a village.</summary>
    public Action<Site> Grow { get; set; } = null!;

    /// <summary>Asks whether something that is under way shall stop.</summary>
    public Action<Site, Construction> CallOff { get; set; } = null!;

    /// <summary>Decides if all followers of a village stay there.</summary>
    public Action<Site, bool> KeepEveryone { get; set; } = null!;

    /// <summary>Whom the player can recruit in a town.</summary>
    public Func<Site, RecruitChoices> RecruitsOf { get; set; } = null!;

    /// <summary>Has the pictures of whoever is shown large.</summary>
    internal LargeSheet LargeSheet { get; set; } = null!;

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

    /// <summary>Has the smiths of the town equip the army that stands there.</summary>
    public Action Equip { get; set; } = null!;

    /// <summary>Has the healers of the town heal the army that stands there.</summary>
    public Action Healers { get; set; } = null!;

    /// <summary>Lets the player choose what a champion studies who stands in the town.</summary>
    public Action Study { get; set; } = null!;

    /// <summary>Lets the player choose a spot on the map that the town shows them.</summary>
    public Action Scry { get; set; } = null!;

    /// <summary>Asks whom the temple shall bring back.</summary>
    public Action BringBack { get; set; } = null!;

    public Action NextTown { get; set; } = null!;

    public Action Leave { get; set; } = null!;

    /// <summary>The town on show, or nobody while the screen is hidden.</summary>
    public Site? Town => Visible ? _town : null;

    /// <summary>What stands in the town.</summary>
    internal TownPicture Picture => _picture;

    /// <summary>Who works in the town.</summary>
    internal WorkTable Work => _work;

    /// <summary>What is being built in the town, one line each.</summary>
    internal IReadOnlyList<Button> UnderWay => [.. _underWay.GetChildren().OfType<Button>()];

    /// <summary>Makes a town of a village, or calls that off.</summary>
    internal Button Growth => _grow;

    /// <summary>How many followers go on guard or elsewhere.</summary>
    internal SpinBox HowMany => _howMany;

    /// <summary>The buttons above it, with the number of followers who have nothing to do.</summary>
    internal Control TabRow => _tabRow;

    /// <summary>The part of the strip that scrolls when there is not enough room.</summary>
    internal ScrollContainer Strip => _scroll;

    /// <summary>The picture, the strip below it, and the panel beside them. On a low screen the picture lies on the strip.</summary>
    public IEnumerable<Control> Panels => _room.Y < LowScreen ? _aboutOne.Visible ? [_aboutOne] : [_strip, _side] : [_aboutOne.Visible ? _aboutOne : _picture, _strip, _side];

    /// <summary>All about the recruit whom the player looks at. It only shows while there is one.</summary>
    internal UnitPanel UnitPanel { get; private set; } = null!;

    public override void _Ready()
    {
        _strip = Widgets.Panel();
        VBoxContainer lines = new();
        FillTabRow();
        lines.AddChild(_tabRow);
        lines.AddChild(_spared);
        VBoxContainer parts = new();
        AddRecruits();
        AddWork();
        AddFollowers();
        foreach (Control part in (Control[])[_recruiting, _working, _guarding])
        {
            parts.AddChild(part);
        }

        _scroll = Widgets.Scroll(parts);
        _scroll.SizeFlagsVertical = SizeFlags.ExpandFill;
        _scroll.AddToGroup(ExplanationMover.Above);
        lines.AddChild(_scroll);
        _strip.AddChild(lines);

        // The picture lies in front, because on a low screen the strip goes on behind it.
        _ground = new Control { MouseFilter = MouseFilterEnum.Ignore };
        _ground.AddChild(_strip);
        _ground.AddChild(_picture);
        AddChild(_ground);

        _side = Widgets.Panel();
        VBoxContainer column = new();
        column.AddChild(_name);
        column.AddChild(_about);
        _underWay.AddThemeConstantOverride("separation", 2);
        column.AddChild(_underWay);
        column.AddChild(new HSeparator());
        _districtName.MouseFilter = MouseFilterEnum.Stop;
        _districtName.TooltipText = "Spells and mana are for your whole realm.\nOne town that has them is enough.";
        column.AddChild(_districtName);
        ScrollContainer offers = Widgets.Scroll(_offers);
        offers.SizeFlagsVertical = SizeFlags.ExpandFill;
        offers.AddToGroup(ExplanationMover.OnTheLeft);
        column.AddChild(offers);
        _keep = Widgets.Switch(
            "Keep everyone here",
            "Off: followers with nothing to do leave for work elsewhere, or for your closest town.\nOn: everyone stays and new ones come here first, so the village grows.",
            () => KeepEveryone(_town!, _keep.ButtonPressed));
        _grow = Widgets.Button(string.Empty, () =>
        {
            if (CampaignView.GrowingAt(_town!) is { } work)
            {
                CallOff(_town!, work);
            }
            else
            {
                Grow(_town!);
            }
        });
        _grow.GuiInput += input =>
        {
            // The first half of a double click has just begun it, and nobody wants to end it with the second one.
            if (input is InputEventMouseButton { DoubleClick: true } && CampaignView.GrowingAt(_town!) is not null)
            {
                _grow.AcceptEvent();
            }
        };
        foreach (Control part in (Control[])[new HSeparator(), _aboutGrowth, _keep, _grow])
        {
            _growing.AddChild(part);
        }

        column.AddChild(_growing);
        _travellers = Widgets.Button("Travellers", () => Travellers());
        _equip = Widgets.Button("Equip", () => Equip());
        _healers = Widgets.Button("Healers", () => Healers());
        _study = Widgets.Button("Study", () => Study());
        _scry = Widgets.Button("Scry", () => Scry());
        _returns = Widgets.Button("Bring back", () => BringBack());

        // A town with everything has more of them than fit side by side.
        HFlowContainer visits = new();
        foreach (Button button in (Button[])[_equip, _healers, _study, _scry, _returns, _travellers])
        {
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            visits.AddChild(button);
        }

        column.AddChild(visits);
        HBoxContainer buttons = new();
        foreach (Button button in (Button[])[Widgets.Button("Next town (P)", () => NextTown()), Widgets.Button("Leave (Esc)", () => Leave())])
        {
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            buttons.AddChild(button);
        }

        column.AddChild(buttons);
        _side.AddChild(column);
        AddChild(_side);
        AddPanel();
    }

    /// <summary>The panel of a recruit, in front of everything else. A click beside it closes it.</summary>
    private void AddPanel()
    {
        UnitPanel = new UnitPanel(LargeSheet) { Back = () => _picker.Choose(null) };
        _picker = new RecruitPicker(UnitPanel, Fit);
        _aboutOne.AddChild(UnitPanel);
        _beside.GuiInput += input =>
        {
            if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right })
            {
                _beside.AcceptEvent();
                _picker.Choose(null);
            }
        };
        AddChild(_beside);
        AddChild(_aboutOne);
        (_beside.Visible, _aboutOne.Visible) = (false, false);
        _scroll.Resized += Reveal;
        _recruits.SortChildren += Reveal;
    }

    public override void _Input(InputEvent @event)
    {
        if (IsVisibleInTree() && _picker.Click(@event))
        {
            GetViewport().SetInputAsHandled();
        }
    }

    /// <summary>Keys for the panel of a recruit. Everything else has to get past it.</summary>
    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (!IsVisibleInTree() || !_aboutOne.Visible)
        {
            return;
        }

        if (@event.IsActionPressed("ui_cancel"))
        {
            _picker.Choose(null);
        }
        else if (!_picker.Press(@event))
        {
            return;
        }

        GetViewport().SetInputAsHandled();
    }

    public override void _Process(double delta)
    {
        Rect2 area = FreeArea();
        (Position, Size) = (area.Position, area.Size);
        if (Visible && area.Size != _room)
        {
            Fit();
        }
    }

    /// <summary>
    /// Opens the screen on a town of the player. The first time it shows the district whose next building brings the most, and
    /// later the one that it showed last. What the strip shows stays the same from town to town.
    /// </summary>
    public void Show(Site town)
    {
        if (!Visible || _town?.Id != town.Id)
        {
            _picture.Forget();
            _scroll.ScrollVertical = 0;
            _picker.Choose(null);
        }

        // Whoever comes in wants to see the town first.
        _showsPicture |= !Visible;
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

        if (_place != town.Place)
        {
            // It has grown, and what stands where is new.
            _place = town.Place;
            _picture.Forget();
        }

        PlayerView campaign = Session.View;
        int gold = campaign.State.Players[Session.HumanPlayer].Gold;
        List<(DistrictDef District, List<BuildingDef> Buildings, TownPlots Plots)> districts = _all =
        [
            .. campaign.BuildingsFor(town).GroupBy(building => building.District)
                .Select(district => (Session.Content.Districts[district.Key], district.ToList(), new TownPlots(Session.Content, [.. district])))
                .OrderBy(district => district.Item1.Name, NameOrder.Instance),
        ];
        IReadOnlyList<BuildingDef> offers = campaign.OffersAt(town);
        _chosen = districts.FindIndex(district => district.District.Id == _districts.GetValueOrDefault(town.Id));
        if (_chosen < 0 && districts.Count > 0)
        {
            string? best = campaign.BestDistrictAt(town);
            _chosen = Math.Max(0, districts.FindIndex(district => district.District.Id == best));
            _districts[town.Id] = districts[_chosen].District.Id;
        }

        _picture.Choose = number => Choose(districts[number].District.Id);
        _picture.Explain = (number, plot) => DescribeAt(town, districts[number].Plots, plot);
        _picture.Describe = (number, plot) =>
        {
            BuildingDef building = districts[number].Plots.SpeaksOf(town, plot);
            return (building.Name, StateOf(town, building), NextFor(town, building, offers, gold));
        };
        _picture.Build = (number, plot) => Build(town, districts[number].Plots.SpeaksOf(town, plot));
        _picture.CallOff = (number, plot) => CallOff(town, WorkOn(town, districts[number].Plots.SpeaksOf(town, plot))!);
        _picture.Points = LightUp;
        _picture.Show(
            [.. districts.Select(district => new TownLot(district.District.Name, district.District.Shape, PlotsOf(town, district.Plots, offers, gold)))],
            _chosen,
            Session.Content.StyleOf(town),
            Session.Land.TintAt(town.Position),
            Session.ColorOf(town.Owner),
            campaign.PlaceOf(town).Appearance,
            town.Followers,
            [.. town.Guards.Select(guard => PersonOf(Session.Content.Units[guard.Unit], town.Owner, guard.Kit, guard.Faith))]);

        _name.Text = town.Name;
        PlaceDef place = campaign.PlaceOf(town);
        IReadOnlyList<Traveller> travellers = campaign.TravellersAt(town);
        _travellers.Visible = travellers.Count > 0;
        SmithText.Dress(_equip, campaign, town, isOurs: true);
        HealerText.Dress(_healers, campaign, town, isOurs: true);
        StudyText.Dress(_study, campaign, town, isOurs: true);
        ServiceText.Dress(_scry, campaign, town, isOurs: true);
        FallenText.Dress(_returns, campaign, town, isOurs: true);
        _equip.GetParent<Control>().Visible = _equip.Visible || _healers.Visible || _study.Visible || _scry.Visible || _returns.Visible || _travellers.Visible;
        ShowGrowth(town, place, gold);
        _about.Text = (EffectText.Visitors(travellers) is { Length: > 0 } visitors ? $"{visitors} " : string.Empty)
            + (town.IsResting ? DeedText.Damaged : town.UnderWay.Count == 0 ? "Nothing is being built." : "Being built:");
        _about.TooltipText = "You can build as much at once as you have the gold for.\nYou pay when it begins, and it stands when one of your turns begins.\n"
            + $"Buildings up to tier {place.Ceiling} of {BuildingDef.HighestTier} fit in here.";
        _about.MouseFilter = MouseFilterEnum.Stop;
        ShowUnderWay(town);
        Clear(_offers);
        _offered.Clear();
        _districtName.Text = "Nothing can be built here.";
        if (_chosen >= 0)
        {
            (DistrictDef district, List<BuildingDef> buildings, TownPlots plots) = districts[_chosen];
            _districtName.Text = $"{district.Name}: {buildings.Count(building => town.Buildings.Contains(building.Id))} of {buildings.Count} built";
            foreach (BuildingDef building in buildings)
            {
                BuildingCard offer = Offer(town, building, plots.PlotOf(building.Id), offers, gold);
                _offers.AddChild(offer);
                _offered.Add((building, offer));
            }
        }

        _choices.Clear();
        _living.TooltipText = $"Followers here: {town.Followers}. With nothing to do: {campaign.IdleAt(town)}.\nEvery recruit and every guard takes one. Magical creatures do not.";
        ShowRecruits(town, RecruitsOf(town));
        ShowWork(town);
        ShowFollowers(town, FollowersOf(town));
        Fit();
    }

    /// <summary>What is being built here, whatever is done first at the beginning. A click leads to it.</summary>
    private void ShowUnderWay(Site town)
    {
        Clear(_underWay);
        _works.Clear();
        Construction[] works = [.. ConstructionText.InOrder(town)];
        int shown = works.Length <= MostUnderWay ? works.Length : MostUnderWay - 1;
        IReadOnlyList<BuildingDef> possible = Session.View.BuildingsFor(town);
        foreach (Construction work in works[..shown])
        {
            // Whoever has taken the town may have no use for it. Then it has no place in the picture.
            BuildingDef? building = possible.FirstOrDefault(other => other.Id == work.Building);
            Button line = AddLine(NameWithTime(work), building is null ? "A click asks whether to call it off." : "A click shows where.", () =>
            {
                if (building is null)
                {
                    CallOff(town, work);
                }
                else
                {
                    PointAt(building);
                }
            });
            _works.Add((line, ConstructionText.NameOf(Session.View, town, work), Session.View.TurnsLeft(work)));
        }

        if (shown < works.Length)
        {
            BuildingDef? next = works[shown..].Select(work => possible.FirstOrDefault(other => other.Id == work.Building)).OfType<BuildingDef>().FirstOrDefault();
            AddLine($"and {works.Length - shown} more", string.Join('\n', works[shown..].Select(NameWithTime)), () =>
            {
                if (next is not null)
                {
                    PointAt(next);
                }
            });
        }

        string NameWithTime(Construction work) => $"{ConstructionText.NameOf(Session.View, town, work)} in {ConstructionText.Turns(Session.View.TurnsLeft(work))}";

        Button AddLine(string text, string hint, Action press)
        {
            Button line = Widgets.LowButton(text, press);
            (line.TooltipText, line.Alignment, line.ClipText) = ($"{text}\n{hint}", HorizontalAlignment.Left, true);
            _underWay.AddChild(line);
            return line;
        }
    }

    /// <summary>What the place can become, and what is still missing for it.</summary>
    private void ShowGrowth(Site place, PlaceDef now, int gold)
    {
        (_growing.Visible, _keep.Visible) = (now.Grows is not null || now.Kind == PlaceKind.Village, now.Kind == PlaceKind.Village);
        (_aboutGrowth.Visible, _grow.Visible, _keep.ButtonPressed) = (now.Grows is not null, now.Grows is not null, place.KeepsEveryone);
        if (now.Grows is not { } growth)
        {
            return;
        }

        PlaceDef next = Session.Content.Places[growth.Into];
        string into = next.Name.ToLowerInvariant();
        if (CampaignView.GrowingAt(place) is { } work)
        {
            // The list above needs the room.
            _aboutGrowth.Visible = false;
            _grow.Text = $"Growing: {ConstructionText.Left(Session.View.TurnsLeft(work))}";
            _grow.Disabled = false;
            _grow.TooltipText = $"It grows into a {into}. Until then everything here goes on as it is.\nA click asks whether to call it off.\n{ConstructionText.Refund(Session.View, work)}";
            return;
        }

        _aboutGrowth.Text = $"It can grow into a {into} with {growth.Followers} followers. {place.Followers} live here.";
        _grow.Text = $"Grow: {ConstructionText.CostOf(growth.Price, growth.Turns)}";
        string missing = place.Followers < growth.Followers ? $"\n{growth.Followers - place.Followers} followers are missing."
            : place.IsResting ? $"\n{DeedText.Damaged}" : gold < growth.Price ? "\nThere is not enough gold." : string.Empty;
        _grow.Disabled = missing.Length > 0;
        _grow.TooltipText = $"Room for {next.Workplaces} workers in each industry, not only {now.Workplaces}.\nRoom for buildings up to tier {next.Ceiling}.\n"
            + $"Pays {EffectText.Amounts(next.Income, next.Yields)} per turn by itself, not {EffectText.Amounts(now.Income, now.Yields)}.\n"
            + "But it recruits nobody until you build a guild, and new followers only come to villages.\nEverything here stays." + missing;
    }

    /// <summary>The button that opens a part of the strip.</summary>
    internal Button TabOf(TownPart part) => _tabs[part];

    /// <summary>What the strip can show, and on the right who lives here.</summary>
    private void FillTabRow()
    {
        foreach (TownPart part in Enum.GetValues<TownPart>())
        {
            Button tab = Widgets.Toggle(part == TownPart.Picture ? "Town" : string.Empty, () => Open(part));
            _tabs[part] = tab;
            _tabRow.AddChild(tab);
        }

        // The second row of buttons belongs to the recruits, when there are several races or elite squads.
        _tabRow.AddChild(_races);
        _tabRow.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        _tabRow.AddChild(_living);

        // Large numbers can need a second line, and on a low screen the picture has to leave room for it.
        _tabRow.Resized += () =>
        {
            if (Town is not null)
            {
                Fit();
            }
        };
    }

    private void Open(TownPart part)
    {
        _showsPicture = part == TownPart.Picture;
        if (!_showsPicture)
        {
            _part = part;
            _scroll.ScrollVertical = 0;
        }

        _picker.Choose(null);
        Fit();
    }

    /// <summary>The part where the player recruits. Whoever can join right now comes first, and whoever waits for a building last.</summary>
    private void AddRecruits()
    {
        _recruiting.AddChild(_aboutRecruits);
        _recruiting.AddChild(_recruits);
    }

    /// <summary>The part where the player decides how many followers work in each industry.</summary>
    private void AddWork()
    {
        _work = new WorkTable(KeepKeysOf) { Assign = (district, workers) => Assign(_town!, district, workers) };
        _working.AddChild(_aboutWork);
        _working.AddChild(_work);
    }

    /// <summary>The part where guards join the army, and where followers go on guard or elsewhere.</summary>
    private void AddFollowers()
    {
        KeepKeysOf(_howMany.GetLineEdit());
        _sending.AddChild(new Label { Text = "How many followers" });
        _sending.AddChild(_howMany);
        _sending.AddChild(Widgets.Button("Send elsewhere", () => SendElsewhere(_town!, Widgets.NumberIn(_howMany))));
        _switch = Widgets.Switch(FollowerText.Switch, FollowerText.AboutSwitch, () => FollowersOf(_town!).Flip());
        _switch.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;

        _guarding.AddThemeConstantOverride("h_separation", 3 * Gap);
        foreach (Control[] rows in (Control[][])[[_aboutFollowers, _guards], [_sending, _waysToGuard, _switch]])
        {
            VBoxContainer half = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            foreach (Control row in rows)
            {
                half.AddChild(row);
            }

            _guarding.AddChild(half);
        }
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

    private void ShowRecruits(Site town, RecruitChoices recruits)
    {
        Button tab = _tabs[TownPart.Recruit];
        IReadOnlyList<ChoiceButton> all = _picker.Fill(recruits.All);
        tab.Text = $"Recruit: {(all.Count == 0 ? 0 : Session.View.RecruitsLeftAt(town))} left";
        tab.TooltipText = recruits.Rules;
        _aboutRecruits.Text = recruits.Text;
        _aboutRecruits.Visible = all.Count == 0;
        Clear(_races);
        foreach ((string name, bool isShown, Action show) in recruits.Races.Where(_ => recruits.Races.Count > 1))
        {
            Button race = Widgets.Toggle(name, show);
            race.ButtonPressed = isShown;
            _races.AddChild(race);
        }

        if (recruits.Elites is { } elites)
        {
            Button kind = Widgets.Toggle(RecruitChoices.EliteSquads, elites.Flip);
            kind.ButtonPressed = elites.AreShown;
            kind.TooltipText = "Shows the few strong and dear squads by themselves.\nAnother click shows all others again.";
            _races.AddChild(kind);
        }

        _choices.Add((Fill(_recruits, all), false));
    }

    private void ShowWork(Site town)
    {
        PlayerView campaign = Session.View;
        IReadOnlyList<Industry> industries = campaign.WorkAt(town);
        string[] kinds = [.. campaign.BuildingsFor(town).Where(building => building.Pays).Select(building => Session.Content.Districts[building.District].Name).Distinct()];
        bool isByHand = campaign.State.Players[Session.HumanPlayer].DirectsFollowers;
        Button tab = _tabs[TownPart.Work];
        tab.Text = $"Work: {industries.Sum(industry => industry.Workers)} of {town.Followers}";
        tab.TooltipText = "How many of your followers here have work.\nThey go first where something is short, then where they bring the most gold. "
            + "Or you write how many should work in a district.";
        _aboutWork.Text = industries.Count == 0 ? $"No work here yet. Build something in one of these districts first: {string.Join(", ", kinds)}."
            : isByHand ? "Nobody else begins to work until you say so here." : string.Empty;
        _aboutWork.Visible = _aboutWork.Text.Length > 0;
        _work.Fill(Session.Content, industries, town.Followers, isByHand);
    }

    private void ShowFollowers(Site town, FollowerChoices followers)
    {
        Button tab = _tabs[TownPart.Guards];
        int coming = Session.View.GuardsComingTo(town).Count;
        tab.Text = $"Guards: {town.Guards.Count}{(coming > 0 ? $"+{coming}" : string.Empty)} of {Session.View.RoomAt(town)}";
        tab.TooltipText = followers.Rules + (coming > 0 ? $"\n{coming} more {(coming == 1 ? "is" : "are")} on the way." : string.Empty);
        _aboutFollowers.Text = followers.Text;
        _choices.Add((Fill(_guards, followers.Guards), true));

        // What the player has written counts, even when something else changes before they use it.
        int wanted = Widgets.NumberIn(_howMany);
        _howMany.MaxValue = Math.Max(1, town.Followers);
        _howMany.Value = wanted;
        _sending.Visible = followers.CanSend;
        _choices.Add((Fill(_waysToGuard, WaysToGuard(town, () => Widgets.NumberIn(_howMany))), true));
        _switch.SetPressedNoSignal(followers.GoByThemselves);
    }

    /// <summary>Puts a button for each choice into a row, in place of those that were there.</summary>
    private static IReadOnlyList<ChoiceButton> Fill(HFlowContainer row, IEnumerable<Choice> choices) => Fill(row, [.. choices.Select(choice => Widgets.Button(choice, pressed => pressed()))]);

    private static IReadOnlyList<ChoiceButton> Fill(HFlowContainer row, IReadOnlyList<ChoiceButton> buttons)
    {
        Clear(row);
        foreach (ChoiceButton button in buttons)
        {
            // They get their width from here, see Fit.
            button.ClipText = true;
            row.AddChild(button);
        }

        row.Visible = buttons.Count > 0;
        return buttons;
    }

    /// <summary>
    /// What a line of the list says about something that is being built. Like in the list at the left, the word "turns" is left out where
    /// it does not fit beside a long name.
    /// </summary>
    internal string LineFor(Button line, string name, int turns)
    {
        string text = $"{name} in {ConstructionText.Turns(turns)}";
        float room = _side.Size.X - _side.GetThemeStylebox("panel").GetMinimumSize().X - line.GetThemeStylebox("normal").GetMinimumSize().X;
        return line.GetThemeFont("font").GetStringSize(text, fontSize: line.GetThemeFontSize("font_size")).X <= room ? text : $"{name} in {turns}";
    }

    /// <summary>
    /// Gives everything its place. The strip gets about a third of the height, which is enough for three rows of recruits on a
    /// usual screen, and the picture gets the rest. On a low screen each of them gets the whole room in turn.
    /// </summary>
    private void Fit()
    {
        _room = FreeArea().Size;
        bool isLow = _room.Y < LowScreen;
        float side = MathF.Round(Mathf.Clamp(_room.X * ShareOfSide, LeastSide, MostSide));
        (_side.Position, _side.Size) = (new Vector2(_room.X - side, 0), new Vector2(side, _room.Y));
        _works.ForEach(work => work.Line.Text = LineFor(work.Line, work.Name, work.Turns));
        _ground.Size = new Vector2(_room.X - side, _room.Y);
        _tabs[TownPart.Picture].Visible = isLow;
        _picture.Visible = !isLow || _showsPicture;
        _scroll.Visible = !isLow || !_showsPicture;
        foreach ((TownPart part, Button tab) in _tabs)
        {
            tab.SetPressedNoSignal(part == (isLow && _showsPicture ? TownPart.Picture : _part));
        }

        (_recruiting.Visible, _working.Visible, _guarding.Visible) = (_part == TownPart.Recruit, _part == TownPart.Work, _part == TownPart.Guards);
        _races.Visible = _scroll.Visible && _part == TownPart.Recruit && _races.GetChildCount() > 0;

        // On a low screen this should fit in one line with everything else, and the explanation has the rest.
        int idle = Session.View.IdleAt(_town!);
        _living.Text = isLow ? $"{idle} idle" : $"{idle} of {_town!.Followers} idle";

        float strip = isLow ? _room.Y : Mathf.Clamp(_room.Y * ShareOfStrip, LeastStrip, MostStrip);
        (_strip.Position, _strip.Size) = (new Vector2(0, _room.Y - strip), new Vector2(_ground.Size.X, strip));
        float above = isLow ? PanelMargin + Math.Max(_tabRow.Size.Y, _tabs[TownPart.Recruit].GetCombinedMinimumSize().Y) + Gap : 0;
        Vector2 margin = isLow ? new Vector2(PanelMargin, above) : Vector2.Zero;
        (_picture.Position, _picture.Size) = (margin, isLow ? _ground.Size - margin - new Vector2(PanelMargin, PanelMargin) : new Vector2(_ground.Size.X, _room.Y - strip));

        // The margins of the strip and room for its scroll bar come off.
        float inside = _ground.Size.X - (2 * PanelMargin) - 12;
        bool hasHalves = inside >= (2 * LeastHalf) + (3 * Gap);
        _guarding.Columns = hasHalves ? 2 : 1;
        _work.Columns = inside >= (2 * _work.LeastWidth) + Gap ? 2 : 1;
        foreach ((IReadOnlyList<ChoiceButton> choices, bool isHalf) in _choices)
        {
            Spread(choices, isHalf && hasHalves ? (inside - (3 * Gap)) / 2 : inside);
        }

        FitPanel(isLow);
    }

    /// <summary>Makes buttons as wide as each other, so that they fill rows of a certain width.</summary>
    internal static void Spread(IReadOnlyList<ChoiceButton> choices, float room)
    {
        if (choices.Count == 0)
        {
            return;
        }

        float widest = choices.Max(choice => choice.LeastWidth);
        int columns = Math.Clamp((int)((room + Gap) / (widest + Gap)), 1, MostColumns);
        float each = MathF.Floor((room + Gap) / columns) - Gap;
        foreach (ChoiceButton choice in choices)
        {
            choice.CustomMinimumSize = new Vector2(each, 0);
        }
    }

    /// <summary>
    /// The panel of a recruit lies on the picture of the town, and leaves its edges in sight. A low screen has no room for that, so there it
    /// takes everything above one row of cards, also the place of the tabs.
    /// </summary>
    private void FitPanel(bool isLow)
    {
        bool isOpen = _picker.Chosen is not null && _part == TownPart.Recruit && !(isLow && _showsPicture);
        if (isOpen && !_aboutOne.Visible)
        {
            _scrolledBefore = _scroll.ScrollVertical;
        }
        else if (!isOpen && _aboutOne.Visible)
        {
            // The cards may have moved so that the one of whoever is chosen shows. Now they are where the player has left them.
            _scroll.ScrollVertical = _scrolledBefore;
        }

        (_beside.Visible, _aboutOne.Visible, _spared.Visible) = (isOpen, isOpen, isOpen && isLow);
        if (!isOpen)
        {
            return;
        }

        if (isLow)
        {
            float tabs = PanelMargin + _tabRow.Size.Y + Gap;
            float height = _room.Y - (_picker.Card!.GetCombinedMinimumSize().Y + (2 * Gap) + PanelMargin);
            UnitPanel.FitTo(height - (2 * PanelMargin));
            (_aboutOne.Position, _aboutOne.Size) = (Vector2.Zero, new Vector2(_room.X, height));
            _spared.CustomMinimumSize = new Vector2(0, _aboutOne.Size.Y - tabs - Gap);
            (_beside.Position, _beside.Size) = (_aboutOne.Position, _aboutOne.Size);
        }
        else
        {
            Vector2 most = _picture.Size - new Vector2(2 * AroundPanel, 2 * AroundPanel);
            (_beside.Position, _beside.Size) = (_picture.Position, _picture.Size);
            Vector2 size = new(Math.Min(most.X, WidestPanel), Math.Min(most.Y, HighestPanel));
            UnitPanel.FitTo(size.Y - (2 * PanelMargin));
            _aboutOne.Size = size;
            _aboutOne.Position = (_picture.Position + ((_picture.Size - _aboutOne.Size) / 2)).Round();
        }

        Reveal();
    }

    /// <summary>The card of whoever the panel is about has to be in sight, whenever the cards or their room change.</summary>
    private void Reveal() => Callable.From(() =>
    {
        if (IsInstanceValid(this) && _aboutOne.IsVisibleInTree() && _picker.Card is { } card && card.IsInsideTree())
        {
            _scroll.EnsureControlVisible(card);
        }
    }).CallDeferred();

    /// <summary>What each plot of a district looks like, and what one can do there.</summary>
    private Plot[] PlotsOf(Site town, TownPlots plots, IReadOnlyList<BuildingDef> offers, int gold)
    {
        return [.. Enumerable.Range(0, plots.Count).Select(PlotAt)];

        Plot PlotAt(int plot)
        {
            (BuildingDef stands, BuildingDef next, BuildingDef first) = (plots.StandsOn(town, plot), plots.SpeaksOf(town, plot), plots.FirstOn(plot));
            return new Plot(
                StateAt(stands), StateAt(next), stands.Tier, Session.Content.UseOf(stands), Extends: first.After is not null, Session.Content.IsMain(first),
                ConstructionText.LeftOf(Session.View, town, next) ?? string.Empty);
        }

        PlotState StateAt(BuildingDef building) =>
            town.Buildings.Contains(building.Id) ? PlotState.Built
                : WorkOn(town, building) is not null ? PlotState.UnderWay
                : !offers.Contains(building) ? PlotState.Waiting
                : building.Price > gold ? PlotState.Later : PlotState.Offered;
    }

    /// <summary>What a building in progress still takes, or null for every other one.</summary>
    private static Construction? WorkOn(Site town, BuildingDef building) => town.UnderWay.Find(work => work.Building == building.Id);

    /// <summary>All about a plot: first what stands there already, if a click is about something larger.</summary>
    private string DescribeAt(Site town, TownPlots plots, int plot)
    {
        BuildingDef building = plots.SpeaksOf(town, plot);
        return (plots.StandsBefore(town, plot) is { } stands ? $"{stands.Name} stands.\n" : string.Empty)
            + $"{building.Name}{(IsWaiting(town, building) ? "\n" : ": ")}{StateOf(town, building)}\n{Explain(town, building)}".TrimEnd();
    }

    /// <summary>All that a building does. For one that is under way, also what comes back without it.</summary>
    private string Explain(Site town, BuildingDef building) => BuildingText.Explain(Session.View, town, building)
        + (WorkOn(town, building) is { } work ? $"\nA click asks whether to call it off. {ConstructionText.Refund(Session.View, work)}" : string.Empty);

    /// <summary>
    /// A building in the list: what stands already is green, and what waits for another one is dark. What is being built says for
    /// how long. A click on what cannot begin yet makes it the goal of the player.
    /// </summary>
    /// <param name="plot">Where in the picture it stands or would stand.</param>
    private BuildingCard Offer(Site town, BuildingDef building, int plot, IReadOnlyList<BuildingDef> offers, int gold)
    {
        bool isBuilt = town.Buildings.Contains(building.Id);
        bool isOffered = offers.Contains(building);
        UnitDef? recruit = Session.View.UnlockedBy(town, building) is [var first, ..] ? first : null;
        Construction? work = WorkOn(town, building);
        bool isGoal = work is null && Session.View.State.Players[Session.HumanPlayer].Goal == new BuildingGoal(town.Id, building.Id);
        bool isForLater = !isBuilt && work is null && (!isOffered || building.Price > gold);
        Action? press = isBuilt ? null : work is not null ? () => CallOff(town, work) : isForLater ? () => Aim(town, building) : () => Build(town, building);
        string aim = !isForLater ? string.Empty : isGoal ? "\nThis is your goal. A click puts it away." : "\nA click makes it your goal.";
        BuildingCard button = new(
            new Choice(
                building.Name,
                press,
                Explain(town, building) + aim,
                recruit is null ? null : PersonOf(recruit, town.Owner, null, town.People?.Faith),
                isBuilt ? ChoiceState.Done : isOffered || work is not null ? ChoiceState.NotNow : ChoiceState.Locked,
                IsTooDear: isOffered && building.Price > gold,
                KeepsLook: work is not null || isForLater),
            StateOf(town, building),
            [.. isGoal ? ["Your goal"] : (string[])[], .. BuildingText.Of(Session.View, town, building)],
            BuildingText.SignOf(Session.View, town, building),
            () => press!());
        button.MouseEntered += () => _picture.PointAt((_chosen, plot));
        button.MouseExited += () => _picture.PointAt(null);
        return button;
    }

    private string StateOf(Site town, BuildingDef building) => Session.View.WhyNot(town, building) switch
    {
        [] or [{ Kind: LackKind.Damaged }] => ConstructionText.CostOf(building.Price, building.Turns),
        [{ Kind: LackKind.Stands }] => "built",
        [{ Kind: LackKind.UnderWay }] => ConstructionText.LeftOf(Session.View, town, building)!,
        _ => WayText.First(Session.View, town, building),
    };

    /// <summary>Whether something else has to stand first.</summary>
    private bool IsWaiting(Site town, BuildingDef building) => Session.View.WhyNot(town, building).Any(lack => lack.Kind == LackKind.Building);

    /// <summary>What one more click on the plot of a building does, or why the building has to wait although nothing else is missing.</summary>
    private static string NextFor(Site town, BuildingDef building, IReadOnlyList<BuildingDef> offers, int gold) =>
        WorkOn(town, building) is not null ? "Click again to call off" : !offers.Contains(building) ? string.Empty : building.Price > gold ? "Not enough gold" : "Click again to build";

    /// <summary>Lights up the button of what a click on the plot under the mouse is about, if its district is open.</summary>
    private void LightUp((int Lot, int Plot)? at)
    {
        BuildingDef? building = at is { } pointed && pointed.Lot == _chosen ? _all[_chosen].Plots.SpeaksOf(_town!, pointed.Plot) : null;
        foreach ((BuildingDef offered, BuildingCard card) in _offered)
        {
            card.IsLit = offered == building;
        }
    }

    /// <summary>Opens a district, by its id.</summary>
    public void Choose(string district)
    {
        // Whoever goes to a district wants to see it.
        _picker.Choose(null);
        _districts[_town!.Id] = district;
        Refresh();
    }

    /// <summary>Leads the player to a building of the town: opens its district, and marks it in the picture and in the list.</summary>
    public void PointAt(BuildingDef building)
    {
        Choose(building.District);
        if (_offered.Find(offer => offer.Building.Id == building.Id).Card is not { } card)
        {
            return;
        }

        TownPlots plots = _all[_chosen].Plots;
        int plot = plots.PlotOf(building.Id);
        if (plots.SpeaksOf(_town!, plot) == building)
        {
            _picture.Ask((_chosen, plot));
        }
        else
        {
            // The plate would already speak of the next step, and nobody has asked for that.
            _picture.Ask(null);
            _picture.PointAt((_chosen, plot));
        }

        card.Flash();

        // Where it is in the list is only known once all cards have their height.
        card.CreateTween().TweenCallback(Callable.From(() => _offers.GetParent<ScrollContainer>().EnsureControlVisible(card))).SetDelay(0.05);
    }

    /// <summary>The building that <see cref="PointAt"/> has led to, for as long as it catches the eye.</summary>
    internal BuildingCard? Marked => _offered.Find(offer => offer.Card.IsFlashing).Card;

    /// <summary>Where to click for the plot of a building, whatever its number is. Several steps of a branch have the same.</summary>
    /// <param name="building">Id of one that can stand in the town.</param>
    internal Vector2 PlotOnScreen(string building)
    {
        int lot = _all.FindIndex(district => district.Buildings.Exists(other => other.Id == building));
        return _picture.OpenSpotOf(lot, _all[lot].Plots.PlotOf(building)) ?? throw new InvalidOperationException($"Other buildings cover all of the plot of {building}.");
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
