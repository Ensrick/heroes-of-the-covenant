using Covenant.Content;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>Here somebody puts together one faction, for a start on a map.</summary>
internal sealed partial class FactionForm : VBoxContainer
{
    private readonly GameContent _content;
    private readonly FactionPicks _picks;
    private readonly FactionSummary _summary;

    /// <param name="chosen">What to begin with.</param>
    public FactionForm(GameContent content, FactionWish chosen, Stills stills)
    {
        _content = content;
        _picks = new FactionPicks(content, chosen, canStayOpen: false, Refresh);
        _summary = new FactionSummary(content, stills);
        FactionTable table = new();
        table.Add("Who", _picks);
        AddChild(table);
        AddChild(_summary);
        Refresh();
    }

    public FactionWish Wish => _picks.Wish;

    public FactionDef Faction => Factions.ForGame(_content, [Wish], _content.ReadyMadeFactions(), seed: 0)[0];

    private void Refresh()
    {
        FactionDef faction = Faction;
        _summary.Show(faction, _content.StartingArmyOf(faction));
||||||| 1f672cd
        foreach (Pick pick in _picks)
        {
            if (!pick.Fits(pick.Chosen))
            {
                pick.Chosen = pick.Buttons.Select(button => button.Id).FirstOrDefault(id => pick.Fits(id)) ?? pick.Chosen;
            }

            foreach ((string id, Button button) in pick.Buttons)
            {
                button.Disabled = !pick.Fits(id);
                button.SetPressedNoSignal(id == pick.Chosen);
            }
        }

        _summary.Text = EffectText.Describe(_content, Faction);
        if (Lords.Of(_content, Faction, _content.StartingArmyOf(Faction), _stills) is not { } lord)
        {
            return;
        }

        if (_lord is null)
        {
            _result.AddChild(_lord = new Portrait(lord, largest: 1) { CustomMinimumSize = new Vector2(92, 104) });
            _result.MoveChild(_lord, 0);
        }

        _lord.Portray(lord);
    }

    /// <summary>Buttons side by side, one of which is chosen.</summary>
    private sealed record Pick(Predicate<string> Fits)
    {
        public required string Chosen { get; set; }

        public List<(string Id, Button Button)> Buttons { get; } = [];
    }
}
