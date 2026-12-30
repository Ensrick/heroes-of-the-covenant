using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;
using Godot;

namespace Covenant.Game;

// How the player sends a champion to steal or to damage something at a place of others, and hears of what others do to them.
public partial class Main
{
    private Button _deeds = null!;

    /// <summary>One line in the list at the left while there is a good chance for a champion who is close to a place of others.</summary>
    private IEnumerable<TurnRow> Deeds()
    {
        const int EvenOdds = FixedMath.Whole / 2;
        PlayerView view = _session.View;
        if (view.State.Sites.SelectMany(site => view.DeedsAt(site, _session.HumanPlayer)).Where(offer => offer.Refusal is null && offer.Odds >= EvenOdds).MaxBy(offer => offer.Odds) is { } best)
        {
            yield return new TurnRow(
                TurnRowKind.Goal,
                $"{EffectText.One(NameOf(best.Squad))} is near {best.Site.Name}",
                $"{(best.Site.Owner == Player.Nobody ? "They can steal there." : "They can steal there or damage the place.")} The odds are {DeedText.Odds(best.Odds)}.\nA click shows the place.",
                () => ShowPlace(best.Site));
        }
    }

    /// <summary>The button is only there while somebody who can do something is close enough.</summary>
    private void RefreshDeeds(Site site)
    {
        DeedOffer? best = _session.IsOver ? null : _session.View.DeedsAt(site, _session.HumanPlayer) is [DeedOffer first, ..] ? first : null;
        _deeds.Visible = best is not null;
        if (best is not null)
        {
            _deeds.Text = $"Send the {NameOf(best.Squad)}";
            _deeds.Disabled = best.Refusal is not null;
            _deeds.TooltipText = best.Refusal is { } refusal ? WhyNot(refusal) : $"The odds are {DeedText.Odds(best.Odds)}. A click shows what they can do here.";
        }
    }

    private void AskAboutDeeds()
    {
        if (_isWatching || _session.IsOver || Place is not { } site || _session.Content.Rules.Deeds is not { } rules
            || _session.View.DeedsAt(site, _session.HumanPlayer) is not [{ Refusal: null } best, ..] all)
        {
            return;
        }

        _dialog.Ask(
            $"{NameOf(best.Squad)}, level {best.Squad.Level}, at {site.Name}",
            DeedText.Describe(_session.View, best, rules),
            Nothing,
            [.. all.Where(offer => offer.Squad == best.Squad).OrderBy(offer => offer.Ability.Deed).Select(offer => (Choice[])[Offer(offer)])],
            ("Not now", Nothing));

        Choice Offer(DeedOffer offer) => new(
            DeedText.Name(offer, rules),
            offer.Refusal is null ? () => Send(offer, rules) : null,
            offer.Refusal is { } refusal ? WhyNot(refusal) : DeedText.Explain(offer, rules));
    }

    private void Send(DeedOffer offer, DeedRules rules)
    {
        CommandResult result = _session.Execute(new DoDeed(offer.Army.Id, offer.Squad.Id, offer.Ability.Id, offer.Site.Id));

        // Whoever has done it stays where they are, so a path that is on show would be wrong.
        _world.Plan = null;
        RefreshWorld();
        Say(result.Events.OfType<DeedDone>().FirstOrDefault() is { } done
            ? DeedText.Report(done, offer.Ability.Deed!.Value, NameOf(offer.Squad), offer.Site.Name, rules)
            : WhyNot(result.Refusal!));
        SeeWhatHappened();
    }

    private string WhyNot(string refusal) => (_session.Content.Rules.Deeds is { } rules ? DeedText.WhyNot(refusal, rules) : null) ?? Text(refusal);

    /// <summary>Somebody has done something at a place of the player.</summary>
    private static News NewsOf(PlaceRaided raided, Site site)
    {
        (string text, string detail, string whole) = DeedText.News(raided, site.Name);
        return new News(text, site.Position, detail) { Sentence = whole, Explanation = whole };
    }

    private News NewsOf(DeedDone done, Site site)
    {
        string who = $"{EffectText.One(_session.View.TitleOf(done.Player, done.Squad, done.Unit))} of {_session.NameOf(done.Player)}";
        (string text, string detail, string whole) = DeedText.News(done, _session.Content.Abilities[done.Ability].Deed!.Value, who, site.Name, _session.Content.Rules.Deeds!);
        return new News(text, site.Position, detail) { Sentence = whole, Explanation = $"{whole}\n{DeedText.WhatHelps(_session.Content.Rules.Deeds!)}" };
    }
}
