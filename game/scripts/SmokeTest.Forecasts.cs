using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Covenant.Core.World;
using Godot;

namespace Covenant.Game;

/// <summary>What the game says about a battle before and after it.</summary>
internal sealed partial class SmokeTest
{
    /// <summary>The swords on the map and the words on the plates come from the same captains.</summary>
    private void CheckSignsAgree()
    {
        PlayerView view = main.World.Session.View;
        int guarded = 0;
        foreach (Site site in view.State.Sites)
        {
            Danger danger = main.World.DangerAt(site.Position);
            string words = ForecastText.Describe(main.World.ForecastAt(site.Position));
            guarded += danger == Danger.None ? 0 : 1;
            Check(danger switch
            {
                Danger.None => site.Owner == view.Viewer || view.DefendersAt(site.Position).Count == 0,
                Danger.Weaker => words.StartsWith("Your captains expect: a victory, ", StringComparison.Ordinal) && !words.Contains("heavy", StringComparison.Ordinal) && !words.Contains("lord", StringComparison.Ordinal),
                Danger.Even => !words.Contains("defeat", StringComparison.Ordinal) && words != ForecastText.Thinking,
                Danger.Stronger => words.Contains("a defeat, ", StringComparison.Ordinal),
                _ => false,
            }, $"the swords of {site.Name}, {danger}, do not contradict the words \"{words}\"");
        }

        Check(guarded > 0, "the player knows somebody to fight");
    }

    /// <summary>It says the same as the plate before it, because nothing has changed in between.</summary>
    private void CheckTheWindowBefore(PendingBattle battle)
    {
        ForecastLabel label = main.Dialog.FindChildren("*", nameof(Label), recursive: true, owned: false).OfType<ForecastLabel>().Single();
        string plate = ForecastText.Describe(main.World.ForecastAt(battle.Target));
        Check(label.Text == plate && plate.StartsWith("Your captains ", StringComparison.Ordinal) && plate != ForecastText.Thinking, $"the window before a battle says \"{plate}\" like the map, not \"{label.Text}\"");
    }
}
