using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Game;

/// <summary>Says in words what champions can steal and damage at places of others, how likely it works, and what has come of it.</summary>
internal static class DeedText
{
    /// <summary>Why nothing else can be done at a place of the player in this turn.</summary>
    public const string Damaged = "This place is damaged. Nobody joins or builds here today.";

    /// <summary>Like "3 in 4". Where no small numbers say it, it is a percentage.</summary>
    public static string Odds(int basisPoints)
    {
        const int MostOutOf = 10;
        int outOf = Enumerable.Range(2, MostOutOf - 1).FirstOrDefault(all => basisPoints * all % FixedMath.Whole == 0);
        return outOf == 0 || basisPoints >= FixedMath.Whole ? $"{basisPoints / 100}%" : $"{basisPoints * outOf / FixedMath.Whole} in {outOf}";
    }

    /// <summary>How likely it works, what counts, and what the champion risks.</summary>
    public static string Describe(PlayerView view, DeedOffer offer, DeedRules rules)
    {
        string[] harder = [.. offer.Hurdles.Select(hurdle => hurdle switch
        {
            DeedHurdle.Town => "it is a town",
            DeedHurdle.StrongLair => "this lair is well guarded",
            DeedHurdle.StealthyGuards => "somebody there watches as quietly as they walk",
            _ => "others are with them",
        })];
        string[] easier = [.. rules.EasierAt.Where(level => level > offer.Squad.Level).Select(level => $"level {level}")];
        string[] sentences =
        [
            $"The odds are {Odds(offer.Odds)}.",
            harder.Length > 0 ? $"It is harder because {EffectText.Listed(harder)}." : string.Empty,
            easier.Length > 0 && offer.Odds < rules.Odds[0] ? $"{Capitalized(EffectText.Listed(easier))} {(easier.Length == 1 ? "makes" : "make")} it easier." : string.Empty,
            view.IsInSight(offer.Site.Position) ? string.Empty : "Guards whom you do not see can make it harder.",
            $"If somebody catches them, they lose {AbilityText.Part(rules.Harm)} of their health.",
            $"Afterwards they cannot walk on today, and {(offer.Site.Owner == Player.Nobody ? "those who live there are" : "the whole realm is")} on watch for {Turns(rules.Watch)}.",
        ];
        return string.Join(' ', sentences.Where(sentence => sentence.Length > 0));
    }

    /// <summary>What it is called on its button, and in small letters what comes of it.</summary>
    public static string Name(DeedOffer offer, DeedRules rules) =>
        offer.Ability.Deed == DeedKind.Sabotage ? $"{offer.Ability.Name}\nfor {Turns(rules.SabotagedTurns)} nothing but food"
        : offer.Gold is { } gold ? $"{offer.Ability.Name} {EffectText.Gold(gold)} gold\nwhat it makes in {Turns(rules.StolenTurns)}"
        : $"{offer.Ability.Name} {AbilityText.Part(rules.LairShare)} of the gold\n{EffectText.Gold(rules.LairMost)} at most, and only once";

    /// <summary>The same in whole sentences, for the mouse.</summary>
    public static string Explain(DeedOffer offer, DeedRules rules) =>
        offer.Ability.Deed == DeedKind.Sabotage ? $"For {Turns(rules.SabotagedTurns)} {offer.Site.Name} makes nothing but food, nobody joins there and nothing is built."
        : offer.Gold is not null ? $"That is what the place itself makes in {Turns(rules.StolenTurns)}, with goods at one gold each. Its owner loses it, as far as they have it."
        : "Nobody can see from outside how much that is. The rest stays there for whoever fights for it. It does not work again until others live there.";

    /// <summary>What the player hears at once of what a champion of theirs has done.</summary>
    public static string Report(DeedDone done, DeedKind deed, string champion, string place, DeedRules rules) =>
        done.IsCaught ? $"Your {champion} was caught at {place} and has lost {AbilityText.Part(rules.Harm)} of their health."
        : deed == DeedKind.Steal ? $"Your {champion} brings {EffectText.Gold(done.Gold)} gold from {place}."
        : $"{place} makes nothing but food for {Turns(rules.SabotagedTurns)}.";

    /// <summary>What the owner of a place hears at the beginning of their turn. They only learn who it was if somebody was caught.</summary>
    /// <param name="who">Like "A Rogue of Chaos".</param>
    /// <returns>What the list has room for, in two lines, and all of it in whole sentences.</returns>
    public static (string Text, string Detail, string Whole) News(DeedDone done, DeedKind deed, string who, string place, DeedRules rules)
    {
        string onWatch = $"on watch for {Turns(rules.Watch)}";
        string watch = $"Everybody is {onWatch}.";
        return done.IsCaught ? ($"Caught at {place}", $"{who}, {onWatch}", $"{who} was caught at {place}. {watch}")
            : deed == DeedKind.Sabotage ? ($"Damaged: {place}", $"nothing but food for {Turns(rules.SabotagedTurns)}",
                $"Somebody has damaged {place}. It makes nothing but food for {Turns(rules.SabotagedTurns)}, and nobody joins there. {watch}")
            : done.Lost > 0 ? ($"Stolen from {place}", $"{EffectText.Gold(done.Lost)} gold, {onWatch}", $"Somebody has stolen {EffectText.Gold(done.Lost)} gold at {place}. {watch}")
            : ($"Thief at {place}", $"you had no gold, {onWatch}", $"A thief came to {place}, but you had no gold. {watch}");
    }

