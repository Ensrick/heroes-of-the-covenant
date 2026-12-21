using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>
/// The inside of a town. Every district has a lot with a house for each building that can stand there: filled once it is
/// built, framed while it can be bought, and dark while it waits for what it extends. Until each town has a picture of its
/// own, this stands in for it. The panel at the side buys what the chosen district offers.
/// </summary>
public partial class TownScreen : Control
{
    private const int HouseSize = 14;
    private const int SideWidth = 250;
    private const int LotWidth = 170;
    private static readonly Color Built = new("d9b46a");
    private static readonly Color Framed = new("8fa3c2");
    private static readonly Color Waiting = new("2c3340");

    private readonly GridContainer _lots = new();
    private readonly Label _name = new();
    private readonly Label _about = new() { AutowrapMode = TextServer.AutowrapMode.WordSmart };
    private readonly Label _districtName = new();
    private readonly VBoxContainer _offers = new();
    private Button _recruit = null!;
    private Button _travellers = null!;
    private Site? _town;
    private string? _district;

    public GameSession Session { get; set; } = null!;

    /// <summary>The part of the screen that the town may cover.</summary>
    public Func<Rect2> FreeArea { get; set; } = null!;

    /// <summary>What a building would add, and what it would cost every turn, one line each.</summary>
    public Func<Site, BuildingDef, string> EffectsOf { get; set; } = null!;

    public Action<Site, BuildingDef> Build { get; set; } = null!;

    public Action Recruit { get; set; } = null!;

    /// <summary>Sends followers of the town elsewhere, or lets a guard join the army.</summary>
    public Action Followers { get; set; } = null!;

    /// <summary>Hires mercenaries who stay in the town, or buys from a merchant there.</summary>
    public Action Travellers { get; set; } = null!;

    public Action NextTown { get; set; } = null!;

    public Action Leave { get; set; } = null!;

    /// <summary>The town on show, or nobody while the screen is hidden.</summary>
    public Site? Town => Visible ? _town : null;

    public override void _Ready()
    {
        HBoxContainer row = new();
        AddChild(row);
        row.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        VBoxContainer town = new();
        town.AddChild(new Label
        {
            Text = "What helps your whole realm counts once, however many towns have it. Numbers in brackets are gold per turn.",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        });
        town.AddChild(_lots);
        ScrollContainer lots = Widgets.Scroll(town);
        lots.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _lots.AddThemeConstantOverride("h_separation", 8);
        _lots.AddThemeConstantOverride("v_separation", 8);
        PanelContainer ground = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        StyleBoxFlat earth = new() { BgColor = new Color("4a5a3a") };
        earth.SetContentMarginAll(12);
        ground.AddThemeStyleboxOverride("panel", earth);
        ground.AddChild(lots);
        row.AddChild(ground);

        PanelContainer side = Widgets.Panel();
        side.CustomMinimumSize = new Vector2(SideWidth, 0);
        VBoxContainer column = new();
        _name.AddThemeFontSizeOverride("font_size", 22);
        column.AddChild(_name);
        column.AddChild(_about);
        column.AddChild(new HSeparator());
        column.AddChild(_districtName);
        ScrollContainer offers = Widgets.Scroll(_offers);
        offers.SizeFlagsVertical = SizeFlags.ExpandFill;
        column.AddChild(offers);
        _recruit = Widgets.Button("Recruit", () => Recruit());
        _travellers = Widgets.Button("Travellers", () => Travellers());

        // With large text the buttons go below each other rather than widen the panel.
        HFlowContainer people = new();
        foreach (Button button in (Button[])[_recruit, Widgets.Button("Followers", () => Followers()), _travellers])
        {
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            people.AddChild(button);
        }

        column.AddChild(people);
        HBoxContainer buttons = new();
        foreach (Button button in (Button[])[Widgets.Button("Next town (P)", () => NextTown()), Widgets.Button("Leave (Esc)", () => Leave())])
        {
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            buttons.AddChild(button);
        }

        column.AddChild(buttons);

        side.AddChild(column);
        row.AddChild(side);
    }

    public override void _Process(double delta)
    {
        Rect2 area = FreeArea();
        (Position, Size) = (area.Position, area.Size);
        // The margins of the ground and room for its scroll bar come off, and there is a gap between two lots.
        _lots.Columns = Math.Max(1, (int)((area.Size.X - SideWidth - 24 - 16 + 8) / (LotWidth + 8)));
    }

    /// <summary>Opens the screen on a town of the player, with the district that was chosen last if it has one.</summary>
    public void Show(Site town)
    {
        _town = town;
        Show();
        Refresh();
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
        _recruit.Visible = campaign.RecruitsAt(town).Count > 0 && place.Recruits > 0;
        _recruit.Disabled = campaign.RecruitsLeftAt(town) == 0;
        IReadOnlyList<Traveller> travellers = campaign.TravellersAt(town);
        _travellers.Visible = travellers.Count > 0;
        int arriving = campaign.ArrivingAt(town);
        _about.Text = $"You have {EffectText.Gold(gold)} gold. "
            + (town.Followers > 0 || !_recruit.Visible ? $"Followers here: {town.Followers}{(town.Settled > 0 ? $", {town.Settled} of them sent here by you" : string.Empty)}. "
                : "No followers are here, so only magical creatures can join. ")
            + (town.HasBuilt ? "The town can build again next turn." : "The town can build one thing this turn, and it stands at once.")
            + string.Concat(EffectText.Travellers(Session.Content, travellers).Select(sentence => $" {sentence}"));
        _about.TooltipText = $"Room for buildings up to tier {place.Ceiling} of {BuildingDef.HighestTier}.\n"
            + "Every squad and hero recruited here takes one follower, except magical creatures.\n"
            + (campaign.State.Players[Session.HumanPlayer].DirectsFollowers ? "You send all followers yourself, with the Followers button."
                : "Followers who have nothing to do at the end of your turn stand guard, except those whom you have sent here.")
            + $" Guards here: {town.Guards.Count} squads, room for {campaign.RoomAt(town)}."
            + (arriving > 0 ? $"\n{arriving} more followers are on their way here." : string.Empty);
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
    }

    private PanelContainer Lot(Site town, DistrictDef district, List<BuildingDef> buildings, IReadOnlyList<BuildingDef> offers)
    {
        VBoxContainer lot = new();
        Button name = Widgets.Toggle($"{district.Name}\n{buildings.Count(building => town.Buildings.Contains(building.Id))} of {buildings.Count} built", () => Choose(district.Id));
        name.ButtonPressed = district.Id == _district;
        lot.AddChild(name);
        HFlowContainer houses = new();
        houses.AddThemeConstantOverride("h_separation", 4);
        houses.AddThemeConstantOverride("v_separation", 4);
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
        PanelContainer framed = Widgets.Panel();
        framed.CustomMinimumSize = new Vector2(LotWidth, 0);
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

    private static void Clear(Node parent)
    {
        foreach (Node child in parent.GetChildren())
        {
            parent.RemoveChild(child);
            child.QueueFree();
        }
    }
}
