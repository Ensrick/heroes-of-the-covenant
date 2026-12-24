using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

// How the player has healers heal the army at their place, and bring back champions who have fallen.
public partial class Main
{
    private const int HeroColumns = 3;

    /// <summary>The list speaks of an army that has lost at least one of so many parts of its worth. For a few scratches nobody has to stay.</summary>
    private const int WorthATurn = 5;
    private Button _healers = null!;

    /// <summary>One answer heals the army that stands there, and a card for every champion who has fallen brings them back.</summary>
    private void AskHealers()
    {
        if (Place is not { } place || _isWatching || _session.IsOver)
        {
            return;
        }

        PlayerView campaign = _session.View;
        Player human = campaign.State.Players[_session.HumanPlayer];
        HealingOffer offer = campaign.HealingOfferAt(place);

        // Whoever fell last is the one whom the player looks for.
        FallenHero[] fallen = [.. human.Fallen.AsEnumerable().Reverse()];
        IReadOnlyList<Choice>[] columns = [.. Enumerable.Range(0, Math.Min(HeroColumns, fallen.Length)).Select(column => (Choice[])[.. fallen.Where((_, number) => number % HeroColumns == column).Select(Offer)])];
        (string, Action) back = ("Back", Nothing);
        string title = $"Healers: {place.Name}";
        if (offer.Refusal is not null || offer.Price > human.Gold)
        {
            string tooDear = offer.Refusal is null ? $"\nTo heal them costs {EffectText.Gold(offer.Price)} gold." : string.Empty;
            _dialog.Ask(title, HealerText.Introduce(campaign, place) + tooDear, Nothing, columns, back);
            return;
        }

        Action heal = () => HealAt(place);
        _dialog.Ask(title, HealerText.Introduce(campaign, place), Nothing, columns, ($"Heal {EffectText.Rooms(offer.Squads.Count)}: {EffectText.Gold(offer.Price)} gold", heal), back);
        _dialog.AnswerSideBySide();
        _dialog.AnswerByEnter(heal);

        Choice Offer(FallenHero hero)
        {
            UnitDef unit = _session.Content.Units[hero.Hero.Unit];
            bool isTooDear = campaign.PriceOfReturn(hero.Hero) > human.Gold;
            int change = ChangeOnTheMarch(campaign.NetIncomeOnTheMarch(_session.HumanPlayer, hero.Hero));
            return new Choice(
                HealerText.Describe(campaign, hero),
                isTooDear ? null : () => BringBack(place, hero),
                Explain(unit, hero.Hero.Level, _session.HumanPlayer, campaign.NeedsOf(_session.HumanPlayer, hero.Hero), skills: SkillText.About(campaign, hero.Hero))
                    + $"\nFell in turn {hero.Turn}. Joins the army here, or forms a new one" + AboutUpkeep(change, campaign.NetIncomeOf(place, hero.Hero)),
                PersonOf(unit, hero.Hero.Faith),
                IsTooDear: isTooDear);
        }
    }

    private void HealAt(Site place)
    {
        CommandResult result = _session.Execute(new HealArmy(place.Id));
        Selected = _session.View.ArmyFor(place) ?? Selected;
        Say(result.Events.OfType<ArmyHealed>().FirstOrDefault() is { } healed
            ? $"Healers at {place.Name} have healed {EffectText.Rooms(healed.Squads)}. {(healed.Squads == 1 ? "It stays" : "They stay")} there until the next turn." : Text(result.Refusal!));
        RefreshWorld();

        // Whoever has come to heal an army may also want somebody back.
        SeeWhatHappened(result.IsDone && _session.View.State.Players[_session.HumanPlayer].Fallen.Count > 0 ? AskHealers : null);
    }

    private void BringBack(Site place, FallenHero fallen)
    {
        CommandResult result = _session.Execute(new BringBackHero(place.Id, fallen.Hero.Id));
        Selected = _session.View.ArmyFor(place) ?? Selected;
        string name = _session.Content.Units[fallen.Hero.Unit].Name;
        Say(result.IsDone ? $"{name}, level {fallen.Hero.Level}, is back at {place.Name}, hardly alive. {(IsWithoutLord ? "They can be your lord now." : "They rest there until the next turn.")}" : Text(result.Refusal!));
        RefreshWorld();
        SeeWhatHappened();
    }

