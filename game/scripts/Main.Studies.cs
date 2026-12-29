using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

// How the player sends champions to a school, and what happens when somebody marches who studies there.
public partial class Main
{
    private Button _study = null!;

    /// <summary>
    /// The turn in which the list has told the player that a champion could study where they are, or take a path, by the id of the champion, and 0
    /// where they do not want to hear it. It tells them of each once for every visit.
    /// </summary>
    private readonly Dictionary<(int Champion, bool IsPath), int> _toldToStudy = [];

    /// <summary>The button of a town. The first who could begin now comes first.</summary>
    private void AskWhoStudies()
    {
        if (Place is not { } place || _isWatching || _session.IsOver)
        {
            return;
        }

        List<Squad> students = [.. StudyText.LearnersAt(_session.View, place)];
        if ((students.Find(squad => CanStudyNow(place, squad) || CanTakePathNow(place, squad)) ?? students.Find(squad => squad.Study is null) ?? students.Find(_ => true)) is { } first)
        {
            AskWhatToStudy(place, first.Id);
        }
    }

    /// <param name="squad">Id of the champion, who stands there.</param>
    private void AskWhatToStudy(Site place, int squad)
    {
        PlayerView view = _session.View;
        List<Squad> students = [.. StudyText.LearnersAt(view, place)];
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
            [.. ((Choice[][])[[.. view.StudiesAt(place, champion).Select(OfferOf)], [.. view.PathsAt(place, champion).Select(PathOf)]]).Where(row => row.Length > 0)],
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

        Choice PathOf(PathOffer offer)
        {
            string text = PathText.Offer(view, place, champion, offer);
            string about = PathText.Explain(view, place, offer.Path, _dialog.IsCrowded);
            return offer.Refusal is { } reason ? new Choice(text, null, $"{about}\n{WhyNoPath(reason)}", Look: ChoiceState.NotNow)
                : offer.Price > gold ? new Choice(text, null, $"{about}\n{Text("refusal.no-gold")}", Look: ChoiceState.NotNow, IsTooDear: true)
                : new Choice(text, () => TakePath(place, champion, offer), about, Look: ChoiceState.NotNow);
        }
    }

    private void Study(Site place, Squad champion, StudyOffer offer)
    {
        CommandResult result = _session.Execute(new StudySkill(place.Id, champion.Id, offer.Skill.Id));
        AfterLesson(result, champion, result.Events.OfType<StudyBegan>().FirstOrDefault() is { } began
            ? $"Your {NameOf(champion)} studies {offer.Skill.Name} {offer.Rank} at {place.Name} until turn {began.Until}, and stays there until then." : Text(result.Refusal!));
    }

    private void TakePath(Site place, Squad champion, PathOffer offer)
    {
        CommandResult result = _session.Execute(new TakePath(place.Id, champion.Id, offer.Path.Id));
        AfterLesson(result, champion, result.Events.OfType<PathBegan>().FirstOrDefault() is { } began
            ? $"Your {NameOf(champion)} learns the path of {PathText.Small(offer.Path.Name)} at {place.Name}. That takes until turn {began.Until}, and they stay there until then."
            : WhyNoPath(result.Refusal!));
    }

    private string WhyNoPath(string refusal) => PathText.WhyNot(refusal, _session.Content.Rules.Paths) ?? Text(refusal);

