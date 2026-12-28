using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <content>Those who come in while the battle goes on, where only so many squads of each side fight at once.</content>
public partial class BattleView
{
    /// <summary>The view opens in this time for somebody who comes in at the edge of the field, in seconds of the player.</summary>
    private const float OpeningSeconds = 1.5f;
    private float _sinceArrival = OpeningSeconds;

    /// <summary>Whether a content pack has pictures of somebody who still waits.</summary>
    private bool HasSpritesInReserve => ((int[])[Battle.Attacker, Battle.Defender]).Any(side => Battle.Waiting(side).Any(squad => PicturesOf(squad.Unit, side, squad.SquadId) is not null));

    /// <summary>Puts a new squad on the field. Its figures come after all others, as they do in the battle.</summary>
    private void Welcome(BattleSquad squad)
    {
        // Whoever leads everybody goes on leading everybody.
        if (squad.Side == Side && Battle.Squads.All(friend => friend == squad || friend.Side != Side || !friend.IsActive || _selected.Contains(friend.Index)))
        {
            _selected.Add(squad.Index);
        }

        BattleActor[] actors = [.. squad.Figures.Select(ActorOf)];
        Vector2[] places = [.. squad.Figures.Select(figure => _turn.TileOf(figure.Position))];
        _previous = [.. _previous, .. squad.Figures.Select(figure => figure.Position)];
        _healthBefore = [.. _healthBefore, .. squad.Figures.Select(figure => figure.Health)];
        _actors = [.. _actors, .. actors];
        _places = [.. _places, .. places];
        _crowd.Add(squad.Side, (float)squad.Unit.Radius / BattlePoint.Tile, places);
        foreach (SpritePlayer sprite in actors.Select(actor => actor.Sprite).OfType<SpritePlayer>())
        {
            _sprites?.Prepare(sprite);
        }

        PrepareToPart(actors);
        _sinceArrival = 0;
        _effects.Tell(squad, _turn.TileOf(squad.Centre), "Reinforcements", Colors.White);
        if (squad.Side == Side)
        {
            Sound(SoundCue.March, squad);
        }
    }

    /// <summary>The view gives way at once when somebody walks out of it. For somebody who is suddenly there it opens without a jerk.</summary>
    private Rect2 Opened(Rect2 shown, Rect2 wanted, float seconds)
    {
        _sinceArrival += seconds;
        if (_sinceArrival >= OpeningSeconds)
        {
            return wanted;
        }

        float part = 1 - MathF.Exp(-4 * seconds);
        Vector2 start = shown.Position.Lerp(wanted.Position, part);
        return new Rect2(start, shown.End.Lerp(wanted.End, part) - start);
    }

    private BattleActor ActorOf(BattleFigure figure)
    {
        BattleSquad squad = Battle.SquadOf(figure.Id);
        Squad? known = Known.GetValueOrDefault(squad.SquadId);
        FactionDef? faction = Session.FactionOf(OwnerOf(squad.Side));
        LookDef look = Session.Content.LookOf(squad.Unit, faction, known?.Kit, known?.Faith);
        UnitPictures? pictures = PicturesOf(squad.Unit, squad.Side, squad.SquadId);
        return new BattleActor(figure, squad, _turn.TileOf(figure.Position), _turn.FacingOf(squad.Side), look, pictures)
        {
            Parted = pictures is { } rider && look.LeavesMount ? Session.Content.RiderlessOf(rider, faction) : null,
        };
    }

    /// <summary>What everybody here is called, by the ids of their squads. The campaign knows it, see <see cref="CampaignView.TitleOf(Squad, int, Site)"/>.</summary>
    public IReadOnlyDictionary<int, string> Titles { get; set; } = new Dictionary<int, string>();

    /// <summary>What somebody is called who fights here.</summary>
    internal string TitleOf(BattleSquad squad) => Titles.GetValueOrDefault(squad.SquadId, squad.Unit.Name);

    /// <summary>The same for somebody who still waits.</summary>
    internal string TitleOf(SquadSetup squad) => Titles.GetValueOrDefault(squad.SquadId, squad.Unit.Name);

    /// <summary>Everybody keeps them until the battle ends. So whoever led a side when it began falls as its lord.</summary>
    private UnitPictures? PicturesOf(UnitDef unit, int side, int squad) =>
        Session.Content.PicturesOf(unit, Session.FactionOf(OwnerOf(side)), Known.GetValueOrDefault(squad)?.Kit, IsLord(side, squad));
}
