using Covenant.Content;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Godot;

namespace Covenant.Game;

/// <summary>
/// What the player knows about a place: whose it is, what it pays, how many followers it has, who defends it, and in a few
/// words whatever else matters there now.
/// </summary>
internal sealed partial class PlacePanel : VBoxContainer
{
    private readonly Label _name = Widgets.Heading(24);
    private readonly HFlowContainer _signs = new();
    private readonly SignLabel _gold = new(SignShape.Gold);
    private readonly SignLabel _food = new(SignShape.Food);
    private readonly SignLabel _drink = new(SignShape.Drink);
    private readonly SignLabel _armaments = new(SignShape.Armaments);
    private readonly SignLabel _crystal = new(SignShape.Crystal);
    private readonly SignLabel _fame = new(SignShape.Fame);
    private readonly SignLabel _followers = new(SignShape.Followers);
    private readonly SignLabel _strength = new(SignShape.Guards);
    private readonly GridContainer _guards = new();
    private readonly ScrollContainer _guardList;
    private readonly Label _words = new() { AutowrapMode = TextServer.AutowrapMode.WordSmart };
    private List<Squad> _there = [];
    private bool _hasDefenders;
    private bool _isShort;

    public PlacePanel()
    {
        CustomMinimumSize = new Vector2(300, 0);
        _name.MouseFilter = MouseFilterEnum.Stop;
        _name.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _signs.AddThemeConstantOverride("h_separation", 14);
        _guardList = CardRows.Of(_guards);
        _guards.AddThemeConstantOverride("h_separation", 3);
        foreach (SignLabel sign in (SignLabel[])[_gold, _food, _drink, _armaments, _crystal, _fame, _followers, _strength])
        {
            _signs.AddChild(sign);
        }

        foreach (Control part in (Control[])[_name, _signs, _guardList, _words])
        {
            AddChild(part);
        }
    }

    /// <summary>The player wants to know all about somebody who defends the place.</summary>
    public required Action<Squad> Look { get; init; }

    /// <summary>
    /// Whether it makes room for the open list above it, where large text leaves little: the cards of the defenders go for that long.
    /// How many there are still stands above them.
    /// </summary>
    public bool IsShort
    {
        get => _isShort;
        set
        {
            if (value == _isShort)
            {
                return;
            }

            _isShort = value;
            _guardList.Visible = _hasDefenders && !value;
        }
    }

    /// <summary>How much lower it is because it makes room.</summary>
    public float RoomMade => _isShort && _hasDefenders ? _guardList.CustomMinimumSize.Y + GetThemeConstant("separation") : 0;

    /// <summary>What it says at once about those who defend the place, and what it explains about them.</summary>
    public string Defence => _strength.Text;

    public string Guards => _strength.TooltipText;

    /// <summary>One for each squad that defends the place: first the guards, and then its people.</summary>
    public IEnumerable<SquadCard> Cards => _guards.GetChildren().OfType<SquadCard>().Where(card => card.IsVisibleInTree());

    /// <summary>What it explains about the place itself.</summary>
    public string Explanation => _name.TooltipText;

    /// <summary>Everything that it says in words.</summary>
    public string Words => _words.Text;

    /// <summary>The gold that the place brings, as the panel shows it.</summary>
    public string GoldSign => _gold.Text;

