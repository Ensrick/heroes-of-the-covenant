using Covenant.Content;
using Covenant.Core.Balance;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>Squads that the maker of a map can exchange, train, add and take away.</summary>
internal sealed partial class SquadList : VBoxContainer
{
    private readonly GameContent _content;

    /// <summary>Everyone there is, by name.</summary>
    private readonly UnitDef[] _units;
    private readonly List<(OptionButton Unit, SpinBox Level)> _rows = [];
    private readonly VBoxContainer _list = new();
    private readonly Button _add;
    private readonly Label _strength = new();

    public SquadList(GameContent content, IReadOnlyList<SquadSpec> squads)
    {
        _content = content;
        _units = Everyone(content);
        _add = Widgets.Button("Add a squad", () => Add(Squads is [.., SquadSpec last] ? last : new SquadSpec(content.Rules.StartingArmy[^1].Unit)));
        AddChild(_list);
        AddChild(_add);
        AddChild(_strength);
        foreach (SquadSpec squad in squads)
        {
            Add(squad);
        }

        Refresh();
    }

    /// <summary>In the order of the lists here. Two units can have the same name, and the id decides then.</summary>
    internal static UnitDef[] Everyone(GameContent content) => [.. content.Units.Values.OrderBy(unit => unit.Name, StringComparer.Ordinal).ThenBy(unit => unit.Id, StringComparer.Ordinal)];

    public IReadOnlyList<SquadSpec> Squads => [.. _rows.Select(row => new SquadSpec(_units[row.Unit.Selected].Id, Widgets.NumberIn(row.Level)))];

    private void Add(SquadSpec squad)
    {
        OptionButton unit = Widgets.Choice(_units.Select(other => other.Name), Array.FindIndex(_units, other => other.Id == squad.Unit));
        SpinBox level = Widgets.NumberField(squad.Level, 1, Combat.MaximumLevel);
        level.TooltipText = "Level";
        (OptionButton, SpinBox) row = (unit, level);
        unit.ItemSelected += _ => Refresh();
        level.ValueChanged += _ => Refresh();

        HBoxContainer line = new();
        line.AddChild(unit);
        line.AddChild(level);
        line.AddChild(Widgets.Button("Remove", () =>
        {
            _rows.Remove(row);
            line.QueueFree();
            Refresh();
        }));
        _list.AddChild(line);
        _rows.Add(row);
        Refresh();
    }

    private void Refresh()
    {
        _add.Disabled = _rows.Count >= MapFile.MostSquads;
        int strength = _rows.Sum(row => RestedStrengthOf(_units[row.Unit.Selected], (int)row.Level.Value));
        _strength.Text = _rows.Count == 0 ? "Nobody." : $"Strength {strength}.";

        int RestedStrengthOf(UnitDef unit, int level) =>
            Combat.WorthOf(_content.Rules, unit, level) + Combat.MagicOf(_content.Rules, unit, level, Combat.ManaOf(_content.Rules, unit, level, lent: 0));
    }
}
