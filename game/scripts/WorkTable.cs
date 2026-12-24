using Covenant.Content;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>
/// The industries of a town, a card for each: what is made there, how many followers work there, and whether they go by
/// themselves. The player writes a number or changes it with the arrows, and every digit counts at once. So whatever they
/// press next, no number is lost or meant for another town.
/// </summary>
public sealed partial class WorkTable : GridContainer
{
    private const string ByThemselves = "By themselves";

    /// <summary>Enough for most industries. With longer words all cards get more room for them, so that the bars begin at the same place.</summary>
    private const int LeastWords = 130;

    /// <summary>With more than this, a card would be wider than the strip is with the largest text.</summary>
    private const int MostWords = 190;
    private static readonly StyleBoxFlat CardGround = Ground();

    private readonly List<Row> _rows = [];

    /// <summary>Takes the keys that mean something in the whole town away from a field.</summary>
    private readonly Action<LineEdit> _prepare;

    /// <summary>While the lines are filled nobody has decided anything.</summary>
    private bool _isFilling;

    public WorkTable(Action<LineEdit> prepare)
    {
        _prepare = prepare;
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
    }

    /// <summary>Sends so many followers to work in a district, or lets them go by themselves without a number.</summary>
    public Action<string, int?> Assign { get; set; } = null!;

    /// <summary>How wide the widest card has to be at least.</summary>
    public float LeastWidth => GetChildren().OfType<Control>().Select(card => card.GetCombinedMinimumSize().X).DefaultIfEmpty().Max();

    /// <summary>The numbers of the player, in the order of the lines.</summary>
    public IEnumerable<SpinBox> Fields => _rows.Select(row => row.Count);

    /// <param name="followers">How many live in the town.</param>
    /// <param name="isByHand">Whether the player sends all followers, so that nobody goes anywhere by themselves.</param>
    public void Fill(GameContent content, IReadOnlyList<Industry> industries, int followers, bool isByHand)
    {
        Industry[] lines = [.. industries.OrderBy(industry => content.Districts[industry.District].Name, NameOrder.Instance)];
        if (!lines.Select(industry => industry.District).SequenceEqual(_rows.Select(row => row.District)))
        {
            Rebuild(lines);
        }

        _isFilling = true;
        float words = LeastWords;
        foreach ((Row row, Industry industry) in _rows.Zip(lines))
        {
            row.Wanted = industry.Wanted;
            string made = EffectText.Amounts(industry.Workers * industry.Income, industry.Yields.Each(amount => industry.Workers * amount));
            string each = EffectText.Amounts(industry.Income, industry.Yields);
            int missing = Math.Min(industry.Wanted ?? 0, industry.Places) - industry.Workers;
            bool isShort = missing > 0;

            // How many workers are missing never stands right behind an amount of goods, or it would be read as one.
            string name = content.Districts[industry.District].Name;
            row.About.Text = !isShort ? $"{name}\n{(industry.Workers == 0 ? "nothing yet" : made)}"
                : $"{name}{(industry.Workers == 0 ? string.Empty : $": {made}")}\n{(missing == 1 ? "1 worker" : $"{missing} workers")} missing";
            row.About.TooltipText = $"Everyone who works here makes {each} per turn.\nThere is room for {industry.Places} workers."
                + (isShort ? $"\nYou want {industry.Wanted} here, but you have too few followers." : string.Empty);
            words = Math.Max(words, row.About.GetThemeFont("font").GetMultilineStringSize(row.About.Text, fontSize: row.About.GetThemeFontSize("font_size")).X);

            // Whom the player has sent to work elsewhere in the town cannot work here too.
            int elsewhere = lines.Where(other => other != industry && other.Wanted is not null).Sum(other => other.Workers);
            row.Count.MaxValue = Math.Clamp(followers - elsewhere, 0, industry.Places);
            row.Count.Suffix = $"of {industry.Places}";
            row.Count.Value = industry.Workers;
            row.Places.Show(industry.Workers, industry.Places);
            row.Free.SetPressedNoSignal(industry.Wanted is null && !isByHand);
            row.Free.Disabled = isByHand;
            row.Free.TooltipText = isByHand ? "Followers wait until you send them.\nThe switch for that is under Guards."
                : industry.Wanted is null
                ? "Followers decide how many of them work here.\nThey go first where something is short,\nthen where they bring the most gold."
                : "You have decided how many work here.\nPress this to let them decide again.";
        }

        _rows.ForEach(row => row.About.CustomMinimumSize = new Vector2(Math.Min(MathF.Ceiling(words), MostWords), 0));
        _isFilling = false;
    }