    /// <summary>One line in the list at the left while healers could heal an army or bring somebody back for the gold that the player has.</summary>
    private IEnumerable<TurnRow> Healers()
    {
        PlayerView view = _session.View;
        Player human = view.State.Players[_session.HumanPlayer];
        IReadOnlyList<Site> places = view.HealersOf(_session.HumanPlayer);
        foreach (Site site in places.Where(IsWorthATurn))
        {
            int price = view.HealingOfferAt(site).Price;
            yield return Row(site, $"Heal: {site.Name}", $"For {EffectText.Gold(price)} gold", "The healers there can give your army some of its health at once. It stays there for the rest of the turn.");
        }

        if (places.Count > 0 && human.Fallen.Where(fallen => view.PriceOfReturn(fallen.Hero) <= human.Gold).MaxBy(fallen => fallen.Hero.Level) is { } hero)
        {
            yield return Row(
                places[0], $"Bring back: {_session.Content.Units[hero.Hero.Unit].Name}", $"Level {hero.Hero.Level}, for {EffectText.Gold(view.PriceOfReturn(hero.Hero))} gold",
                $"Healers at {places[0].Name} can bring back champions who have fallen. It can wait as long as you like.");
        }

        bool IsWorthATurn(Site site)
        {
            HealingOffer offer = view.HealingOfferAt(site);
            int whole = offer.Squads.Sum(view.WorthOf);
            return offer.Refusal is null && offer.Price <= human.Gold && WorthATurn * (whole - view.WorthLeftOf(offer.Squads)) >= view.ArmyFor(site)!.Squads.Sum(view.WorthOf);
        }

        TurnRow Row(Site site, string text, string detail, string hint) => new(
            TurnRowKind.Order,
            text,
            hint,
            () =>
            {
                ShowPlace(site);
                AskHealers();
            })
        {
            Detail = detail,
        };
    }

    /// <summary>For the plate where an army has come to a place of the player. Empty if healers there can do nothing for it.</summary>
    private string AboutHealers(Site place)
    {
        HealingOffer offer = _session.View.HealingOfferAt(place);
        return offer.Refusal is null && offer.Price <= _session.View.State.Players[_session.HumanPlayer].Gold ? $"Healers can heal your army for {EffectText.Gold(offer.Price)} gold"
            : offer.Refusal == "refusal.too-tired" ? "Healers can heal your army next turn"
            : string.Empty;
    }

    /// <summary>For the news of a battle, see <see cref="HealerText.AfterDeath"/>.</summary>
    private string AfterDeath() => HealerText.AfterDeath(_session, _fighters[0].Squads.Select(fighter => fighter.Before.Squad).ToHashSet());

    /// <summary>
    /// What to build to bring a champion back, for whoever has lost one and has no healers anywhere. Whoever has a goal of their own
    /// knows already what to build.
    /// </summary>
    private IEnumerable<TurnRow> HealersToCome()
    {
        PlayerView view = _session.View;
        if (Goal is not null || view.HealersOf(_session.HumanPlayer).Count > 0
            || view.State.Players[_session.HumanPlayer].Fallen.MaxBy(fallen => fallen.Hero.Level) is not { } hero || HealerText.TownFor(_session) is not { } way)
        {
            yield break;
        }

        (Site town, BuildingDef building) = way;
        BuildingDef next = WayText.Next(view, town, building);
        yield return new TurnRow(
            TurnRowKind.Goal,
            $"Bring back: {_session.Content.Units[hero.Hero.Unit].Name}",
            $"Healers bring back champions who have fallen.{(next == building ? string.Empty : $" The {next.Name} has to stand before the {building.Name}.")} The {next.Name} costs {EffectText.Gold(next.Price)} gold and takes {ConstructionText.Turns(next.Turns)}.\nA click opens the {_session.Content.Districts[next.District].Name} of {town.Name}.",
            () =>
            {
                OpenPlace(town);
                EnterTown();
                _townScreen.PointAt(next);
            })
        {
            Detail = ConstructionText.LeftOf(view, town, next) is { } left ? $"{next.Name}: {left}" : $"Build: {next.Name}",
        };
    }
}