    /// <param name="attack">The strength of the army that would attack it. Null for a place of the player, or without an army.</param>
    /// <param name="expected">What the captains expect of that attack.</param>
    /// <param name="stateOf">What the card of a guard shows.</param>
    /// <param name="recruits">Whether anybody could be recruited here if there were followers for it.</param>
    /// <param name="hasDeeds">Whether a rogue can steal or damage something there, or has done it in that realm. It takes a button below the panel, or a line.</param>
    /// <param name="warning">Of whom the spies there warn. Empty if there is nobody.</param>
    /// <param name="isCrowded">Whether the text is so large that a longer panel would leave no room for what is above it.</param>
    public void Show(PlayerView campaign, Site site, string owner, int? attack, string expected, Func<Squad, SquadState> stateOf, bool recruits, bool hasDeeds, string warning, bool isCrowded)
    {
        PlaceDef place = campaign.PlaceOf(site);
        bool isOurs = site.Owner == campaign.Viewer;
        bool isLair = place.Kind == PlaceKind.Lair;
        _name.Text = $"{site.Name}, {owner}";
        string folk = ThemeText.At(campaign.Content, site);
        bool isTight = isCrowded && site.Defenders().Count > 0;
        string[] explanation =
        [
            isLair || place.Healing == 0 ? string.Empty : $"Armies heal faster here and need {(FixedMath.Whole - campaign.Content.Rules.Garrisons.ArmyNeeds) / 100}% less.",
            place.BringsBack ? FallenText.OfPlace : string.Empty,
            isTight ? folk : string.Empty,
            isCrowded ? CastleText.About(campaign, site) : string.Empty,
            isCrowded ? CastleText.Rewards(campaign, site) : string.Empty,
        ];
        _name.TooltipText = string.Join('\n', explanation.Where(part => part.Length > 0));

        // A hamlet of somebody else says what it would bring the player. That depends on their own settlements.
        bool wouldPay = place.Kind == PlaceKind.Hamlet && !isOurs;
        (int income, Goods yields) = wouldPay ? HamletText.Brings(campaign, site) : (campaign.IncomeOf(site), campaign.YieldsOf(site));
        ShowPay(_gold, income, "gold");
        ShowPay(_food, yields.Food, "food");
        ShowPay(_drink, yields.Drink, "drink");
        ShowPay(_armaments, yields.Armaments, "armaments");
        ShowPay(_crystal, yields.Crystal, "crystal");
        _fame.Visible = place.Fame > 0 && !isLair;
        _fame.Text = $"{place.Fame}";
        _fame.TooltipText = $"Brings {place.Fame} fame to its owner.";
        ShowGuards(campaign, site, attack, expected, stateOf, isCrowded);
        List<string> lines = [.. ((string[])[warning, isTight ? string.Empty : folk]).Where(line => line.Length > 0)];
        ShowFollowers(campaign, site, isOurs && place.IsSettled, recruits, lines);
        if (place.Kind == PlaceKind.Hamlet)
        {
            lines.Add(HamletText.Describe(campaign, site));
        }

        if (CastleText.About(campaign, site, isCrowded) is { Length: > 0 } lord)
        {
            lines.Add(lord);
        }

        if (CastleText.Rewards(campaign, site, isCrowded) is { Length: > 0 } rewards)
        {
            lines.Add(rewards);
        }

        if (CastleText.Siege(campaign, site) is { Length: > 0 } siege)
        {
            lines.Add(siege);
        }

        if (CastleText.Riders(campaign, site) is { Length: > 0 } riders)
        {
            lines.Add(riders);
        }

        AddNews(campaign, site, isOurs, isCrowded, lines);

        // The explanation of the strength says it as well.
        if (!isOurs && !(isCrowded && hasDeeds) && !campaign.IsAtPeace(site))
        {
            lines.Add(SlotText.About(place.Slots));
        }

        _words.Text = string.Join('\n', lines);
        _words.Visible = lines.Count > 0;
        _signs.Visible = _signs.GetChildren().OfType<Control>().Any(sign => sign.Visible);

        void ShowPay(SignLabel sign, int amount, string name)
        {
            sign.Visible = amount != 0 && !isLair;
            sign.Text = $"{amount:+0;-0}";
            sign.TooltipText = $"{(wouldPay ? "Would pay you" : "Pays")} {amount} {name} per turn.";
        }
    }

