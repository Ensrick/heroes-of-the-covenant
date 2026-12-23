using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

// How the player has the smiths of a place equip the army that stands there. One click opens the window and another one equips
// everybody. Nothing has to be put on, sorted or repaired afterwards.
public partial class Main
{
    /// <summary>The most squads beside each other in their window.</summary>
    private const int EquipColumns = 3;
    private Button _equip = null!;

    private void AskWhomToEquip() => AskWhomToEquip(grip: null);

    /// <param name="grip">What the infantry shall fight with from now on, or null for what everybody does already.</param>
    private void AskWhomToEquip(Grip? grip)
    {
        if (Place is not { } place || _isWatching || _session.IsOver)
        {
            return;
        }

        PlayerView campaign = _session.View;
        GameContent content = _session.Content;
        Player human = campaign.State.Players[_session.HumanPlayer];
        int craft = campaign.CraftAt(place);

        // Champions and creatures would only be in the way here.
        SmithOffer[] offers = [.. campaign.SmithOffersAt(place, grip).Where(offer => content.Units[offer.Squad.Unit].Arms is not null)];
        IReadOnlyList<SmithOffer> paid = CampaignView.Affordable(offers, human.Gold);
        int possible = offers.Count(offer => offer.Refusal is null);
        string text = SmithText.Introduce(content, craft, human.Gold)
            + (offers.Length == 0 ? " Nobody in this army takes any: champions and creatures keep what they have." : string.Empty);
        IReadOnlyList<Choice>[] columns = [.. Enumerable.Range(0, Math.Min(EquipColumns, offers.Length)).Select(column => (Choice[])[.. offers.Where((_, number) => number % EquipColumns == column).Select(Offer)])];
        (string, Action) back = ("Back", Nothing);
        if (paid.Count == 0)
        {
            _dialog.Ask($"Equip: {place.Name}", text, Nothing, GripsFor(place, offers, grip), columns, [], back);
            return;
        }

        // Everybody at once is what most players want, so it is the answer that Enter gives, and stays in sight below a long list.
        Action everybody = () => Equip(place, paid, grip, goesOn: false);
        string whom = paid.Count == possible ? possible == 1 ? "Equip 1 squad" : $"Equip all {possible} squads" : $"Equip {paid.Count} of {possible} squads";
        _dialog.Ask($"Equip: {place.Name}", text, Nothing, GripsFor(place, offers, grip), columns, [], ($"{whom}: {EffectText.Gold(paid.Sum(offer => offer.Price))} gold", everybody), back);
        _dialog.AnswerSideBySide();
        _dialog.AnswerByEnter(everybody);

        Choice Offer(SmithOffer offer)
        {
            bool isTooDear = offer.Refusal is null && offer.Price > human.Gold;
            return new Choice(
                SmithText.Describe(content, offer, human.Faction, craft, grip),
                offer.Refusal is null && !isTooDear ? () => Equip(place, [offer], grip, goesOn: true) : null,
                SmithText.Explain(content, offer, human.Faction, craft, grip),
                PersonOf(content.Units[offer.Squad.Unit], _session.HumanPlayer, SmithText.KitFor(content, offer, grip)),
                IsTooDear: isTooDear);
        }
    }

    /// <summary>Shields or both hands for whoever has that choice, above the squads. Null if nobody here can change it now.</summary>
    private HFlowContainer? GripsFor(Site place, SmithOffer[] offers, Grip? chosen)
    {
        if (!Array.Exists(offers, offer => Enum.GetValues<Grip>().Any(grip => _session.Content.Units[offer.Squad.Unit].Arms!.Hands && _session.View.SmithOfferFor(offer.Squad, place, grip).Refusal is null)))
        {
            return null;
        }

        HFlowContainer row = new() { Alignment = FlowContainer.AlignmentMode.Center };
        row.AddChild(new Label { Text = "Infantry gets:", SizeFlagsVertical = Control.SizeFlags.ShrinkCenter });
        foreach (Grip? grip in (Grip?[])[null, .. Enum.GetValues<Grip>()])
        {
            Button button = Widgets.Toggle(grip is { } way ? KitText.NameOf(way) : "As now", () => AskWhomToEquip(grip));
            button.TooltipText = KitText.AboutGrips;
            button.SetPressedNoSignal(grip == chosen);
            row.AddChild(button);
        }

        return row;
    }

