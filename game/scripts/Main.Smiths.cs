using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

// How the player has the workshops and the temple of a place equip the army that stands there. One click opens the window and another one
// equips everybody. Nothing has to be put on, sorted or repaired afterwards.
public partial class Main
{
    /// <summary>The most squads beside each other in their window.</summary>
    private const int EquipColumns = 3;
    private Button _equip = null!;

    private void AskWhomToEquip() => AskWhomToEquip(grip: null, by: null);

    /// <param name="grip">What the infantry shall fight with from now on, or null for what everybody does already.</param>
    /// <param name="by">Who shall work for the army, or null for whoever can do something for the gold that the player has.</param>
    private void AskWhomToEquip(Grip? grip, EquipBy? by)
    {
        if (Place is not { } place || _isWatching || _session.IsOver)
        {
            return;
        }

        PlayerView campaign = _session.View;
        GameContent content = _session.Content;
        Player human = campaign.State.Players[_session.HumanPlayer];
        EquipBy who = by ?? UsualAt(place).By;

        // Whoever takes nothing would only be in the way here, like champions and nearly all creatures.
        KitOffer[] offers = [.. OffersOf(place, who, grip).Where(offer => content.Units[offer.Squad.Unit].Arms is not null)];
        IReadOnlyList<KitOffer> paid = CampaignView.Affordable(offers, human.Gold);
        int possible = offers.Count(offer => offer.Refusal is null);
        string text = SmithText.Introduce(campaign, place)
            + (offers.Length == 0 ? "\nNobody in this army takes any: champions and creatures keep what they have."
                : paid.Count > 0 && paid.Count < possible ? $"\nYour gold is enough for {SmithText.NamesOf(content, paid)}." : string.Empty);
        IReadOnlyList<Choice>[] columns = [.. Enumerable.Range(0, Math.Min(EquipColumns, offers.Length)).Select(column => (Choice[])[.. offers.Where((_, number) => number % EquipColumns == column).Select(Offer)])];
        (string, Action) back = ("Back", Nothing);
        if (paid.Count == 0)
        {
            _dialog.Ask($"Equip: {place.Name}", text, Nothing, WaysFor(place, offers, grip, who), columns, [], back);
            return;
        }

        // Everybody at once is what most players want, so it is the answer that Enter gives, and stays in sight below a long list.
        Action everybody = () => Equip(place, paid, grip, who, goesOn: false);
        string what = paid.Any(offer => offer.ForSmiths > 0) ? "Equip" : "Consecrate";
        string whom = paid.Count == possible ? possible == 1 ? $"{what} 1 squad" : $"{what} all {possible} squads" : $"{what} {paid.Count} of {possible} squads";
        _dialog.Ask($"Equip: {place.Name}", text, Nothing, WaysFor(place, offers, grip, who), columns, [], ($"{whom}: {EffectText.Gold(paid.Sum(offer => offer.Price))} gold", everybody), back);
        _dialog.AnswerSideBySide();
        _dialog.AnswerByEnter(everybody);

        Choice Offer(KitOffer offer)
        {
            bool isTooDear = offer.Refusal is null && offer.Price > human.Gold;
            return new Choice(
                SmithText.Describe(campaign, place, offer, grip, who),
                offer.Refusal is null && !isTooDear ? () => Equip(place, [offer], grip, who, goesOn: true) : null,
                SmithText.Explain(campaign, place, offer, grip),
                PersonOf(content.Units[offer.Squad.Unit], _session.HumanPlayer, SmithText.KitFor(content, offer, grip), offer.Squad.Faith, SmithText.KitThen(content, offer, grip)),
                IsTooDear: isTooDear);
        }
    }

    /// <summary>What some of those who work at a place can do for each squad of the army there.</summary>
    /// <param name="grip">See <see cref="CampaignView.SmithOfferFor"/>.</param>
    private IReadOnlyList<KitOffer> OffersOf(Site place, EquipBy by, Grip? grip = null) => by switch
    {
        EquipBy.Workshops => _session.View.SmithOffersAt(place, grip),
        EquipBy.Temple => _session.View.TempleOffersAt(place),
        _ => _session.View.EquipOffersAt(place, grip),
    };

