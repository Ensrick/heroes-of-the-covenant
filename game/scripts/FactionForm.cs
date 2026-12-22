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
    }
}
