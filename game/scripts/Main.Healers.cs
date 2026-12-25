using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

// How the player has healers heal the army at their place.
public partial class Main
{
    /// <summary>The list speaks of an army that has lost at least one of so many parts of its worth. For a few scratches nobody has to stay.</summary>
    private const int WorthATurn = 5;
    private Button _healers = null!;

    /// <summary>One answer heals the army that stands there.</summary>
    private void AskHealers()
    {
        if (Place is not { } place || _isWatching || _session.IsOver)
        {
            return;
        }

        PlayerView campaign = _session.View;
        Player human = campaign.State.Players[_session.HumanPlayer];
        HealingOffer offer = campaign.HealingOfferAt(place);
        (string, Action) back = ("Back", Nothing);
        string title = $"Healers: {place.Name}";
        if (offer.Refusal is not null || offer.Price > human.Gold)
        {
            _dialog.Ask(title, HealerText.Introduce(campaign, place), Nothing, back);
            return;
        }

        Action heal = () => HealAt(place);
        _dialog.Ask(title, HealerText.Introduce(campaign, place), Nothing, ($"Heal {EffectText.Rooms(offer.Squads.Count)}: {EffectText.Gold(offer.Price)} gold", heal), back);
        _dialog.AnswerSideBySide();
        _dialog.AnswerByEnter(heal);
    }

    private void HealAt(Site place)
    {
        CommandResult result = _session.Execute(new HealArmy(place.Id));
        Selected = _session.View.ArmyFor(place) ?? Selected;
        Say(result.Events.OfType<ArmyHealed>().FirstOrDefault() is { } healed
            ? $"Healers at {place.Name} have healed {EffectText.Rooms(healed.Squads)}. {(healed.Squads == 1 ? "It stays" : "They stay")} there until the next turn." : Text(result.Refusal!));
        RefreshWorld();
        SeeWhatHappened();
    }

    /// <summary>The lines in the list at the left while healers could heal an army.</summary>
    private IEnumerable<TurnRow> Healers()
    {
        PlayerView view = _session.View;
        int gold = view.State.Players[_session.HumanPlayer].Gold;
        foreach (Site site in view.HealersOf(_session.HumanPlayer).Where(IsWorthATurn))
        {
            yield return new TurnRow(
                TurnRowKind.Order, $"Heal: {site.Name}", "The healers there can give your army some of its health at once. It stays there for the rest of the turn.", () => ShowHealers(site))
            {
                Detail = $"For {EffectText.Gold(view.HealingOfferAt(site).Price)} gold",
            };
        }

        bool IsWorthATurn(Site site)
        {
            HealingOffer offer = view.HealingOfferAt(site);
            int whole = offer.Squads.Sum(view.WorthOf);
            return offer.Refusal is null && offer.Price <= gold && WorthATurn * (whole - view.WorthLeftOf(offer.Squads)) >= view.ArmyFor(site)!.Squads.Sum(view.WorthOf);
        }
    }

    private void ShowHealers(Site place)
    {
        ShowPlace(place);
        AskHealers();
    }

    /// <summary>For the plate where an army has come to a place of the player. Empty if healers there can do nothing for it.</summary>
    private string AboutHealers(Site place)
    {
        HealingOffer offer = _session.View.HealingOfferAt(place);
        return offer.Refusal is null && offer.Price <= _session.View.State.Players[_session.HumanPlayer].Gold ? $"Healers can heal your army for {EffectText.Gold(offer.Price)} gold"
            : offer.Refusal == "refusal.too-tired" ? "Healers can heal your army next turn"
            : string.Empty;
    }
}
