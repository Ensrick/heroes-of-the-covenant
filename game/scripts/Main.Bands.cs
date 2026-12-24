using Covenant.Core.Campaigns;
using Covenant.Core.World;

namespace Covenant.Game;

// How the player learns of bands that belong to nobody. They move last, so without a word nobody would notice that one has come.
public partial class Main
{
    /// <summary>The bands of which the player has been told. Not even a save knows them, so after loading one they hear of each once more.</summary>
    private readonly HashSet<int> _sighted = [];

    /// <summary>News of bands in sight of which the player has not heard yet: the closest ones, and not many in one turn.</summary>
    private News[] BandsInSight()
    {
        const int Most = 2;
        PlayerView view = _session.View;
        GridPoint[] ours = [.. _session.HumanArmies.Select(army => army.Position), .. _session.HumanPlaces.Select(site => site.Position)];
        Army[] bands =
        [
            .. view.State.Armies.Where(army => army.Owner == Player.Nobody && !_sighted.Contains(army.Id))
                .OrderBy(band => ours.Select(point => view.Map.Grid.Distance(point, band.Position)).DefaultIfEmpty().Min()).ThenBy(band => band.Id).Take(Most),
        ];
        _sighted.UnionWith(bands.Select(band => band.Id));
        return
        [
            .. bands.Select((band, number) => new News(ThemeText.InSight(_session, band), band.Position, $"strength {view.StrengthOf(band.Squads)}")
            {
                // The top line is full of other things, so only the closest one speaks there. The others do when the player looks at them. With
                // the largest text all of them do, because a long message would leave no room for the list below it.
                Sentence = ThemeText.Sighted(_session, band, hasLine: number == 0 && !_dialog.IsCrowded),
                Open = () =>
                {
                    _world.Show(band.Position);
                    Say(ThemeText.About(_session, band));
                },
            }),
        ];
    }

    /// <summary>The player has lost a place, to a rival or to a band that stays there now.</summary>
    private News TakenBy(int owner, Site place)
    {
        string taken = $"{_session.NameOf(owner)} took {place.Name}";
        string band = ThemeText.TakenBy(_session.Content, place, _session.NameOf(owner));
        return band.Length == 0 ? new News($"{taken}.", place.Position) : new News(taken, place.Position, band) { Sentence = $"{taken}: {band}." };
    }

    /// <summary>Why an army did not go on, although it could.</summary>
    private string Explain(ArmyHalted halted)
    {
        if (_session.View.ArmyAt(halted.Sighted) is not { } army)
        {
            return $"Your army has stopped. The guards are stronger than you knew, strength {_session.View.StrengthOf(_session.View.DefendersAt(halted.Sighted))}.";
        }

        _sighted.Add(army.Id);
        return $"Your army has stopped. {ThemeText.Sighted(_session, army)}";
    }
}
