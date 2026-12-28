namespace Covenant.Core.Definitions;

/// <summary>
/// What it takes to study at a school. What each of them teaches says <see cref="BuildingDef.Studies"/>, and who can study what
/// <see cref="Campaigns.CampaignView.StudyAt"/>.
/// </summary>
/// <param name="First">Gold for the first rank of a skill.</param>
/// <param name="Next">Gold for every further rank.</param>
/// <param name="More">Gold that every rank costs in addition for each one that the same champion has studied before, whatever it was.</param>
/// <param name="Turns">How many turns one rank takes. The champion stays in the town for all of them.</param>
public sealed record StudyRules(int First = 150, int Next = 75, int More = 50, int Turns = 4);
