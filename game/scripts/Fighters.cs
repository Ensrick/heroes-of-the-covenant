using Covenant.Core.Campaigns;
using Godot;

namespace Covenant.Game;

/// <param name="Before">What there was of it before the battle.</param>
/// <param name="Show">What its card shows for so many of them, and what it says while the mouse rests on it.</param>
internal sealed record Fighter(SquadLeft Before, Func<SquadLeft, (SquadState State, string Hint)> Show);

/// <summary>One side of a battle as it was before the first blow, to compare with what is left at the end.</summary>
/// <param name="Name">How the player calls this side.</param>
internal sealed record Fighters(string Name, int Strength, IReadOnlyList<Fighter> Squads)
{
    /// <summary>The most cards beside each other.</summary>
    private const int Columns = 7;

    /// <summary>Who fights, before it begins.</summary>
    public Control Show() => Show($"{Name}: strength {Strength}", Squads.Select(fighter => fighter.Show(fighter.Before)));

    /// <summary>What has become of them. Whoever is lost lies in the dark, under a cross.</summary>
    /// <param name="left">What is left of the squads of both sides.</param>
    /// <param name="strength">How strong the side is now, or null when nobody is left of whom the player knows that.</param>
    /// <param name="learned">What the battle has taught a squad, to go on after everything else about it.</param>
    public Control ShowWith(IReadOnlyDictionary<int, SquadLeft> left, int? strength, Func<SquadLeft, string> learned)
    {
        // Not all of the lost have fallen. Guards who leave the field are gone as well.
        int all = Squads.Sum(fighter => fighter.Before.Figures);
        int lost = all - Squads.Sum(fighter => left[fighter.Before.Squad].Figures);
        string losses = lost == 0 ? "no losses" : lost < all ? $"{lost} of {all} lost" : all == 1 ? "lost" : $"all {all} lost";
        return Show($"{Name}: {losses}{(strength is { } now ? $". Strength {Strength}, now {now}" : string.Empty)}", Squads.Select(fighter =>
        {
            SquadLeft end = left[fighter.Before.Squad];
            (SquadState state, string hint) = fighter.Show(end.Figures == 0 ? fighter.Before with { Figures = 0, Health = 0, Mana = 0 } : end);
            return (state, hint + (HasRisen(fighter, end) ? $"\nHas reached level {end.Level}" : string.Empty) + learned(end));
        }));
    }

    /// <summary>How many of the squads that are left have gained a level.</summary>
    public int RisenWith(IReadOnlyDictionary<int, SquadLeft> left) => Squads.Count(fighter => HasRisen(fighter, left[fighter.Before.Squad]));

    private static bool HasRisen(Fighter fighter, SquadLeft now) => now.Figures > 0 && now.Level > fighter.Before.Level;

    /// <summary>Cards below a heading. Those of a large army scroll, so that both sides are in sight at once.</summary>
    public static VBoxContainer Show(string heading, IEnumerable<(SquadState State, string Hint)> squads)
    {
        GridContainer cards = new() { Columns = Columns };
        foreach ((SquadState state, string hint) in squads)
        {
            SquadCard card = new(isChoice: false, isLarge: true) { TooltipText = hint };
            card.Show(state);
            cards.AddChild(card);
        }

        Control list = cards;
        if (CardRows.AreLong(cards.GetChildCount(), Columns))
        {
            ScrollContainer scroll = CardRows.Of(cards);
            CardRows.Fit(scroll, cards.GetChildCount(), Columns, height: 72);
            list = scroll;
        }

        VBoxContainer side = new();
        side.AddChild(new Label { Text = heading, AutowrapMode = TextServer.AutowrapMode.WordSmart });
        side.AddChild(list);
        return side;
    }
}
