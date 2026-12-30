using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;

namespace Covenant.Game;

/// <content>How the player besieges a castle: an army that comes to its gate asks for siege equipment, and the list says when it is ready.</content>
public partial class Main
{
    /// <summary>Whether an army has marched as close as it gets to a castle that it cannot attack yet.</summary>
    private bool StandsAtGate(Army army, GridPoint tile) =>
        _session.View.IsShutTo(army.Owner, tile) && _session.View.Map.Grid.AreAdjacent(army.Position, _session.View.Map.Grid.Wrap(tile));

    /// <summary>One answer pays for the siege equipment. Whoever cannot do that, or has done so, reads why nothing else happens.</summary>
    private void AskToBesiege(Army army, GridPoint tile)
    {
        PlayerView view = _session.View;
        Site castle = view.SiteAt(tile)!;
        SiegeRules rules = view.Content.Rules.Sieges!;
        _goals.Remove(army.Id);
        _world.Plan = null;
        int gold = view.State.Players[_session.HumanPlayer].Gold;
        if (!view.CanBesiege(army, castle) || gold < rules.Price)
        {
            Say(CastleText.Siege(view, castle) + (castle.Siege is null ? $" You have {EffectText.Gold(gold)} gold." : string.Empty));
            return;
        }

        Action besiege = () => Besiege(army, castle);
        _dialog.Ask($"Besiege {castle.Name}?", CastleText.Siege(view, castle), Nothing, ($"Besiege: {EffectText.Gold(rules.Price)} gold", besiege), ("Not now", Nothing));
        _dialog.AnswerByEnter(besiege);
    }

    private void Besiege(Army army, Site castle)
    {
        CommandResult result = _session.Execute(new Besiege(army.Id, castle.Id));
        Say(result.IsDone ? CastleText.Siege(_session.View, _session.View.State.Sites.Single(site => site.Id == castle.Id)) : Text(result.Refusal!));
        RefreshWorld();
        SeeWhatHappened();
    }

    /// <summary>Nobody loses gold by a click that they did not mean, so the game asks before the last army leaves a castle that it besieges.</summary>
    /// <returns>Whether it asks. Otherwise nothing is lost, and the army can go.</returns>
    private bool AsksAboutSiege(Army army, GridPoint tile, Action march)
    {
        PlayerView view = _session.View;
        if (view.BesiegedBy(army) is not { } castle || Marching.Count < army.Squads.Count || castle.Position == view.Map.Grid.Wrap(tile) || view.Map.Grid.AreAdjacent(castle.Position, view.Map.Grid.Wrap(tile))
            || _session.HumanArmies.Any(other => other.Id != army.Id && view.Map.Grid.AreAdjacent(other.Position, castle.Position)))
        {
            return false;
        }

        _dialog.Ask($"Give up the siege of {castle.Name}?", "No other army of yours is beside the castle. If this one leaves, the siege equipment is lost.", Nothing, ("Stay", Nothing), ("March", march));
        return true;
    }

    /// <summary>Every castle that the player besieges, one line each: when the equipment is ready, and then that they can attack.</summary>
    private IEnumerable<TurnRow> Sieges(bool areReady)
    {
        PlayerView view = _session.View;
        foreach (Site castle in view.State.Sites.Where(site => site.Siege?.Player == _session.HumanPlayer && view.IsEquipped(_session.HumanPlayer, site) == areReady))
        {
            Army? army = _session.HumanArmies.FirstOrDefault(army => view.BesiegedBy(army)?.Id == castle.Id && CampaignView.MovementLeft(army.Squads) > 0);
            if (!areReady)
            {
                yield return new TurnRow(TurnRowKind.UnderWay, $"Siege: {castle.Name}", CastleText.Siege(view, castle), () => ShowPlace(castle))
                {
                    Detail = $"Siege equipment in {ConstructionText.Turns(castle.Siege!.Ready - view.State.Turn)}",
                };
            }
            else if (army is not null)
            {
                yield return new TurnRow(TurnRowKind.Order, $"Attack: {castle.Name}", $"{CastleText.Siege(view, castle)}\n{ExpectedAt(castle)}\nA click shows your army.", () => ShowArmy(army))
                {
                    Detail = "The siege equipment is ready",
                };
            }
        }
    }
}
