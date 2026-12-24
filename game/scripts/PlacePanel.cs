using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Godot;

namespace Covenant.Game;

/// <summary>
/// What the player knows about a place: whose it is, what it pays, how many followers it has, who guards it, and in a few
/// words whatever else matters there now.
/// </summary>
internal sealed partial class PlacePanel : VBoxContainer
{
    /// <summary>As many guards as stand beside each other. Beside the bar of a long list there is room for one less.</summary>
    private const int InARow = 7;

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

    /// <summary>What it says about guards.</summary>
    public string Guards => _strength.TooltipText;

    /// <summary>One for each guard.</summary>
    public IEnumerable<SquadCard> Cards => _guards.GetChildren().OfType<SquadCard>().Where(card => card.IsVisibleInTree());

    /// <summary>What it explains about the place itself.</summary>
    public string Explanation => _name.TooltipText;

    /// <summary>Everything that it says in words.</summary>
    public string Words => _words.Text;

    /// <param name="attack">The strength of the army that would attack it. Null for a place of the player, or without an army.</param>
    /// <param name="expected">What the captains expect of that attack.</param>
    /// <param name="stateOf">What the card of a guard shows.</param>
    /// <param name="recruits">Whether anybody could be recruited here if there were followers for it.</param>
    /// <param name="isCrowded">Whether the text is as large as it gets. Below more than one row of guards there is little room left then.</param>
    public void Show(PlayerView campaign, Site site, string owner, int? attack, string expected, Func<Squad, SquadState> stateOf, bool recruits, bool isCrowded)
    {
        PlaceDef place = campaign.PlaceOf(site);
        bool isOurs = site.Owner == campaign.Viewer;
        bool isLair = place.Kind == PlaceKind.Lair;
        _name.Text = $"{site.Name}, {owner}";
        bool isTight = isCrowded && site.Guards.Count > InARow;
        string folk = ThemeText.At(campaign.Content, site);
        string[] explanation =
        [
            isLair || place.Healing == 0 ? string.Empty : $"Armies heal faster here and need {(FixedMath.Whole - campaign.Content.Rules.Garrisons.ArmyNeeds) / 100}% less.",
            isTight ? folk : string.Empty,
        ];
        _name.TooltipText = string.Join('\n', explanation.Where(part => part.Length > 0));
        Goods yields = campaign.YieldsOf(site);
        ShowPay(_gold, campaign.IncomeOf(site), "gold");
        ShowPay(_food, yields.Food, "food");
        ShowPay(_drink, yields.Drink, "drink");
        ShowPay(_armaments, yields.Armaments, "armaments");
        ShowPay(_crystal, yields.Crystal, "crystal");
        _fame.Visible = place.Fame > 0 && !isLair;
        _fame.Text = $"{place.Fame}";
        _fame.TooltipText = $"Brings {place.Fame} fame to its owner.";
        ShowGuards(campaign, site, attack, expected, stateOf);
        List<string> lines = folk.Length == 0 ? [] : [isTight ? ThemeText.At(campaign.Content, site, isShort: true) : folk];
        ShowFollowers(campaign, site, isOurs && place.IsSettled, recruits, lines);
        if (place.Kind == PlaceKind.Hamlet)
        {
            lines.Add(DescribeHamlet(campaign, site, isOurs));
        }

        AddNews(campaign, site, isOurs, lines);
        if (!isOurs)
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
            sign.TooltipText = $"Pays {amount} {name} per turn.";
        }
    }

    /// <summary>Where its goods go, and what is still missing there to make more of them. The raw goods have a name, but nobody has to count them.</summary>
    private static string DescribeHamlet(PlayerView campaign, Site site, bool isOurs)
    {
        PlaceDef place = campaign.PlaceOf(site);
        if (place.Raw is not { } raw)
        {
            return "What they make here needs no more work. It comes to its owner every turn.";
        }

        (string Name, int Amount, Func<BuildingDef, int> PerWorker)[] parts =
        [
            .. ((string, int, Func<BuildingDef, int>)[])
            [
                ("gold", raw.Income, building => building.IncomePerWorker),
                ("food", raw.Yields.Food, building => building.YieldsPerWorker.Food),
                ("drink", raw.Yields.Drink, building => building.YieldsPerWorker.Drink),
                ("armaments", raw.Yields.Armaments, building => building.YieldsPerWorker.Armaments),
                ("crystal", raw.Yields.Crystal, building => building.YieldsPerWorker.Crystal),
            ],
        ];
        parts = [.. parts.Where(part => part.Amount > 0)];
        if (!isOurs)
        {
            return $"This place yields {raw.Name}. A settlement of its owner makes up to {EffectText.Listed([.. parts.Select(part => $"{part.Amount} {part.Name}")])} of it per turn.";
        }

        if (campaign.MarketOf(site) is not { } market)
        {
            return $"This place yields {raw.Name}, but you have no village or town that could make anything of it.";
        }

        BuildingDef[] standing = [.. campaign.BuildingsAt(market)];
        string[] missing =
        [
            .. parts.Where(part => !Array.Exists(standing, building => part.PerWorker(building) > 0))
                .Select(part => (Part: part, Building: campaign.Content.Buildings.Values.Where(building => part.PerWorker(building) > 0).OrderBy(building => building.Tier).ThenBy(building => building.Id, StringComparer.Ordinal).FirstOrDefault()))
                .Where(gap => gap.Building is not null)
                .Select(gap => $"{gap.Building!.Name} for {gap.Part.Amount} {gap.Part.Name}" + (ConstructionText.LeftOf(campaign, market, gap.Building) is { } left ? $" ({left})" : string.Empty)),
        ];
        return $"{market.Name} gets its {raw.Name}." + (missing.Length == 0 ? string.Empty : $" Still to build there: {EffectText.Listed(missing)}.");
    }

    private void ShowGuards(PlayerView campaign, Site site, int? attack, string expected, Func<Squad, SquadState> stateOf)
    {
        bool isLair = campaign.PlaceOf(site).Kind == PlaceKind.Lair;
        int strength = campaign.StrengthOf(site.Guards);
        _strength.Visible = site.Guards.Count > 0 || !isLair;
        _strength.Text = site.Owner == campaign.Viewer && !isLair ? $"{site.Guards.Count} of {campaign.RoomAt(site)}" : $"strength {strength}";
        _strength.TooltipText = (site.Guards.Count == 0 ? "No guards" : $"Guards: {EffectText.Squads(campaign.Content, site.Guards.Select(squad => squad.Unit))}. Strength {strength}")
            + (isLair ? "." : site.Owner == Player.Nobody ? $". Whoever takes it has room for {EffectText.Rooms(campaign.RoomAt(site))} of guards." : $". Room for {EffectText.Rooms(campaign.RoomAt(site))}.")
            + HowTheyGrow(campaign, site) + $" {SlotText.About(campaign.PlaceOf(site).Slots)}"
            + (attack is not { } ours || campaign.DefendersAt(site.Position) is not { Count: > 0 } defenders ? string.Empty
                : $"\nYour strength {ours}, theirs {campaign.StrengthOf(defenders)}" + (defenders.Count > site.Guards.Count ? ", with the army there." : ".") + $"\n{expected.Replace("\n", ".\n", StringComparison.Ordinal)}.");
        while (_guards.GetChildCount() < site.Guards.Count)
        {
            _guards.AddChild(new SquadCard(isChoice: false, isLarge: false));
        }

        for (int number = 0; number < _guards.GetChildCount(); number++)
        {
            SquadCard card = _guards.GetChild<SquadCard>(number);
            card.Visible = number < site.Guards.Count;
            if (card.Visible)
            {
                Squad guard = site.Guards[number];
                UnitDef unit = campaign.Content.Units[guard.Unit];
                card.Show(stateOf(guard));
                card.TooltipText = EffectText.Describe(
                    campaign.Content, unit, guard.Level, default, owner: site.Owner == Player.Nobody ? null : campaign.State.Players[site.Owner].Faction, faith: guard.Faith);
            }
        }

        _guards.Columns = CardRows.AreLong(site.Guards.Count, InARow) ? InARow - 1 : InARow;
        CardRows.Fit(_guardList, site.Guards.Count, _guards.Columns, height: 54);
        _guardList.Visible = site.Guards.Count > 0;
    }

    /// <summary>How those who hold a place that belongs to nobody grow stronger. Empty for all others.</summary>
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
    private static void AddNews(PlayerView campaign, Site site, bool isOurs, List<string> lines)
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

        if (!isOurs && GuardText.Warning(campaign, site.Guards) is { Length: > 0 } warning)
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
                .OrderBy(district => district.Key, StringComparer.Ordinal).Select(district => $"{district.Count()} in the {district.Key}")) + ".");
        }

        if (site.UnderWay.Count > 0)
        {
            lines.Add($"Being built: {ConstructionText.Listed(campaign, site)}.");
        }

        if (isOurs && FollowerText.NewGuards(campaign, site) is { Length: > 0 } newGuards)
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
            lines.Add($"That is how it was on turn {campaign.SeenOn(site)}." + (haveGrown ? " By now its guards are probably stronger." : string.Empty));
        }
    }
}