    private void ShowGuards(PlayerView campaign, Site site, int? attack, string expected, Func<Squad, SquadState> stateOf, bool isCrowded)
    {
        bool isLair = campaign.PlaceOf(site).Kind == PlaceKind.Lair;
        List<Squad> there = site.Defenders();
        _strength.Visible = there.Count > 0 || !isLair;
        _strength.Text = HomeText.Short(campaign, site, isCrowded);
        _strength.TooltipText = HomeText.Explain(campaign, site) + HowTheyGrow(campaign, site) + $" {SlotText.About(campaign.PlaceOf(site).Slots)}"
            + (isCrowded && site.Owner == campaign.Viewer && FollowerText.NewGuards(campaign, site) is { Length: > 0 } newGuards ? $"\n{newGuards}" : string.Empty)
            + (attack is not { } ours || campaign.DefendersAt(site.Position) is not { Count: > 0 } defenders ? string.Empty
                : $"\nYour strength {ours}, theirs {campaign.StrengthOf(defenders)}" + (defenders.Count > there.Count ? ", with the army there." : ".") + $"\n{expected.Replace("\n", ".\n", StringComparison.Ordinal)}.");
        _there = there;
        while (_guards.GetChildCount() < there.Count)
        {
            AddCard();
        }

        for (int number = 0; number < _guards.GetChildCount(); number++)
        {
            SquadCard card = _guards.GetChild<SquadCard>(number);
            card.Visible = number < there.Count;
            if (card.Visible)
            {
                Squad guard = _there[number];
                UnitDef unit = campaign.Content.Units[guard.Unit];
                card.Show(stateOf(guard));
                card.TooltipText = (number < site.Guards.Count ? string.Empty : number < site.Guards.Count + site.Home.Count ? "Home defence\n" : "Rides out to protect the land\n") + EffectText.Describe(
                    campaign.Content, unit, guard.Level, default, owner: site.Owner == Player.Nobody ? null : campaign.State.Players[site.Owner].Faction, faith: guard.Faith,
                    title: campaign.TitleOf(guard, site.Owner, site));
            }
        }

        // Beside the bar of a long list there is room for one card less. With large text a second row of cards would push what there is to do off the screen.
        const int InARow = 7;
        int inSight = isCrowded ? 1 : CardRows.InSight;
        _guards.Columns = CardRows.AreLong(there.Count, InARow, inSight) ? InARow - 1 : InARow;
        CardRows.Fit(_guardList, there.Count, _guards.Columns, height: 54, inSight);
        _hasDefenders = there.Count > 0;
        _guardList.Visible = _hasDefenders && !_isShort;
    }