    private void Rebuild(Industry[] lines)
    {
        foreach (Node child in GetChildren())
        {
            RemoveChild(child);
            child.QueueFree();
        }

        _rows.Clear();
        foreach (string district in lines.Select(industry => industry.District))
        {
            Label about = new() { TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, MouseFilter = MouseFilterEnum.Stop };
            PlacesBar places = new();
            SpinBox count = Widgets.NumberField(0, 0, 1);
            count.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            count.UpdateOnTextChanged = true;
            count.ValueChanged += number => Decide(district, (int)number);
            LineEdit field = count.GetLineEdit();
            _prepare(field);
            Button free = Widgets.Toggle(ByThemselves, Nothing);
            free.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            free.Toggled += isFree => Decide(district, isFree ? null : (int)count.Value);
            HBoxContainer line = new();
            line.AddThemeConstantOverride("separation", 8);
            foreach (Control part in (Control[])[new Sign(SignOf(lines.Single(industry => industry.District == district))), about, places, count, free])
            {
                line.AddChild(part);
            }

            PanelContainer card = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            card.AddThemeStyleboxOverride("panel", CardGround);
            card.AddChild(line);
            AddChild(card);
            Row row = new(district, about, places, count, free);
            _rows.Add(row);

            // Enter keeps the number that is there already, so that it no longer changes by itself.
            field.TextSubmitted += _ =>
            {
                if (row.Wanted != (int)count.Value)
                {
                    Decide(district, (int)count.Value);
                }
            };
        }
    }

    private void Decide(string district, int? workers)
    {
        if (!_isFilling)
        {
            Assign(district, workers);
        }
    }

    /// <summary>What an industry makes most of.</summary>
    private static SignShape SignOf(Industry industry)
    {
        (SignShape Shape, int Amount)[] made =
        [
            (SignShape.Gold, industry.Income), (SignShape.Food, industry.Yields.Food), (SignShape.Drink, industry.Yields.Drink),
            (SignShape.Armaments, industry.Yields.Armaments), (SignShape.Crystal, industry.Yields.Crystal),
        ];
        return made.MaxBy(entry => entry.Amount).Shape;
    }

    private static void Nothing()
    {
    }

    private static StyleBoxFlat Ground()
    {
        StyleBoxFlat ground = new() { BgColor = new Color("23262e"), BorderColor = new Color("4a443a") };
        ground.SetBorderWidthAll(1);
        ground.SetCornerRadiusAll(3);
        ground.ContentMarginLeft = ground.ContentMarginRight = 8;
        ground.ContentMarginTop = ground.ContentMarginBottom = 2;
        return ground;
    }

    /// <summary>
    /// A mark for every place in an industry, bright where a follower works. It takes what the numbers leave over, and shows
    /// nothing where that is too little to tell the marks apart.
    /// </summary>
    private sealed partial class PlacesBar : Control
    {
        private static readonly Color Empty = new("3b404d");

        private int _workers;
        private int _places;

        public PlacesBar()
        {
            MouseFilter = MouseFilterEnum.Ignore;
            SizeFlagsHorizontal = SizeFlags.ExpandFill;
            SizeFlagsVertical = SizeFlags.ShrinkCenter;
            CustomMinimumSize = new Vector2(0, 14);
        }

        public void Show(int workers, int places)
        {
            (_workers, _places) = (workers, places);
            QueueRedraw();
        }

        public override void _Draw()
        {
            const float Widest = 10;
            const float Narrowest = 1.6f;
            float each = Math.Min(Widest, Size.X / Math.Max(1, _places));
            if (each < Narrowest)
            {
                return;
            }

            for (int place = 0; place < _places; place++)
            {
                DrawRect(new Rect2(place * each, 0, each - (each < 5 ? 1 : 2), Size.Y), place < _workers ? Widgets.Gilt : Empty);
            }
        }
    }

    private sealed record Row(string District, Label About, PlacesBar Places, SpinBox Count, Button Free)
    {
        /// <summary>What the player has decided, which may be more than there are followers for.</summary>
        public int? Wanted { get; set; }
    }
}
