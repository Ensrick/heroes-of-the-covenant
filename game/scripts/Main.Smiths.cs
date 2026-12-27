using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

// How the player has the workshops and the Enchanter of a place equip the army that stands there. One click opens the window and another one
// equips everybody. Nothing has to be put on, sorted or repaired afterwards.
public partial class Main
{
    /// <summary>The most squads beside each other in their window.</summary>
    private const int EquipColumns = 3;

    /// <summary>What the infantry can fight with. The first is whatever everybody does already.</summary>
    private static readonly Grip?[] WaysToFight = [null, .. Enum.GetValues<Grip>()];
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

        // Whoever has done all that they can leaves the row of buttons. If the player has asked nobody else, the window begins anew.
        EquipWorker[] able = AbleAt(place, WaysToFight);
        EquipBy who = by is { } chosen && Array.Exists(able, worker => chosen.Includes(worker.Does)) ? chosen : UsualAt(place).By;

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
            _dialog.Ask($"Equip: {place.Name}", text, Nothing, WaysFor(place, offers, able, grip, who), columns, [], back);
            return;
        }

        // Everybody at once is what most players want, so it is the answer that Enter gives, and stays in sight below a long list.
        Action everybody = () => Equip(place, paid, grip, who, goesOn: false);
        string what = paid.Any(offer => offer.ForSmiths > 0) ? "Equip" : "Enchant";
        string whom = paid.Count == possible ? possible == 1 ? $"{what} 1 squad" : $"{what} all {possible} squads" : $"{what} {paid.Count} of {possible} squads";
        _dialog.Ask($"Equip: {place.Name}", text, Nothing, WaysFor(place, offers, able, grip, who), columns, [], ($"{whom}: {EffectText.Gold(paid.Sum(offer => offer.Price))} gold", everybody), back);
        _dialog.AnswerSideBySide();
        _dialog.AnswerByEnter(everybody);

        Choice Offer(KitOffer offer)
        {
            bool isTooDear = offer.Refusal is null && offer.Price > human.Gold;
            return new Choice(
                SmithText.Describe(campaign, place, offer, grip, who),
                offer.Refusal is null && !isTooDear ? () => Equip(place, [offer], grip, who, goesOn: true) : null,
                SmithText.Explain(campaign, place, offer, grip, who),
                PersonOf(content.Units[offer.Squad.Unit], _session.HumanPlayer, SmithText.KitFor(content, offer, grip), offer.Squad.Faith, SmithText.KitThen(content, offer, grip), IsLord(offer.Squad, _session.HumanPlayer)),
                IsTooDear: isTooDear);
        }
    }

    /// <summary>What some of those who work at a place can do for each squad of the army there.</summary>
    /// <param name="grip">See <see cref="CampaignView.SmithOfferFor"/>.</param>
    private IReadOnlyList<KitOffer> OffersOf(Site place, EquipBy by, Grip? grip = null) =>
        by.Kinds == GearKinds.None ? _session.View.EnchantOffersAt(place)
            : by.Enchants ? _session.View.EquipOffersAt(place, grip, by.Kinds)
            : _session.View.SmithOffersAt(place, grip, by.Kinds);

    /// <summary>Those who work at a place and can do something right now for somebody who stands there, whatever it costs.</summary>
    /// <param name="ways">What the infantry could fight with afterwards. One of them is enough.</param>
    private EquipWorker[] AbleAt(Site place, params Grip?[] ways) =>
        [.. SmithText.WorkersAt(_session.View, place).Where(worker => Array.Exists(ways, way => OffersOf(place, worker.Does, way).Any(offer => offer.Refusal is null)))];

    /// <summary>
    /// Who works for the army when nobody has chosen, and whom the player can pay them for: everybody, or only the workshops, or the first of
    /// them alone who would do something for the gold that there is.
    /// </summary>
    private (EquipBy By, IReadOnlyList<KitOffer> Paid) UsualAt(Site place)
    {
        PlayerView view = _session.View;
        foreach (EquipBy by in (EquipBy[])[EquipBy.Everybody, EquipBy.Workshops, .. SmithText.WorkersAt(view, place).Select(worker => worker.Does)])
        {
            if (CampaignView.Affordable(OffersOf(place, by), view.State.Players[_session.HumanPlayer].Gold) is { Count: > 0 } paid)
            {
                return (by, paid);
            }
        }

        return (EquipBy.Everybody, []);
    }

    /// <summary>Above the squads: who shall work for them, and what the infantry shall fight with. Null if there is nothing to choose.</summary>
    private VBoxContainer? WaysFor(Site place, KitOffer[] offers, EquipWorker[] able, Grip? grip, EquipBy by)
    {
        VBoxContainer column = new();
        foreach (HFlowContainer? row in (HFlowContainer?[])[WorkersFor(place, able, grip, by), GripsFor(place, offers, grip, by)])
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

    /// <summary>One button for each of those who can do something, for whoever does not want to pay for all of it. Null if there is no choice.</summary>
    private HFlowContainer? WorkersFor(Site place, EquipWorker[] able, Grip? grip, EquipBy by)
    {
        return able.Length < 2 ? null : RowOf("Equipped by:", able.Select(ButtonOf));

        Button ButtonOf(EquipWorker worker)
        {
            bool isAsked = by.Includes(worker.Does);
            bool isOnlyOne = isAsked && able.Count(other => by.Includes(other.Does)) == 1;
            Button button = Widgets.Toggle(worker.Name, () => AskWhomToEquip(grip, isOnlyOne ? by : isAsked ? by.Without(worker.Does) : by.With(worker.Does)));
            button.TooltipText = $"{SmithText.About(_session.View, place, worker)}\n{(isOnlyOne ? "Somebody has to work, so this one stays." : isAsked ? "A click leaves it out." : "A click has it work, too.")}";
            button.SetPressedNoSignal(isAsked);
            return button;
        }
    }

    /// <summary>Shields or both hands for whoever has that choice. Null if nobody here can change it now, or if nobody shall make weapons.</summary>
    private HFlowContainer? GripsFor(Site place, KitOffer[] offers, Grip? chosen, EquipBy by)
    {
        // A pack can let others choose as well.
        bool isInfantry = Array.TrueForAll(offers, offer => _session.Content.Units[offer.Squad.Unit] is { Arms.Hands: false } or { Role: UnitRole.Infantry });
        return Array.Exists(offers, offer => _session.Content.Units[offer.Squad.Unit].Arms!.Hands && Enum.GetValues<Grip>().Any(grip => _session.View.SmithOfferFor(offer.Squad, place, grip, by.Kinds).IsDrawn))
            ? RowOf(isInfantry ? "Infantry gets:" : "They get:", WaysToFight.Select(ButtonOf)) : null;

        Button ButtonOf(Grip? grip)
        {
            Button button = Widgets.Toggle(grip is { } way ? KitText.NameOf(way) : "As now", () => AskWhomToEquip(grip, by));
            button.TooltipText = isInfantry ? KitText.AboutGrips : KitText.AboutGripsOfOthers;
            button.SetPressedNoSignal(grip == chosen);
            return button;
        }
    }

    /// <summary>A few buttons beside each other after their name.</summary>
    private static HFlowContainer RowOf(string name, IEnumerable<Button> buttons)
    {
        HFlowContainer row = new() { Alignment = FlowContainer.AlignmentMode.Center };
        row.AddChild(new Label { Text = name, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter });
        foreach (Button button in buttons)
        {
            row.AddChild(button);
        }

        return row;
    }

    /// <param name="goesOn">Whether the window opens again, for whoever chooses one squad after the other.</param>
    private void Equip(Site place, IReadOnlyList<KitOffer> offers, Grip? grip, EquipBy by, bool goesOn)
    {
        string? refusal = null;
        (Dictionary<Squad, KitImproved> forged, Dictionary<Squad, KitEnchanted> enchanted) = ([], []);
        foreach (KitOffer offer in offers)
        {
            CampaignCommand[] orders =
            [
                .. offer.ForSmiths > 0 ? [new ForgeKit(place.Id, offer.Squad.Id, grip, by.Kinds)] : Array.Empty<CampaignCommand>(),
                .. offer.ForEnchanter > 0 ? [new EnchantKit(place.Id, offer.Squad.Id)] : Array.Empty<CampaignCommand>(),
            ];
            foreach (CommandResult result in orders.Select(_session.Execute))
            {
                refusal ??= result.Refusal;
                if (result.Events.OfType<KitImproved>().FirstOrDefault() is { } improved)
                {
                    forged[offer.Squad] = improved;
                }

                if (result.Events.OfType<KitEnchanted>().FirstOrDefault() is { } done)
                {
                    enchanted[offer.Squad] = done;
                }
            }
        }

        // The cards of the army show what it carries now.
        Selected = _session.View.ArmyFor(place) ?? Selected;
        Say(forged.Count + enchanted.Count > 0 ? SmithText.Tell(_session.Content, _session.View.State.Players[_session.HumanPlayer].Faction, forged, enchanted) : Text(refusal!));
        RefreshWorld();
        SeeWhatHappened(goesOn ? () => AskWhomToEquip(grip, by) : null);
    }

    /// <summary>One line in the list at the left while an army stands where workshops or an Enchanter could do something for it, for the gold that the player has.</summary>
    private IEnumerable<TurnRow> Smiths()
    {
        PlayerView view = _session.View;
        foreach (Site site in _session.HumanPlaces.Where(site => view.MadeAt(site) != GearKinds.None))
        {
            IReadOnlyList<KitOffer> paid = UsualAt(site).Paid;
            int squads = paid.Count;
            if (squads > 0)
            {
                yield return new TurnRow(
                    TurnRowKind.Order,
                    $"Equip: {site.Name}",
                    $"{(squads == 1 ? "1 squad" : $"{squads} squads")} here could {SmithText.Promise(view.Content, paid)} for the gold that you have. They stay there for the rest of the turn. It can wait as long as you like.",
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
            $"The {first.Name} makes them for squads that stand in the same town.{(next == first ? string.Empty : $" The {next.Name} has to stand before the {first.Name}.")} The {next.Name} {(left is null ? $"costs {EffectText.Gold(next.Price)} gold and takes {ConstructionText.Turns(next.Turns)}" : $"is being built, {left}")}.\n{(town.IsResting ? $"{DeedText.Damaged}\n" : string.Empty)}A click opens the {_session.Content.Districts[next.District].Name} of {town.Name}.",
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

    /// <summary>For the plate where an army has come to a place of the player. Empty if neither a workshop nor an Enchanter there can do anything for it.</summary>
    private string AboutSmiths(Site place)
    {
        PlayerView view = _session.View;
        int gold = view.State.Players[_session.HumanPlayer].Gold;
        (EquipBy by, IReadOnlyList<KitOffer> paid) = UsualAt(place);

        // Whoever has marched too far today can come back to it. Workshops or an Enchanter whom they cannot pay are not worth a word.
        bool isToday = paid.Count > 0;
        EquipWorker[] workers = [.. isToday ? AbleAt(place, WaysToFight[0]).Where(worker => by.Includes(worker.Does)) : SmithText.WorkersAt(view, place).Where(IsForTomorrow)];
        string when = isToday ? string.Empty : " next turn";
        return workers switch
        {
            [] => string.Empty,
            [{ Does.Enchants: true } enchanter] => $"The {enchanter.Name} can work for your army{when}, up to +{enchanter.Steps}",
            [{ } only] => $"The {only.Name} can equip your army{when}, up to +{only.Steps}",
            [{ } workshop, { Does.Enchants: true } enchanter] => $"{workshop.Name} and {enchanter.Name} can equip your army{when}",
            [.., { Does.Enchants: true } enchanter] => $"Workshops and {enchanter.Name} can equip your army{when}",
            _ => $"{workers.Length} workshops can equip your army{when}",
        };

        bool IsForTomorrow(EquipWorker worker) => OffersOf(place, worker.Does).Any(offer => offer.Refusal == "refusal.too-tired"
            && (worker.Does.Enchants ? view.EnchantPriceOf(offer.Squad, place) : CheapestStepOf(offer.Squad, worker.Does.Kinds)) <= gold);

        int CheapestStepOf(Squad squad, GearKinds kinds) => Kit.Kinds.Where(kind => kinds.Include(kind) && view.CraftAt(place, kind) > (squad.Kit?.StepsOf(kind) ?? 0) && GameContent.Uses(view.Content.Units[squad.Unit], kind))
            .Select(kind => view.StepPriceOf(squad, kind)).DefaultIfEmpty(int.MaxValue).Min();
    }
}