    /// <param name="said">What the player hears about it.</param>
    private void AfterLesson(CommandResult result, Squad champion, string said)
    {
        if (result.IsDone && Selected?.Squads.Exists(squad => squad.Id == champion.Id) == true)
        {
            // The others can go on without them.
            LeaveStudents();
        }

        RefreshWorld();
        Say(said);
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

    private bool CanTakePathNow(Site place, Squad champion) =>
        _session.View.PathsAt(place, champion).Any(offer => offer.Refusal is null && offer.Price <= _session.View.State.Players[_session.HumanPlayer].Gold);

    /// <summary>Who could study something where they are or take a path, and since when the player knows. Whoever leaves the place is new when they come back.</summary>
    /// <param name="turn">The turn in which the list tells of the new ones. 0 if it does not.</param>
    private void RemindToStudy(int turn)
    {
        Dictionary<int, Site> visits = [];
        foreach (Site site in _session.HumanPlaces)
        {
            foreach (Squad champion in StudyText.LearnersAt(_session.View, site))
            {
                visits.Add(champion.Id, site);
                if (CanStudyNow(site, champion))
                {
                    _toldToStudy.TryAdd((champion.Id, false), turn);
                }

                if (CanTakePathNow(site, champion))
                {
                    _toldToStudy.TryAdd((champion.Id, true), turn);
                }
            }
        }

        foreach ((int Champion, bool IsPath) told in _toldToStudy.Keys.Where(told => !visits.ContainsKey(told.Champion)).ToArray())
        {
            _toldToStudy.Remove(told);
        }
    }

    /// <summary>
    /// The lines in the list at the left, one for each champion who could study and one for each who could take a path, and only in the turn in
    /// which they could begin for the first time.
    /// </summary>
    private IEnumerable<TurnRow> Studies()
    {
        RemindToStudy(_session.View.State.Turn);
        return from site in _session.HumanPlaces
               from champion in StudyText.LearnersAt(_session.View, site)
               from isPath in (bool[])[true, false]
               where _toldToStudy.GetValueOrDefault((champion.Id, isPath)) == _session.View.State.Turn && (isPath ? CanTakePathNow(site, champion) : CanStudyNow(site, champion))
               select new TurnRow(
                   TurnRowKind.Order,
                   $"{(isPath ? "Path" : "Study")}: {NameOf(champion)}",
                   isPath ? "They can take a path here and learn more than others of their kind. Everybody takes one at most, so you can also wait."
                       : "They can learn something at the school here. It takes some turns, and you can also do so in a later one.",
                   () => ShowStudies(site, champion.Id),
                   () =>
                   {
                       _toldToStudy[(champion.Id, isPath)] = 0;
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

    private void TellOfPath(PathTaken taken)
    {
        if (_session.View.ChampionsOf(_session.HumanPlayer).FirstOrDefault(champion => champion.Id == taken.Squad) is not { } champion)
        {
            return;
        }

        _staying.Remove(taken.Squad);
        (Site site, string path) = (SchoolNamed(taken.Site), _session.Content.Paths[taken.Path].Name);
        _news.Add(new News($"Path: {path}", site.Position, $"{NameOf(champion)}, at {site.Name}")
        {
            Sentence = $"Your {NameOf(champion)} at {site.Name} is {PathText.Small(path)} now.",
        });
    }

    /// <summary>An academy teaches more, and those who are on the path know it wherever they are.</summary>
    private void TellOfPath(PathGrew grown)
    {
        if (_session.HumanArmies.FirstOrDefault(army => army.Squads.Exists(squad => squad.Id == grown.Squad)) is { } army)
        {
            PathDef path = _session.Content.Paths[grown.Path];
            _news.Add(new News($"Learned: {PathText.Gives(_session.Content, path.Steps[grown.Steps - 1])}", army.Position, $"{NameOf(army.Squads.Single(squad => squad.Id == grown.Squad))}, {PathText.Small(path.Name)}"));
        }
    }

    /// <summary>As for a study that is lost.</summary>
    private void TellOfPath(PathEnded ended)
    {
        _staying.Remove(ended.Squad);
        if (_session.View.ChampionsOf(_session.HumanPlayer).FirstOrDefault(champion => champion.Id == ended.Squad) is { } champion)
        {
            _news.Add(new News($"Path lost: {_session.Content.Paths[ended.Path].Name}", SchoolNamed(ended.Site).Position, $"{NameOf(champion)}, {EffectText.Gold(ended.Paid)} gold"));
        }
    }
}
