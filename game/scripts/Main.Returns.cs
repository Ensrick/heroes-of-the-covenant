using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

// How the player has a temple bring back champions who are dead.
public partial class Main
{
    private const int HeroColumns = 3;

    /// <summary>Ids of the champions who are dead and whom the player does not want to hear of any more. A temple can still bring them back.</summary>
    private readonly HashSet<int> _letGo = [];
    private Button _returns = null!;

    /// <summary>A card for every champion who is dead. One click brings them back.</summary>
    private void AskTemple()
    {
        if (Place is not { } place || _isWatching || _session.IsOver)
        {
            return;
        }

        PlayerView campaign = _session.View;
        Player human = campaign.State.Players[_session.HumanPlayer];

        // Whoever fell last is the one whom the player looks for. Those whom this temple does not take come last.
        FallenHero[] fallen = [.. human.Fallen.AsEnumerable().Reverse().OrderBy(hero => campaign.BringsBack(place, hero.Hero) ? 0 : 1)];
        IReadOnlyList<Choice>[] columns = [.. Enumerable.Range(0, Math.Min(HeroColumns, fallen.Length)).Select(column => (Choice[])[.. fallen.Where((_, number) => number % HeroColumns == column).Select(Offer)])];
        _dialog.Ask($"Bring back: {place.Name}", FallenText.Introduce(campaign, place), Nothing, columns, ("Back", Nothing));

        Choice Offer(FallenHero hero)
        {
            UnitDef unit = _session.Content.Units[hero.Hero.Unit];
            bool isTooDear = campaign.PriceOfReturn(hero.Hero) > human.Gold;
            int change = ChangeOnTheMarch(campaign.NetIncomeOnTheMarch(_session.HumanPlayer, hero.Hero));
            return new Choice(
                FallenText.Describe(campaign, place, hero),
                isTooDear || !campaign.BringsBack(place, hero.Hero) ? null : () => BringBack(place, hero),
                Explain(unit, hero.Hero.Level, _session.HumanPlayer, campaign.NeedsOf(_session.HumanPlayer, hero.Hero), skills: SkillText.About(campaign, hero.Hero), kit: hero.Hero.Kit,
                    abilities: campaign.AbilitiesOf(hero.Hero), path: PathText.Of(campaign, hero.Hero))
                    + CasterText.Learned(campaign, hero.Hero, _dialog.IsCrowded) + $"\nFell in turn {hero.Turn}. Joins the army here, or forms a new one" + AboutUpkeep(change, campaign.NetIncomeOf(place, hero.Hero)),
                PersonOf(unit, _session.HumanPlayer, hero.Hero.Kit, hero.Hero.Faith),
                IsTooDear: isTooDear);
        }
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

    private void ShowTemple(Site place)
    {
        ShowPlace(place);
        AskTemple();
    }

    /// <summary>
    /// The line for somebody whom a temple of the player can bring back: the best of those for whom there is the gold, or how much is
    /// missing for the best of all, unless the player has a goal of their own and saves for that. Nothing without such a temple that is
    /// not damaged today, or if nobody has fallen whom the player wants to hear of.
    /// </summary>
    private IEnumerable<TurnRow> Returns()
    {
        PlayerView view = _session.View;
        int gold = view.State.Players[_session.HumanPlayer].Gold;
        (FallenHero Hero, Site Temple)[] missed = [.. Missed().Select(hero => (Hero: hero, Temple: FallenText.TempleFor(_session, hero.Hero))).Where(way => way.Temple is { IsResting: false }).Select(way => (way.Hero, way.Temple!))];
        if (missed.Length == 0)
        {
            yield break;
        }

        (FallenHero hero, Site place) = missed.Where(way => view.PriceOfReturn(way.Hero.Hero) <= gold).Append(missed[0]).First();
        int price = view.PriceOfReturn(hero.Hero);
        if (price <= gold || Goal is null)
        {
            yield return RowFor(
                hero,
                price <= gold ? TurnRowKind.Order : TurnRowKind.Goal,
                price <= gold ? $"Level {hero.Hero.Level}, for {EffectText.Gold(price)} gold" : $"{EffectText.Gold(price - gold)} gold missing",
                $"{FallenText.PriceOf(view, hero.Hero)} That is done at {FallenText.TempleOf(view, place)}, and can wait as long as you like.",
                () => ShowTemple(place));
        }
    }

    /// <summary>Those who have fallen and whom the player wants to hear of, the best first, and of two who are equal the one who fell first.</summary>
    private IReadOnlyList<FallenHero> Missed() =>
        [.. _session.View.State.Players[_session.HumanPlayer].Fallen.Where(fallen => !_letGo.Contains(fallen.Hero.Id)).OrderByDescending(fallen => fallen.Hero.Level)];

    private TurnRow RowFor(FallenHero hero, TurnRowKind kind, string detail, string hint, Action pressed) => new(
        kind,
        $"Bring back: {_session.Content.Units[hero.Hero.Unit].Name}",
        hint,
        pressed,
        () =>
        {
            _letGo.Add(hero.Hero.Id);
            RefreshTurnList();
        })
    {
        Detail = detail,
    };

    /// <summary>
    /// What to build to bring a champion back, for whoever has lost one and has no temple anywhere that does it. Whoever has a goal of
    /// their own knows already what to build.
    /// </summary>
    private IEnumerable<TurnRow> TemplesToCome()
    {
        PlayerView view = _session.View;
        if (Goal is not null || Missed().FirstOrDefault(fallen => FallenText.TempleFor(_session, fallen.Hero) is null) is not { } hero || FallenText.TempleToBuild(_session, hero.Hero) is not { } way)
        {
            yield break;
        }

        (Site town, BuildingDef building) = way;
        BuildingDef next = WayText.Next(view, town, building);
        yield return RowFor(
            hero,
            TurnRowKind.Goal,
            ConstructionText.LeftOf(view, town, next) is { } left ? $"{next.Name}: {left}" : $"Build: {next.Name}",
            $"A temple brings back champions who are dead. {FallenText.PriceOf(view, hero.Hero)}\n{WayText.Explain(view, town, building)}\n{(town.IsResting ? $"{DeedText.Damaged}\n" : string.Empty)}A click opens the {_session.Content.Districts[next.District].Name} of {town.Name}.",
            () =>
            {
                OpenPlace(town);
                EnterTown();
                _townScreen.PointAt(next);
            });
    }
}
