using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>
/// The industries of a town, each with a sign: what is made there, how many followers work there, and whether they go by
/// themselves. The player writes a number or changes it with the arrows, and every digit counts at once. So whatever they
/// press next, no number is lost or meant for another town.
/// </summary>
public sealed partial class WorkTable : GridContainer
{
    private const string ByThemselves = "By themselves";

    /// <summary>What is made there, how many work there, and whether they go by themselves.</summary>
    private const int ColumnsForEach = 4;

    private readonly List<Row> _rows = [];

    /// <summary>Takes the keys that mean something in the whole town away from a field.</summary>
    private readonly Action<LineEdit> _prepare;

    /// <summary>While the lines are filled nobody has decided anything.</summary>
    private bool _isFilling;

    public WorkTable(Action<LineEdit> prepare)
    {
        _prepare = prepare;
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        AddThemeConstantOverride("h_separation", 10);
        PutSideBySide(1);
    }

    /// <summary>Sends so many followers to work in a district, or lets them go by themselves without a number.</summary>
    public Action<string, int?> Assign { get; set; } = null!;

    /// <summary>The numbers of the player, in the order of the lines.</summary>
    public IEnumerable<SpinBox> Fields => _rows.Select(row => row.Count);

    /// <summary>Puts so many industries beside each other in every line.</summary>
    public void PutSideBySide(int industries) => Columns = industries * ColumnsForEach;

    /// <param name="followers">How many live in the town.</param>
    /// <param name="isByHand">Whether the player sends all followers, so that nobody goes anywhere by themselves.</param>
    public void Fill(GameContent content, IReadOnlyList<Industry> industries, int followers, bool isByHand)
    {
        Industry[] lines = [.. industries.OrderBy(industry => content.Districts[industry.District].Name, StringComparer.Ordinal)];
        if (!lines.Select(industry => industry.District).SequenceEqual(_rows.Select(row => row.District)))
        {
            Rebuild(lines);
        }

        _isFilling = true;
        foreach ((Row row, Industry industry) in _rows.Zip(lines))
        {
            row.Wanted = industry.Wanted;
            string made = EffectText.Amounts(industry.Workers * industry.Income, industry.Yields.Each(amount => industry.Workers * amount));
            string each = EffectText.Amounts(industry.Income, industry.Yields);
            row.About.Text = $"{content.Districts[industry.District].Name}\n{(industry.Workers == 0 ? "nothing yet" : made)}{(industry.Wanted > industry.Workers ? $", you want {industry.Wanted} here" : string.Empty)}";
            row.About.TooltipText = $"Every follower who works here makes {each} each turn. There is room for {industry.Places}.";

            // Whom the player has sent to work elsewhere in the town cannot work here too.
            int elsewhere = lines.Where(other => other != industry && other.Wanted is not null).Sum(other => other.Workers);
            row.Count.MaxValue = Math.Clamp(followers - elsewhere, 0, industry.Places);
            row.Count.Suffix = $"of {industry.Places}";
            row.Count.Value = industry.Workers;
            row.Free.SetPressedNoSignal(industry.Wanted is null && !isByHand);
            row.Free.Disabled = isByHand;
            row.Free.TooltipText = isByHand ? "You send all followers yourself.\nThe button under Guards lets all of them go by themselves again."
                : industry.Wanted is null
                ? "Followers go to work here by themselves:\nfirst where something is short, then where they bring the most gold."
                : "You have decided how many work here.\nPress this to let them go to work by themselves again.";
        }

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
            Label about = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Stop };
            SpinBox count = Widgets.NumberField(0, 0, 1);
            count.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            count.UpdateOnTextChanged = true;
            count.ValueChanged += number => Decide(district, (int)number);
            LineEdit field = count.GetLineEdit();
            _prepare(field);
            Button free = Widgets.Toggle(ByThemselves, Nothing);
            free.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            free.Toggled += isFree => Decide(district, isFree ? null : (int)count.Value);
            AddChild(new Sign(SignOf(lines.Single(industry => industry.District == district))));
            AddChild(about);
            AddChild(count);
            AddChild(free);
            Row row = new(district, about, count, free);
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

    private sealed record Row(string District, Label About, SpinBox Count, Button Free)
    {
        /// <summary>What the player has decided, which may be more than there are followers for.</summary>
        public int? Wanted { get; set; }
    }
}