    /// <summary>
    /// Who works for the army when nobody has chosen, and whom the player can pay them for: workshops and temple together, or only one of them
    /// if the other is not there or if the gold is not enough for both.
    /// </summary>
    private (EquipBy By, IReadOnlyList<KitOffer> Paid) UsualAt(Site place)
    {
        PlayerView view = _session.View;
        EquipBy all = (view.MadeAt(place) != GearKinds.None ? EquipBy.Workshops : 0) | (view.BlessingAt(place) > 0 ? EquipBy.Temple : 0);
        foreach (EquipBy by in ((EquipBy[])[EquipBy.Both, EquipBy.Workshops, EquipBy.Temple]).Where(by => all.HasFlag(by)))
        {
            if (CampaignView.Affordable(OffersOf(place, by), view.State.Players[_session.HumanPlayer].Gold) is { Count: > 0 } paid)
            {
                return (by, paid);
            }
        }

        return (all, []);
    }

    /// <summary>Above the squads: who shall work for them, and what the infantry shall fight with. Null if there is nothing to choose.</summary>
    private VBoxContainer? WaysFor(Site place, KitOffer[] offers, Grip? grip, EquipBy by)
    {
        VBoxContainer column = new();
        foreach (HFlowContainer? row in (HFlowContainer?[])[WorkersFor(place, offers, grip, by), by == EquipBy.Temple ? null : GripsFor(place, offers, grip, by)])
        {
            if (row is not null)
            {
                column.AddChild(row);
            }
        }

        if (column.GetChildCount() > 0)
        {
            return column;
        }

        column.Free();
        return null;
    }

    /// <summary>Workshops, temple or both, for whoever does not want to pay for everything. Null where one of them can do nothing.</summary>
    private HFlowContainer? WorkersFor(Site place, KitOffer[] offers, Grip? grip, EquipBy by)
    {
        return offers.Any(offer => _session.View.SmithOfferFor(offer.Squad, place, grip).Refusal is null) && offers.Any(offer => _session.View.TempleOfferFor(offer.Squad, place).Refusal is null)
            ? RowOf("Equipped by:", ((EquipBy[])[EquipBy.Both, EquipBy.Workshops, EquipBy.Temple]).Select(who => Widgets.Toggle(NameOf(who), () => AskWhomToEquip(grip, who))), by == EquipBy.Both ? 0 : by == EquipBy.Workshops ? 1 : 2)
            : null;

        static string NameOf(EquipBy who) => who switch
        {
            EquipBy.Workshops => "Only workshops",
            EquipBy.Temple => "Only the temple",
            _ => "Workshops and temple",
        };
    }

    /// <summary>Shields or both hands for whoever has that choice. Null if nobody here can change it now.</summary>
    private HFlowContainer? GripsFor(Site place, KitOffer[] offers, Grip? chosen, EquipBy by)
    {
        if (!Array.Exists(offers, offer => Enum.GetValues<Grip>().Any(grip => _session.Content.Units[offer.Squad.Unit].Arms!.Hands && _session.View.SmithOfferFor(offer.Squad, place, grip).IsDrawn)))
        {
            return null;
        }

        // A pack can let others choose as well.
        bool isInfantry = Array.TrueForAll(offers, offer => _session.Content.Units[offer.Squad.Unit] is { Arms.Hands: false } or { Role: UnitRole.Infantry });
        Grip?[] grips = [null, .. Enum.GetValues<Grip>()];
        return RowOf(
            isInfantry ? "Infantry gets:" : "They get:",
            grips.Select(grip =>
            {
                Button button = Widgets.Toggle(grip is { } way ? KitText.NameOf(way) : "As now", () => AskWhomToEquip(grip, by));
                button.TooltipText = isInfantry ? KitText.AboutGrips : KitText.AboutGripsOfOthers;
                return button;
            }),
            Array.IndexOf(grips, chosen));
    }