    /// <param name="goesOn">Whether the window opens again, for whoever chooses one squad after the other.</param>
    private void Equip(Site place, IReadOnlyList<SmithOffer> offers, Grip? grip, bool goesOn)
    {
        string? refusal = null;
        List<(Squad Squad, Kit Kit)> equipped = [];
        foreach (SmithOffer offer in offers)
        {
            CommandResult result = _session.Execute(new ForgeKit(place.Id, offer.Squad.Id, grip));
            refusal ??= result.Refusal;
            equipped.AddRange(result.Events.OfType<KitImproved>().Select(improved => (offer.Squad, improved.Kit)));
        }

        // The cards of the army show what it carries now.
        Selected = _session.View.ArmyFor(place) ?? Selected;
        Say(equipped.Count > 0 ? SmithText.Tell(_session.Content, _session.View.State.Players[_session.HumanPlayer].Faction, equipped) : Text(refusal!));
        RefreshWorld();
        SeeWhatHappened(goesOn ? () => AskWhomToEquip(grip) : null);
    }

    /// <summary>One line in the list at the left while an army stands where smiths could do something for it, for the gold that the player has.</summary>
    private IEnumerable<TurnRow> Smiths()
    {
        PlayerView view = _session.View;
        int gold = view.State.Players[_session.HumanPlayer].Gold;
        foreach (Site site in _session.HumanPlaces.Where(site => view.CraftAt(site) > 0))
        {
            int squads = CampaignView.Affordable(view.SmithOffersAt(site), gold).Count;
            if (squads > 0)
            {
                yield return new TurnRow(
                    TurnRowKind.Order,
                    $"Equip: {site.Name}",
                    $"{(squads == 1 ? "1 squad" : $"{squads} squads")} here could get better weapons and armour for the gold that you have. They stay there for the rest of the turn. It can wait as long as you like.",
                    () =>
                    {
                        ShowPlace(site);
                        AskWhomToEquip();
                    });
            }
        }
    }

    /// <summary>What to build for better weapons and armour, for whoever has no smith anywhere. It is the last of all goals, because an army can do without.</summary>
    private IEnumerable<TurnRow> SmithsToCome()
    {
        PlayerView view = _session.View;
        if (_session.HumanPlaces.Any(site => view.CraftAt(site) > 0)
            || _session.Content.Buildings.Values.Where(building => building is { Craft: > 0, After: null }).MinBy(building => (building.Tier, building.Price)) is not { } first

            // Where the largest buildings fit in, the smiths can become the best. But one that is under way comes first.
            || _session.HumanPlaces.Where(site => view.BuildingsFor(site).Contains(first)).MaxBy(site => (IsUnderWay(site, first), view.PlaceOf(site).Ceiling)) is not { } town)
        {
            yield break;
        }

        string? left = ConstructionText.LeftOf(view, town, first);

        yield return new TurnRow(
            TurnRowKind.Goal,
            "Better weapons and armour",
            $"Smiths make them for squads that stand at the same place. The {first.Name} {(left is null ? $"costs {EffectText.Gold(first.Price)} gold and takes {ConstructionText.Turns(first.Turns)}" : $"is being built, {left}")}.\nA click opens the {_session.Content.Districts[first.District].Name} of {town.Name}.",
            () =>
            {
                OpenPlace(town);
                EnterTown();
                _townScreen.PointAt(first);
            })
        {
            Detail = left is null ? $"Build: {first.Name}" : $"{first.Name}: {left}",
        };
    }

    /// <summary>For the plate where an army has come to a place of the player. Empty if no smith there can do anything for it.</summary>
    private string AboutSmiths(Site place)
    {
        PlayerView view = _session.View;
        IReadOnlyList<SmithOffer> offers = view.SmithOffersAt(place);
        (int craft, int gold) = (view.CraftAt(place), view.State.Players[_session.HumanPlayer].Gold);
        return CampaignView.Affordable(offers, gold).Count > 0 ? $"Smiths can equip your army, up to +{craft}"
            : offers.Any(offer => offer.Refusal == "refusal.too-tired" && view.StepPriceOf(offer.Squad) <= gold) ? $"Smiths can equip your army next turn, up to +{craft}"
            : string.Empty;
    }
}
