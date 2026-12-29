using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

// What the player reads and sees about somebody who can join, before they do.
public partial class Main
{
    private const string HowToRecruit = "A click shows all about them, a double click recruits";

    /// <summary>Whoever is shown large, here or in a town. There is only one at a time.</summary>
    private readonly LargeSheet _largeSheet = new();

    /// <summary>Whom the player has looked at last in the window of a place, so that it opens there again.</summary>
    private UnitDef? _looksAt;

    /// <summary>What a squad would be called that joins at a place. The people there give it their name.</summary>
    private string TitleOf(Site place, UnitDef unit) => _session.View.TitleOf(unit, place);

    /// <summary>All about somebody who can join at a place, one day at least.</summary>
    /// <param name="card">What stands on their card.</param>
    private UnitPage SheetOf(Site place, UnitDef unit, Choice card)
    {
        PlayerView campaign = _session.View;
        GameContent content = _session.Content;
        FactionDef? faction = _session.FactionOf(_session.HumanPlayer);
        (int price, Goods needs, int level) = (campaign.PriceAt(place, unit), campaign.NeedsAt(place, unit), campaign.LevelOfRecruits(place, unit));
        int change = ChangeOnTheMarch(campaign.NetIncomeOnTheMarch(place, unit));
        string title = TitleOf(place, unit);
        string[] rest =
        [
            EffectText.Besides(content, unit, level, faction, skills: string.Empty, kit: null, place.People?.Faith),
            CasterText.OfRecruit(campaign, place, unit, level, isShort: false).Trim(),
            unit.Role == UnitRole.Champion && content.Skills.Count > 0 ? "Comes with a specialization of their own, which you see when they join" : string.Empty,
            "Joins the army here, or forms a new one",
            ThemeText.OfRecruit(campaign, place, unit),
        ];
        return new UnitPage(
            PersonOf(unit, place.People?.Faith),
            content.PicturesOf(unit, faction),
            title,
            UnitText.About(content, unit, title, level),
            UnitText.GoodFor(content, unit),
            content.StoryOf(unit, faction, place.People?.Culture, place.People?.Faith),
            content.StoryOfPeople(unit, faction, place.People?.Culture, place.People?.Faith),
            UnitNumbers.Of(content.Rules, unit, level),
            string.Join('\n', rest.Where(line => line.Length > 0)),
            [
                ("Price", $"{EffectText.Gold(price)} gold, {(unit.TakesFollower ? "one follower" : "no follower")}"),
                ("Every turn", change < 0 ? $"{Signed(change)} gold on the march, {Change(campaign.NetIncomeOf(place, unit))} now" : "no gold, your goods cover it"),
                .. needs == default ? Array.Empty<(string, string)>() : [("Needs", EffectText.Amounts(0, needs))],
            ],
            ActionFor(place, unit, card, price));
    }

    /// <summary>What the button below all that does, or what is missing.</summary>
    private Choice ActionFor(Site place, UnitDef unit, Choice card, int price)
    {
        if (card.State == ChoiceState.Locked)
        {
            string where = _session.View.PlaceOf(place).HasGuilds ? string.Empty : " in a town of yours";
            Choice way = LeadToBuilding(place, unit, new Choice(Capitalized(MissingFor(place, unit).Split('\n')[0]) + where, null, Look: ChoiceState.Locked));
            return way with { Hint = way.Hint.Trim() };
        }

        int missing = price - _session.View.State.Players[_session.HumanPlayer].Gold;
        return card.Pressed is { } recruit ? new Choice($"Recruit for {EffectText.Gold(price)} gold", recruit, Look: ChoiceState.Now)
            : new Choice(
                place.IsResting ? "Nobody joins today" : _session.View.RecruitsLeftAt(place) == 0 ? "More recruits come next turn"
                    : !CampaignView.HasFollowerFor(place, unit) ? "No followers are left here" : $"{EffectText.Gold(missing)} more gold needed",
                null,
                place.IsResting ? DeedText.Damaged : string.Empty,
                Look: ChoiceState.NotNow);
    }

    /// <summary>The heading and the text above everybody who can join at a place. Large text leaves room for a heading only.</summary>
    private (string Title, string Text) AboutRecruitsOf(Site place, RecruitChoices recruits)
    {
        string gold = $"{EffectText.Gold(_session.View.State.Players[_session.HumanPlayer].Gold)} gold";
        if (_dialog.IsCrowded && recruits.All.Any())
        {
            return ($"{place.Name}: {_session.View.RecruitsLeftAt(place)} left, {gold}", string.Empty);
        }

        bool takesFollowers = _session.View.RecruitsAt(place).Any(unit => unit.TakesFollower);
        UnitDef[] waiting = [.. recruits.All.Where(offer => offer.Card.State == ChoiceState.Locked).Select(offer => offer.Unit)];

        // The cards of a temple say it themselves.
        string where = !takesFollowers || _session.View.PlaceOf(place).HasGuilds ? string.Empty : " in a town of yours";
        return (
            $"Recruit: {place.Name}",
            $"You have {gold}.{(takesFollowers ? $" Followers here: {place.Followers}." : string.Empty)} {recruits.Text}"
                + (takesFollowers ? string.Empty : $" {WhoComesHere(place)}")
                + (Array.Exists(waiting, unit => LeadToBuilding(place, unit, default).Pressed is not null) ? $" A click on a dark card shows what to build{where}."
                    : waiting.Length > 0 && where.Length > 0 ? $" What the others need has to stand{where}." : string.Empty));
    }

    /// <summary>The cards and the panel for the window of a place. It stays open until the player has recruited everybody whom they want.</summary>
    private Control WindowOf(RecruitChoices recruits)
    {
        if (!recruits.All.Any())
        {
            return new Control();
        }

        RecruitChoices inWindow = recruits with { Troops = [.. recruits.Troops.Select(group => group.Select(InWindow).ToList())], Heroes = [.. recruits.Heroes.Select(InWindow)] };
        return new RecruitWindow(_largeSheet, inWindow, _looksAt);

        RecruitOffer InWindow(RecruitOffer offer) => offer with
        {
            Sheet = () =>
            {
                _looksAt = offer.Unit;
                UnitPage sheet = offer.Sheet();
                return sheet.Action is { Pressed: { } act } action ? sheet with { Action = action with { Pressed = () => Act(act) } } : sheet;
            },
        };

        void Act(Action act)
        {
            _dialog.Hide();
            act();

            // Not if there are news to read, or if the player looks at a town now.
            if (!_dialog.Visible && !_session.IsOver && _townScreen.Town is null && _battleView is null)
            {
                AskWhomToRecruit();
            }
        }
    }
}