    /// <summary>A few buttons beside each other after their name. One of them is down.</summary>
    private static HFlowContainer RowOf(string name, IEnumerable<Button> buttons, int pressed)
    {
        HFlowContainer row = new() { Alignment = FlowContainer.AlignmentMode.Center };
        row.AddChild(new Label { Text = name, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter });
        foreach ((int number, Button button) in buttons.Index())
        {
            button.SetPressedNoSignal(number == pressed);
            row.AddChild(button);
        }

        return row;
    }

    /// <param name="goesOn">Whether the window opens again, for whoever chooses one squad after the other.</param>
    private void Equip(Site place, IReadOnlyList<KitOffer> offers, Grip? grip, EquipBy by, bool goesOn)
    {
        string? refusal = null;
        (Dictionary<Squad, Kit> forged, Dictionary<Squad, Kit> blessed) = ([], []);
        foreach (KitOffer offer in offers)
        {
            CampaignCommand[] orders =
            [
                .. offer.ForSmiths > 0 ? [new ForgeKit(place.Id, offer.Squad.Id, grip)] : Array.Empty<CampaignCommand>(),
                .. offer.ForTemple > 0 ? [new ConsecrateKit(place.Id, offer.Squad.Id)] : Array.Empty<CampaignCommand>(),
            ];
            foreach (CommandResult result in orders.Select(_session.Execute))
            {
                refusal ??= result.Refusal;
                if (result.Events.OfType<KitImproved>().FirstOrDefault() is { } improved)
                {
                    forged[offer.Squad] = improved.Kit;
                }

                if (result.Events.OfType<KitConsecrated>().FirstOrDefault() is { } consecrated)
                {
                    blessed[offer.Squad] = consecrated.Kit;
                }
            }
        }

        // The cards of the army show what it carries now.
        Selected = _session.View.ArmyFor(place) ?? Selected;
        Say(forged.Count + blessed.Count > 0 ? SmithText.Tell(_session.Content, _session.View.State.Players[_session.HumanPlayer].Faction, forged, blessed) : Text(refusal!));
        RefreshWorld();
        SeeWhatHappened(goesOn ? () => AskWhomToEquip(grip, by) : null);
    }

    /// <summary>One line in the list at the left while an army stands where workshops or a temple could do something for it, for the gold that the player has.</summary>
    private IEnumerable<TurnRow> Smiths()
    {
        PlayerView view = _session.View;
        foreach (Site site in _session.HumanPlaces.Where(site => view.MadeAt(site) != GearKinds.None || view.BlessingAt(site) > 0))
        {
            (EquipBy by, IReadOnlyList<KitOffer> paid) = UsualAt(site);
            int squads = paid.Count;
            if (squads > 0)
            {
                yield return new TurnRow(
                    TurnRowKind.Order,
                    $"Equip: {site.Name}",
                    $"{(squads == 1 ? "1 squad" : $"{squads} squads")} here could {(by == EquipBy.Temple ? "have their weapons and armour consecrated" : "get better weapons and armour")} for the gold that you have. They stay there for the rest of the turn. It can wait as long as you like.",
                    () =>
                    {
                        ShowPlace(site);
                        AskWhomToEquip();
                    });
            }
        }
    }

