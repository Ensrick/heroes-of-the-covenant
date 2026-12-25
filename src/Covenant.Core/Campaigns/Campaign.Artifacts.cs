using Covenant.Core.Definitions;
using Covenant.Core.Numerics;

namespace Covenant.Core.Campaigns;

/// <summary>Who takes artifacts, and what becomes of them when their bearer falls.</summary>
public sealed partial class Campaign
{
    /// <summary>
    /// Puts one artifact into every dangerous lair, as long as there are any left that no merchant carries. Which one goes where
    /// is drawn by lot.
    /// </summary>
    public void HideArtifacts()
    {
        Rng dice = Rng.ForPurpose(State.Seed, "artifacts");
        List<string> artifacts = [.. Content.Artifacts.Keys.Where(id => !State.Travellers.Exists(traveller => traveller.Artifact == id)).Order(StringComparer.Ordinal)];
        List<Site> lairs = State.Sites.FindAll(site => site.Guards.Count > 0 && CanHoldArtifact(site));
        while (artifacts.Count > 0 && lairs.Count > 0)
        {
            (int artifact, int lair) = (dice.Next(artifacts.Count), dice.Next(lairs.Count));
            State.Artifacts.Add(new Artifact { Id = artifacts[artifact], Site = lairs[lair].Id });
            artifacts.RemoveAt(artifact);
            lairs.RemoveAt(lair);
        }
    }

    /// <summary>A champion takes what lies at the site where their army is. For everyone else it stays there.</summary>
    private void TakeArtifacts(Army army)
    {
        if (SiteAt(army.Position) is { } site)
        {
            Give(State.Artifacts.Where(artifact => artifact.Site == site.Id), army);
        }
    }

    /// <summary>
    /// What the fallen carried goes to a champion of the victor. Without one it is lost, until a lair has it again. Only where their own
    /// side holds the field do their things stay with them, and come back when they do.
    /// </summary>
    /// <param name="robbed">Everybody who fought on a side that does not hold the field.</param>
    private void Inherit(Army? victor, IReadOnlyCollection<Squad> robbed)
    {
        HashSet<int> keepers = [.. State.Armies.SelectMany(army => army.Squads).Concat(State.Players.SelectMany(player => player.Fallen).Select(fallen => fallen.Hero)
            .Except(robbed)).Select(squad => squad.Id)];
        List<Artifact> left = State.Artifacts.FindAll(artifact => artifact.Bearer is { } bearer && !keepers.Contains(bearer));
        left.ForEach(artifact => artifact.Bearer = null);
        if (victor is not null)
        {
            Give(left, victor);
        }
    }

    /// <summary>The first champion takes everything, but for what only gives mana. The first one who casts takes that, if there is one.</summary>
    private void Give(IEnumerable<Artifact> artifacts, Army army)
    {
        if (army.Squads.Find(squad => Content.Units[squad.Unit].Role == UnitRole.Champion) is not { } first)
        {
            return;
        }

        Squad? caster = army.Squads.Find(squad => Content.Units[squad.Unit] is { Role: UnitRole.Champion, Mana: > 0 });
        foreach (Artifact artifact in artifacts)
        {
            Squad champion = caster is not null && CasterLots.IsForCasters(Content.Artifacts[artifact.Id]) ? caster : first;
            artifact.Site = null;
            artifact.Bearer = champion.Id;
            _events.Add(new ArtifactTaken(army.Owner, artifact.Id, champion.Id));
        }
    }
}
