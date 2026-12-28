using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

// How the player sends champions to a school, and what happens when somebody marches who studies there.
public partial class Main
{
    private Button _study = null!;

    /// <summary>
    /// The turn in which the list has told the player that a champion could study where they are, by the id of the champion, and 0 where they do
    /// not want to hear it. It tells them once for every visit.
    /// </summary>
    private readonly Dictionary<int, int> _toldToStudy = [];

    /// <summary>The button of a town. The first who could begin now comes first.</summary>
    private void AskWhoStudies()
    {
        if (Place is not { } place || _isWatching || _session.IsOver)
        {
            return;
        }

        List<Squad> students = [.. _session.View.StudentsAt(place)];
        if ((students.Find(squad => CanStudyNow(place, squad)) ?? students.Find(squad => squad.Study is null) ?? students.Find(_ => true)) is { } first)
        {
            AskWhatToStudy(place, first.Id);
        }
    }

    /// <param name="squad">Id of the champion, who stands there.</param>
    private void AskWhatToStudy(Site place, int squad)
    {
        PlayerView view = _session.View;
        List<Squad> students = [.. view.StudentsAt(place)];
        if (_isWatching || _session.IsOver || students.Find(student => student.Id == squad) is not { } champion || view.ArmyFor(place) is not { } army)
        {
            return;
        }

        int gold = view.State.Players[_session.HumanPlayer].Gold;
        Squad next = students[(students.IndexOf(champion) + 1) % students.Count];
        _dialog.Ask(
            $"{NameOf(champion)}, level {champion.Level}: choose what to study",
            StudyText.Introduce(view, place, champion),
            Nothing,
            [[.. view.StudiesAt(place, champion).Select(OfferOf)]],
            [.. next == champion ? Array.Empty<(string, Action)>() : [($"Next: {NameOf(next)}, level {next.Level}", () => AskWhatToStudy(place, next.Id))], ("Back", Nothing)]);

        // As for a new level: what brings this army nothing is less bright, and a click still works.
        Choice OfferOf(StudyOffer offer)
        {
            string text = StudyText.Offer(view, place, army, champion, offer, out bool helps);
            string about = SkillText.Explain(view, champion, offer.Skill, highest: offer.Rank);
            return offer.Refusal is { } reason
                ? new Choice(text, null, $"{about}\n{Text(reason)}", Look: reason switch
                {
                    "refusal.nothing-more" => ChoiceState.Done,
                    "refusal.needs-masters" => ChoiceState.Locked,
                    _ => ChoiceState.NotNow,
                })
                : offer.Price > gold ? new Choice(text, null, $"{about}\n{Text("refusal.no-gold")}", Look: ChoiceState.NotNow, IsTooDear: true)
                : new Choice(text, () => Study(place, champion, offer), about, Look: ChoiceState.NotNow, KeepsLook: !helps);
        }
    }

    private void Study(Site place, Squad champion, StudyOffer offer)
    {
        CommandResult result = _session.Execute(new StudySkill(place.Id, champion.Id, offer.Skill.Id));
        if (result.IsDone && Selected?.Squads.Exists(squad => squad.Id == champion.Id) == true)
        {
            // The others can go on without them.
            LeaveStudents();
        }

        RefreshWorld();
        Say(result.Events.OfType<StudyBegan>().FirstOrDefault() is { } began
            ? $"Your {NameOf(champion)} studies {offer.Skill.Name} {offer.Rank} at {place.Name} until turn {began.Until}, and stays there until then." : Text(result.Refusal!));
        SeeWhatHappened();
    }

    /// <summary>Those of the selected army who study stay behind unless the player takes them along.</summary>
    private void LeaveStudents() => _staying.UnionWith(Selected?.Squads.Where(squad => squad.Study is not null).Select(squad => squad.Id) ?? []);

