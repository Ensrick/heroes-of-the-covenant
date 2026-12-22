using Covenant.Core.Campaigns;
using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>Whether the screens say in plain words what things do for the player.</summary>
internal sealed partial class SmokeTest
{
    /// <summary>
    /// A town that is seen for the first time shows where the next building brings the most. The card of every building says what
    /// it does, whether it can be built or not, and its explanation leaves the cards around it free.
    /// </summary>
    private async Task ReadTheCardsOfBuildings(Campaign campaign, Site town)
    {
        string best = campaign.Content.Districts[campaign.BestDistrictAt(town)!].Name;
        Check(ButtonNamed(best).ButtonPressed, $"the town opens on '{best}', where the next building brings the most");
        await Photograph("town-first");
        foreach (string district in main.TownScreen.Picture.Names.Select(name => name.Text).ToArray())
        {
            await Choose(district);
            BuildingCard[] cards = [.. Find<BuildingCard>(main.TownScreen)];
            foreach (BuildingCard card in cards)
            {
                BuildingDef building = campaign.BuildingsFor(town).Single(building => building.Name == card.Text);
                string[] words = card.Words.Split('\n');
                Check(words.Length > 1 && words.All(line => line.Length > 0), $"the card of '{building.Name}' says what it does, not only \"{card.Words}\"");
                Check(campaign.TroopsOf(town).Where(unit => unit.Building == building.Id && unit.Race is null).Take(2).All(unit => card.Words.Contains(unit.Name, StringComparison.Ordinal)), $"the card of '{building.Name}' names whoever comes with it, not \"{card.Words}\"");
                Check(card.Size.Y >= card.CustomMinimumSize.Y, $"all words fit on the card of '{building.Name}'");
            }

            BuildingCard middle = cards[cards.Length / 2];
            await RestMouseOn(middle);
            Rect2 explanation = OpenExplanation();
            Check(cards.All(card => !card.GetGlobalRect().Intersects(explanation)), $"the explanation of '{middle.Text}' at {explanation} covers no card of the list");
        }

        // What a building brings now is what the top line shows once it stands.
        BuildingDef house = campaign.OffersAt(town).First(building => building.IncomePerWorker > 0);
        await Choose(campaign.Content.Districts[house.District].Name);
        BuildingGain gain = campaign.GainOf(town, house);
        string words = Find<BuildingCard>(main.TownScreen).Single(card => card.Text == house.Name).Words;
        Check(gain.Net <= 0 ? words.EndsWith($"+{house.IncomePerWorker} gold per turn for every new worker", StringComparison.Ordinal)
            : words.EndsWith($"+{gain.Net} gold per turn now, +{house.IncomePerWorker} for every new worker", StringComparison.Ordinal),
            $"the card of '{house.Name}' says what it brings now and later, not \"{words}\"");
    }

    /// <summary>
    /// The card of every recruit says in a few words what the troops are good for, whether they can join or not, and their
    /// explanation begins with the same words.
    /// </summary>
    private async Task ReadTheCardsOfRecruits(Campaign campaign)
    {
        ChoiceButton[] cards = [.. Find<Button>(main.TownScreen.Strip).OfType<ChoiceButton>()];
        foreach (ChoiceButton card in cards)
        {
            string[] lines = card.Text.Split('\n');
            UnitDef unit = campaign.Content.Units.Values.First(unit => lines[0] == unit.Name || lines[0].StartsWith($"{unit.Name}, level ", StringComparison.Ordinal));
            string words = UnitText.GoodFor(campaign.Content, unit);
            Check(lines.Length == 3 && lines[2] == words, $"the card of '{unit.Name}' says what the troops are good for, not \"{card.Text}\"");
            Check(card.TooltipText.StartsWith($"{unit.Name}: {char.ToLowerInvariant(words[0])}{words[1..]}\nLevel ", StringComparison.Ordinal), $"the explanation of '{unit.Name}' begins with the same words, not \"{card.TooltipText}\"");
            Check(card.LeastWidth <= card.Size.X, $"the words fit on the card of '{unit.Name}'");
        }

        // On a low screen there is no room above the strip.
        await RestMouseOn(cards[^1]);
        Rect2 explanation = OpenExplanation();
        Rect2 strip = main.TownScreen.Strip.GetGlobalRect();
        Check(strip.Position.Y < explanation.Size.Y + 20 || !strip.Intersects(explanation), $"the explanation at {explanation} covers no recruits in the strip at {strip}");
    }

    /// <summary>Where the only explanation is that shows now.</summary>
    private Rect2 OpenExplanation()
    {
        PopupPanel open = main.GetTree().Root.FindChildren("*", nameof(PopupPanel), recursive: true, owned: false).OfType<PopupPanel>()
            .Single(popup => popup.Visible && popup.ThemeTypeVariation == "TooltipPanel");
        return new Rect2(open.Position, open.Size);
    }
}