    /// <summary>How those who hold a place that belongs to nobody grow stronger. Empty for all others.</summary>
    private void AddCard()
    {
        int number = _guards.GetChildCount();
        SquadCard card = new(isChoice: false, isLarge: false);
        card.GuiInput += input =>
        {
            if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left, DoubleClick: true })
            {
                card.AcceptEvent();
                Look(_there[number]);
            }
        };
        _guards.AddChild(card);
    }

    private static string HowTheyGrow(PlayerView campaign, Site site) => !CampaignView.AreGrowing(site) ? string.Empty
        : $" Every {campaign.Content.Rules.Wild.TurnsPerLevel} turns each squad here gains a level{(campaign.AreJoinedByOthers(site) ? ", and another one joins them" : string.Empty)}.";

    private void ShowFollowers(PlayerView campaign, Site site, bool isShown, bool recruits, List<string> lines)
    {
        _followers.Visible = isShown;
        if (!isShown)
        {
            return;
        }

        int arriving = campaign.ArrivingAt(site);
        string sent = site.Settled > 0 ? $", {site.Settled} of them sent here by you" : string.Empty;
        string coming = arriving > 0 ? $", and {arriving} on their way here" : string.Empty;
        _followers.Text = arriving > 0 ? $"{site.Followers} (+{arriving})" : $"{site.Followers}";
        int working = site.Followers - campaign.IdleAt(site);
        _followers.TooltipText = working > 0 ? $"Followers: {site.Followers}{sent}{coming}. {working} of them work." : $"Followers with nothing to do: {site.Followers}{sent}{coming}.";
        if (site.Followers == 0 && recruits)
        {
            lines.Add($"No followers{coming}. Every recruit needs one, except magical creatures.");
        }
    }

    /// <summary>What is not always so. In few words, because large text leaves little room.</summary>
    private static void AddNews(PlayerView campaign, Site site, bool isOurs, bool isCrowded, List<string> lines)
    {
        GameContent content = campaign.Content;
        if (site.Guards.Count == 0 && campaign.PlaceOf(site).Kind == PlaceKind.Lair)
        {
            lines.Add("Empty. Some day creatures move in, unless an army is here.");
        }

        // Out of sight, the last line says it.
        bool isOld = !isOurs && !campaign.IsInSight(site.Position);
        bool haveGrown = isOld && campaign.HaveGrownSince(site, campaign.SeenOn(site));
        if (CampaignView.AreGrowing(site) && !haveGrown)
        {
            lines.Add("Its guards grow stronger with time.");
        }

        lines.AddRange(DeedText.AboutPlace(campaign, site, isOld));

        if (!isOurs && !campaign.IsAtPeace(site) && GuardText.Warning(campaign, site.Defenders(), site.Owner, site) is { Length: > 0 } warning)
        {
            lines.Add(warning);
        }

        if (site.People is { } people && !people.IsSamePeopleAs(campaign.State.Players[campaign.Viewer].Faction))
        {
            string? why = FollowerText.WhyNobodyJoins(content, people, campaign.State.Players[campaign.Viewer].Faction, wouldBe: !isOurs);
            lines.Add(why is null ? EffectText.Describe(content, people, campaign.AttitudeAt(site, campaign.Viewer)) : isOurs ? $"{why} {FollowerText.StillGoodFor}" : why);
        }

        // A captured town keeps buildings that its new owner could not build, and they cost as much as before.
        BuildingDef[] untold = [.. isOurs ? campaign.BuildingsAt(site).Except(campaign.BuildingsFor(site)) : campaign.BuildingsAt(site)];
        if (untold.Length > 0)
        {
            lines.Add((isOurs ? "Also built: " : "Built: ") + string.Join(", ", untold.GroupBy(building => content.Districts[building.District].Name)
                .OrderBy(district => district.Key, NameOrder.Instance).Select(district => $"{district.Count()} in the {district.Key}")) + ".");
        }

        if (site.UnderWay.Count > 0)
        {
            lines.Add($"Being built: {ConstructionText.Listed(campaign, site)}.");
        }

        // With large text the explanation of the guards says it.
        if (isOurs && !isCrowded && FollowerText.NewGuards(campaign, site) is { Length: > 0 } newGuards)
        {
            lines.Add(newGuards);
        }

        // Also one that was bought here, and waits for a champion of the player.
        string[] waiting = [.. campaign.State.Artifacts.Where(artifact => artifact.Site == site.Id).Select(artifact => content.Artifacts[artifact.Id].Name)];
        if (waiting.Length > 0)
        {
            lines.Add($"An artifact lies here for a champion to take: {string.Join(", ", waiting)}.");
        }
        else if (campaign.CanHoldArtifact(site) && site.Guards.Count > 0)
        {
            lines.Add("Places as dangerous as this one can hold an artifact.");
        }

        // The Travellers button tells the rest.
        if (isOurs && EffectText.Visitors(campaign.TravellersAt(site)) is { Length: > 0 } visitors)
        {
            lines.Add(visitors);
        }

        if (isOld)
        {
            string army = GuardText.ArmySeenAt(campaign, site.Position);
            lines.Add($"That is how it was on turn {campaign.SeenOn(site)}{(army.Length > 0 ? $", with an army of {army}" : string.Empty)}." + (haveGrown ? $" By now its {(site.Guards.Count > 0 ? "guards" : "defenders")} are probably stronger." : string.Empty));
        }
    }
}