    /// <summary>Nobody loses gold by a click that they did not mean, so the game asks before somebody marches who studies.</summary>
    /// <param name="march">What the player wanted.</param>
    /// <returns>Whether it asks. Otherwise nothing is lost, and the army can go.</returns>
    private bool AsksAboutStudies(Action march)
    {
        List<Squad> marching = Marching;
        if (!marching.Exists(squad => squad.Study is not null))
        {
            return false;
        }

        _dialog.Ask("Break off what they study?", StudyText.Lost(_session.View, marching), Nothing, ("Go on studying", Nothing), ("March", march));
        return true;
    }

    private bool CanStudyNow(Site place, Squad champion) =>
        _session.View.StudiesAt(place, champion).Any(offer => offer.Refusal is null && offer.Price <= _session.View.State.Players[_session.HumanPlayer].Gold);

    /// <summary>Who could study something where they are, and since when the player knows. Whoever leaves the place is new when they come back.</summary>
    /// <param name="turn">The turn in which the list tells of the new ones. 0 if it does not.</param>
    private void RemindToStudy(int turn)
    {
        Dictionary<int, Site> visits = [];
        foreach (Site site in _session.HumanPlaces)
        {
            foreach (Squad champion in _session.View.StudentsAt(site))
            {
                visits.Add(champion.Id, site);
                if (CanStudyNow(site, champion))
                {
                    _toldToStudy.TryAdd(champion.Id, turn);
                }
            }
        }

        foreach (int champion in _toldToStudy.Keys.Where(champion => !visits.ContainsKey(champion)).ToArray())
        {
            _toldToStudy.Remove(champion);
        }
    }

    /// <summary>The lines in the list at the left, one for each champion, and only in the turn in which they could begin for the first time.</summary>
    private IEnumerable<TurnRow> Studies()
    {
        RemindToStudy(_session.View.State.Turn);
        return from site in _session.HumanPlaces
               from champion in _session.View.StudentsAt(site)
               where _toldToStudy.GetValueOrDefault(champion.Id) == _session.View.State.Turn && CanStudyNow(site, champion)
               select new TurnRow(
                   TurnRowKind.Order,
                   $"Study: {NameOf(champion)}",
                   "They can learn something at the school here. It takes some turns, and you can also do so in a later one.",
                   () => ShowStudies(site, champion.Id),
                   () =>
                   {
                       _toldToStudy[champion.Id] = 0;
                       RefreshTurnList();
                   })
               {
                   Detail = $"At {site.Name}",
               };
    }

    private void ShowStudies(Site place, int squad)
    {
        ShowPlace(place);
        AskWhatToStudy(place, squad);
    }

    /// <param name="id">Of the place, which every player has seen who ever sent somebody there.</param>
    private Site SchoolNamed(string id) => _session.View.State.Sites.Single(site => site.Id == id);

    private void TellOfStudy(StudyFinished finished)
    {
        if (_session.View.ChampionsOf(_session.HumanPlayer).FirstOrDefault(champion => champion.Id == finished.Squad) is not { } champion)
        {
            return;
        }

        // They march with the others again.
        _staying.Remove(finished.Squad);
        Site site = SchoolNamed(finished.Site);
        string skill = $"{_session.Content.Skills[finished.Skill].Name} {finished.Rank}";
        _news.Add(new News($"Learned: {skill}", site.Position, $"{NameOf(champion)}, at {site.Name}")
        {
            Sentence = $"Your {NameOf(champion)} at {site.Name} knows {skill} now.",
            Open = () => ShowStudies(site, finished.Squad),
        });
    }

    /// <summary>The town has been lost, and the champion got away. Whoever dies or marches off on an order of the player is no news here.</summary>
    private void TellOfStudy(StudyEnded ended)
    {
        _staying.Remove(ended.Squad);
        if (_session.View.ChampionsOf(_session.HumanPlayer).FirstOrDefault(champion => champion.Id == ended.Squad) is { } champion)
        {
            _news.Add(new News($"Study lost: {_session.Content.Skills[ended.Skill].Name}", SchoolNamed(ended.Site).Position, $"{NameOf(champion)}, {EffectText.Gold(ended.Paid)} gold"));
        }
    }
}
