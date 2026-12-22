using Covenant.Core.Campaigns;
using Godot;

namespace Covenant.Game;

/// <param name="Squad">Its id.</param>
/// <param name="Figures">How many were alive.</param>
/// <param name="Health">All of theirs together.</param>
/// <param name="Hint">Shown while the mouse rests on the card.</param>
internal sealed record Fighter(int Squad, int Figures, int Health, SquadState State, string Hint);

/// <summary>One side of a battle as it was before the first blow, to compare with what is left at the end.</summary>
/// <param name="Name">How the player calls this side.</param>
internal sealed record Fighters(string Name, int Strength, IReadOnlyList<Fighter> Squads)
{
    /// <summary>The most cards beside each other.</summary>
    private const int Columns = 7;

    private int Figures => Squads.Sum(fighter => fighter.Figures);

    /// <summary>Who fights, before it begins.</summary>
    public Control Show() => Show($"{Name}, strength {Strength}", Squads.Select(fighter => (fighter.State, fighter.Hint)));

    /// <summary>What has become of them. Whoever has fallen lies in the dark, under a cross.</summary>
    /// <param name="left">What is left of the squads of both sides.</param>
    /// <param name="levels">The new levels of those who gained one.</param>
    public Control ShowWith(IReadOnlyDictionary<int, SquadLeft> left, IReadOnlyDictionary<int, int> levels)
    {
        int lost = Figures - Squads.Sum(fighter => left[fighter.Squad].Figures);
        string losses = lost == 0 ? "nobody fell" : lost < Figures ? $"{lost} of {Figures} fell" : lost == 1 ? "fallen" : $"all {Figures} fell";
        return Show($"{Name}, {losses}", Squads.Select(fighter =>
        {
            SquadLeft now = left[fighter.Squad];
            SquadState state = fighter.State with
            {
                Level = levels.GetValueOrDefault(now.Squad, fighter.State.Level),
                Figures = fighter.State.Figures > 0 ? now.Figures : 0,
                Health = fighter.State.Health * now.Health / fighter.Health,
            };
            string fate = now.Figures == 0 ? "\nHas fallen."
                : now.Figures < fighter.Figures ? $"\n{now.Figures} of {fighter.Figures} are left."
                : string.Empty;
            return (state, fighter.Hint + fate + (state.Level > fighter.State.Level ? $"\nHas reached level {state.Level}." : string.Empty));
        }));
    }

    private static VBoxContainer Show(string heading, IEnumerable<(SquadState State, string Hint)> squads)
    {
        GridContainer cards = new() { Columns = Columns };
        foreach ((SquadState state, string hint) in squads)
        {
            SquadCard card = new(isChoice: false, isLarge: true) { TooltipText = hint };
            card.Show(state);
            cards.AddChild(card);
        }

        VBoxContainer side = new();
        side.AddChild(new Label { Text = heading });
        side.AddChild(cards);
        return side;
    }
}