    /// <summary>
    /// What to build for better weapons and armour, for whoever has no workshop anywhere. It is the last of all goals, because an army
    /// can do without. Whoever has a goal of their own knows already what to build.
    /// </summary>
    private IEnumerable<TurnRow> SmithsToCome()
    {
        PlayerView view = _session.View;
        if (Goal is not null || _session.HumanPlaces.Any(site => view.MadeAt(site) != GearKinds.None)

            // Where the largest buildings fit in, the workshop can become the best. But one that is under way comes first.
            || _session.HumanPlaces.Where(site => view.BuildingsFor(site).Any(IsWorkshop))
                .MaxBy(site => (view.UnderWayAt(site).Any(IsWorkshop), view.PlaceOf(site).Ceiling)) is not { } town
            || (view.UnderWayAt(town).FirstOrDefault(IsWorkshop) ?? BestWorkshopFor(town)) is not { } first)
        {
            yield break;
        }

        // A workshop can need something else first, even if it extends no other building.
        BuildingDef next = WayText.Next(view, town, first);
        string? left = ConstructionText.LeftOf(view, town, next);

        yield return new TurnRow(
            TurnRowKind.Goal,
            "Better weapons and armour",
            $"The {first.Name} makes them for squads that stand in the same town.{(next == first ? string.Empty : $" The {next.Name} has to stand before the {first.Name}.")} The {next.Name} {(left is null ? $"costs {EffectText.Gold(next.Price)} gold and takes {ConstructionText.Turns(next.Turns)}" : $"is being built, {left}")}.\nA click opens the {_session.Content.Districts[next.District].Name} of {town.Name}.",
            () =>
            {
                OpenPlace(town);
                EnterTown();
                _townScreen.PointAt(next);
            })
        {
            Detail = left is null ? $"Build: {next.Name}" : $"{next.Name}: {left}",
        };
    }

    private static bool IsWorkshop(BuildingDef building) => building.Crafts is not null;

    /// <summary>The first workshop for whoever has none: the one that helps their largest army the most for what it costs, with everything that it still needs.</summary>
    private BuildingDef? BestWorkshopFor(Site town)
    {
        PlayerView view = _session.View;
        Squad[] squads = [.. _session.HumanArmies.MaxBy(army => view.WorthLeftOf(army.Squads))?.Squads ?? []];

        // Whatever is under way for one of them comes first, because the view plans nothing for that a second time.
        return view.BuildingsFor(town).FirstOrDefault(building => IsWorkshop(building) && view.Content.NeededFor(building, town.Buildings).Any(step => IsUnderWay(town, step)))
            ?? view.WorkshopPlansFor(town, squads).MaxBy(plan => plan.Value * 1000 / Math.Max(1, plan.Cost))?.Building
            ?? view.BuildingsFor(town).Where(IsWorkshop).MinBy(building => (building.Tier, building.Price));
    }

    /// <summary>For the plate where an army has come to a place of the player. Empty if neither a workshop nor a temple there can do anything for it.</summary>
    private string AboutSmiths(Site place)
    {
        PlayerView view = _session.View;
        (int blessing, int gold) = (view.BlessingAt(place), view.State.Players[_session.HumanPlayer].Gold);
        (EquipBy by, IReadOnlyList<KitOffer> paid) = UsualAt(place);
        string when = string.Empty;
        if (paid.Count == 0)
        {
            // Whoever has marched too far today can come back to it. Workshops or a temple of whom they can pay nothing are not worth a word.
            by = (IsForTomorrow(view.SmithOffersAt(place), CheapestStepOf) ? EquipBy.Workshops : 0) | (IsForTomorrow(view.TempleOffersAt(place), view.BlessingPriceOf) ? EquipBy.Temple : 0);
            when = " next turn";
        }

        (string Name, int Steps)[] workshops = SmithText.WorkshopsAt(view, place);
        return by switch
        {
            EquipBy.Workshops => workshops is [{ } only] ? $"The {only.Name} can equip your army{when}, up to +{only.Steps}" : $"{workshops.Length} workshops can equip your army{when}",
            EquipBy.Temple => $"The temple can consecrate weapons{when}, up to +{blessing}",
            EquipBy.Both => $"Workshops and temple can equip your army{when}",
            _ => string.Empty,
        };

        int CheapestStepOf(Squad squad) => Kit.Kinds.Where(kind => view.CraftAt(place, kind) > (squad.Kit?.StepsOf(kind) ?? 0) && GameContent.Uses(view.Content.Units[squad.Unit], kind))
            .Select(kind => view.StepPriceOf(squad, kind)).DefaultIfEmpty(int.MaxValue).Min();

        bool IsForTomorrow(IReadOnlyList<KitOffer> offers, Func<Squad, int> priceOf) => offers.Any(offer => offer.Refusal == "refusal.too-tired" && priceOf(offer.Squad) <= gold);
    }
}