    /// <summary>
    /// What the owner of a place can do about it now. Whoever has done something there cannot walk on in that turn, so they are still
    /// close when the owner reads this, whether anybody caught them or not.
    /// </summary>
    public static string WhatHelps(DeedRules rules) =>
        $"Whoever did it cannot walk on before their next turn, and is still within {EffectText.Distance(rules.Reach)} of it. Guards who are hard to see make it harder the next time.";

    /// <summary>For the button that pillages or razes a place: what it brings, and in the second line for how long the place suffers from it.</summary>
    public static string Way(string name, int gold, int turns) => $"{name}{(gold > 0 ? $": {EffectText.Gold(gold)} gold" : string.Empty)}\n{Turns(turns)} to repair";

    /// <summary>What has come of it.</summary>
    public static string Report(PlaceSacked sacked, string place) =>
        $"You have {(sacked.IsRazed ? "razed" : "pillaged")} {place}{(sacked.Gold > 0 ? $" and taken {EffectText.Gold(sacked.Gold)} gold" : string.Empty)}. It takes {Turns(sacked.Turns)} to repair it.";

    /// <summary>What the owner of a place hears of raiders, in the same three parts.</summary>
    public static (string Text, string Detail, string Whole) News(PlaceRaided raided, string place)
    {
        string gold = raided.Gold > 0 ? $"{EffectText.Gold(raided.Gold)} gold" : "no gold";
        return ($"{(raided.IsRazed ? "Razed" : "Pillaged")}: {place}", $"{gold} lost, {Turns(raided.Turns)} to repair",
            $"Raiders have {(raided.IsRazed ? "razed" : "pillaged")} {place} and taken {gold}. It takes {Turns(raided.Turns)} to repair it. Whoever beats them on their way home gets what they carry.");
    }

    /// <summary>What a deed or a raid has left at a place, one line each.</summary>
    /// <param name="isOld">Whether the player remembers the place from an earlier turn.</param>
    public static IEnumerable<string> AboutPlace(PlayerView view, Site site, bool isOld)
    {
        if (site is { Rests: > 0 } or { Ruins: > 0 } && !isOld)
        {
            int left = view.DamagedFor(site);
            yield return $"Damaged: {(site.Ruins > 0 && view.PlaceOf(site).Raw is not null ? "nothing comes from here" : "it makes nothing but food, and nobody joins or builds here")}. {(left == 1 ? "1 turn" : $"{left} turns")} to go.";
        }
        else if (site.IsResting)
        {
            yield return "Damaged: nobody joins or builds here until next turn.";
        }

        // Who holds a place is on watch everywhere, but that is news only where the player could do a deed.
        if (site.IsRobbed)
        {
            yield return "Somebody has already stolen from here.";
        }
        else if (view.IsForDeeds(site, view.Viewer) && view.IsOnWatch(site))
        {
            yield return $"On watch until turn {view.WatchedUntil(site) - 1}. No deed can be done here.";
        }
    }

    /// <summary>Why a champion cannot do it now. Null for what others are refused for as well.</summary>
    public static string? WhyNot(string refusal, DeedRules rules) => refusal switch
    {
        "refusal.no-deed" => "Nobody there can do that.",
        "refusal.no-deed-here" => "That can only be done at places of rivals, and stealing also at lairs.",
        "refusal.too-far-for-deed" => $"They have to be within {EffectText.Distance(rules.Reach)} of the place.",
        "refusal.on-watch" => "Everybody there is on watch. Wait until that is over.",
        "refusal.nothing-to-take" => "There is nothing to steal here.",
        "refusal.too-tired" => $"They have marched too far today. It takes {EffectText.Distance(rules.Movement)} of their march.",
        "refusal.too-hurt" => $"They are hurt too badly. It takes more than {AbilityText.Part(rules.Harm)} of their health.",
        _ => null,
    };

    /// <summary>Why nobody more joins at a place of the player in this turn.</summary>
    public static string WhyNoRecruits(Site site) => site.IsResting ? Damaged : "More recruits come next turn.";

    /// <summary>What an ability of this kind does, in whole sentences.</summary>
    public static string Describe(DeedKind deed, DeedRules rules) =>
        (deed == DeedKind.Steal ? $"Takes what a place of a rival makes in {Turns(rules.StolenTurns)}, in gold, or {AbilityText.Part(rules.LairShare)} of the gold in a lair, {EffectText.Gold(rules.LairMost)} at most."
            : $"For {Turns(rules.SabotagedTurns)} a place of a rival makes nothing but food, and nobody joins or builds there.")
        + $" Within {EffectText.Distance(rules.Reach)} of it, with {EffectText.Distance(rules.Movement)} of the march left.";

    private static string Turns(int turns) => turns == 1 ? "a turn" : $"{turns} turns";

    private static string Capitalized(string text) => char.ToUpperInvariant(text[0]) + text[1..];
}
