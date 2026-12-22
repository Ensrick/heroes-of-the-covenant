using Covenant.Core.Battles;
using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

internal sealed partial class SmokeTest
{
    /// <summary>Whoever plays can read about their own people at any time, and about the rival who holds the place on the panel.</summary>
    private async Task ReadAboutPeople(GameSession session)
    {
        LinkButton own = Find<LinkButton>(main).Single();
        Check(own.Text == session.NameOf(session.HumanPlayer), $"the top line names the people of the player, not \"{own.Text}\"");
        await Click(own.GetGlobalRect().GetCenter());
        CheckPage(session.HumanPlayer, "Your people: ", "You recruit ");
        await Photograph("your-people");
        await Choose("Back");

        int rival = main.Place!.Owner;
        await Choose($"Who is {session.NameOf(rival)}?");
        CheckPage(rival, "Their people: ", "They recruit ");
        await Photograph("their-people");
        await Press(Key.Escape);
        Check(!main.Dialog.Visible && main.Place.Owner == rival, "Esc leads back to the map");

        void CheckPage(int player, string title, string who)
        {
            FactionDef faction = session.Truth.State.Players[player].Faction;
            string[] words = [.. WordsInDialog()];
            Check(Summary().Faction == faction && words.Contains(title + faction.Name), $"a page says who {faction.Name} is, not \"{string.Join(" | ", words)}\"");
            Check(words.Any(text => text.Contains(who, StringComparison.Ordinal)), $"and speaks of the right side: \"{who}\"");
            int creatures = session.Content.CreaturesOf(faction).Count;
            Check(creatures > 0 && Summary().Explained.Count == session.Content.StartingArmyOf(faction).Count + creatures + session.Content.SpellsOf(faction.Faith).Count, "with the first army, the creatures and the spells");
        }
    }

    /// <summary>While a spell is aimed, its target says what the people there make of its element.</summary>
    private static void CheckResistance(BattleView view, BattleSquad caster, SpellDef spell, BattleSquad target)
    {
        string about = view.WordsAbout(target, spell);
        string element = view.Session.Content.Elements[spell.Element].Name;
        Check(about.EndsWith($" from {element}", StringComparison.Ordinal) == (caster.Side != target.Side && target.ResistanceTo(spell.Element) != 0),
            $"it says whether {target.Unit.Name} resist {element}, not \"{about}\"");
    }
}
