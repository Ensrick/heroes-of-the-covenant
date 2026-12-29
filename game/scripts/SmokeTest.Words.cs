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
            BuildingCard[] cards = [.. Find<Button>(main.TownScreen).OfType<BuildingCard>()];
            foreach (BuildingCard card in cards)
            {
                BuildingDef building = campaign.BuildingsFor(town).Single(building => building.Name == card.Text);
                string[] lines = card.Words.Split('\n');
                Check(lines.Length > 1 && lines.All(line => line.Length > 0), $"the card of '{building.Name}' says what it does, not only \"{card.Words}\"");
                UnitDef[] troops = [.. campaign.TroopsOf(town).Where(unit => unit.Building == building.Id && (unit.Race is null || unit.Race == campaign.PeopleOf(town).LeadingRace))];
                Check(troops.Length > 3 || troops.All(unit => card.Words.Contains(TitleOf(unit, town), StringComparison.Ordinal)), $"the card of '{building.Name}' names whoever comes with it, not \"{card.Words}\"");
                Check(card.Size.Y >= card.CustomMinimumSize.Y, $"all words fit on the card of '{building.Name}'");
                Check(!card.Written.Any(line => line.Contains('\n', StringComparison.Ordinal)), $"no line on the card of '{building.Name}' runs on into the next one, not \"{string.Join(" | ", card.Written)}\"");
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
        string words = Find<Button>(main.TownScreen).OfType<BuildingCard>().Single(card => card.Text == house.Name).Words;
        Check(gain.Net <= 0 ? words.EndsWith($"+{house.IncomePerWorker} gold per turn for every new worker", StringComparison.Ordinal)
            : words.EndsWith($"+{gain.Net} gold per turn, +{house.IncomePerWorker} for every new worker", StringComparison.Ordinal),
            $"the card of '{house.Name}' says what it brings now and later, not \"{words}\"");
    }

    /// <summary>
    /// The card of every recruit says in a few words what the troops are good for, whether they can join or not, and their
    /// explanation begins with the same words.
    /// </summary>
    private async Task ReadTheCardsOfRecruits(Campaign campaign)
    {
        ChoiceButton[] cards = [.. Find<Button>(main.TownScreen.Strip).OfType<ChoiceButton>()];

        // Two races can share a title, and then the last line of the card says which of them it is about.
        Site town = main.TownScreen.Town!;
        ILookup<string, UnitDef> offered = campaign.RecruitsAt(town).ToLookup(unit => TitleOf(unit, town));
        foreach (ChoiceButton card in cards)
        {
            string[] lines = card.Text.Split('\n');
            string title = lines[0].Split(", level ")[0];
            Check(lines.Length == 3 && offered[title].Any(), $"the card of a recruit has three lines, and the first one is a title, not \"{card.Text}\"");
            UnitDef unit = offered[title].FirstOrDefault(unit => unit.Name == lines[2]) ?? offered[title].First();
            string words = UnitText.GoodFor(campaign.Content, unit);
            Check(lines[2] == (title == unit.Name ? words : unit.Name), $"the card of '{title}' says what the troops are, or else what they are good for, not \"{card.Text}\"");
            Check(card.TooltipText.StartsWith($"{UnitText.WithKind(title, unit)}: {char.ToLowerInvariant(words[0])}{words[1..]}\n", StringComparison.Ordinal), $"the explanation of '{title}' begins with what the troops are good for, not \"{card.TooltipText}\"");
            Check(card.LeastWidth <= card.Size.X, $"the words fit on the card of '{title}'");
        }

        // On a low screen there is no room above the strip.
        await RestMouseOn(cards[^1]);
        Rect2 explanation = OpenExplanation();
        Rect2 strip = main.TownScreen.Strip.GetGlobalRect();
        Check(strip.Position.Y < explanation.Size.Y + 20 || !strip.Intersects(explanation), $"the explanation at {explanation} covers no recruits in the strip at {strip}");
    }

    /// <summary>
    /// Turns on or off that followers go by themselves. The switch shows which of both is true, before and after, and says that
    /// it is the same everywhere.
    /// </summary>
    private async Task TurnTheSwitchForFollowers(Player player)
    {
        foreach (bool isDone in (bool[])[false, true])
        {
            CheckButton button = Find<CheckButton>(main).Single(button => button.Text == FollowerText.Switch);
            Check(button.ButtonPressed != player.DirectsFollowers, $"the switch for followers shows its state, not {button.ButtonPressed}");
            Check(button.Text.Contains("all your places", StringComparison.Ordinal), $"the switch for followers says that it holds everywhere, not \"{button.Text}\"");
            if (!isDone)
            {
                await Choose(button.Text);
            }
        }
    }

    /// <summary>A town whose people do not join its ruler tells why, and what it is still good for.</summary>
    /// <param name="within">Where it says so.</param>
    private static void ReadWhyNobodyJoins(Node within, Campaign campaign, Site town)
    {
        string[] texts = [.. Find<Label>(within).Select(label => label.Text)];
        string faith = campaign.Content.Faiths[campaign.PeopleOf(town).Faith].Name;
        Check(texts.Any(text => text.Contains(faith, StringComparison.Ordinal) && text.Contains(FollowerText.StillGoodFor, StringComparison.Ordinal)),
            $"'{town.Name}' says that its people follow {faith}, and what it is still good for, not \"{string.Join(" | ", texts)}\"");
    }

    /// <summary>
    /// The cards of buildings promise nothing that would not come: nobody who joins where nobody does. The spells and the mana of a town
    /// are for those who come from there, whatever stands in another one.
    /// </summary>
    private async Task ReadTheCardsOfAHostileTown(GameSession session, Site capital, string picture)
    {
        (BuildingDef tower, BuildingDef library, BuildingDef circle) = (session.Content.Buildings["base:mages-tower"], session.Content.Buildings["base:library"], session.Content.Buildings["base:summoning-circle"]);
        if (main.TownScreen.TabOf(TownPart.Picture).IsVisibleInTree())
        {
            await Open(TownPart.Picture);
        }

        const string Mages = "Mages' guild";
        await Choose(Mages);
        string casters = $"+{tower.Mana} mana for casters from here";
        Check(CardOf(tower).Contains(casters, StringComparison.Ordinal) && CardOf(library).Contains("New spells: ", StringComparison.Ordinal), $"a hostile town can teach spells, not only \"{CardOf(tower)}\"");
        string[] creatures = [.. session.View.UnlockedBy(main.TownScreen.Town!, circle).Select(unit => TitleOf(unit, main.TownScreen.Town!))];
        Check(creatures.Length > 0 && CardOf(circle).Contains($"New recruits in your villages: {string.Join(", ", creatures)}", StringComparison.Ordinal), $"nobody joins here, but elsewhere, not \"{CardOf(circle)}\"");

        Arrange(session, () => capital.Buildings.AddRange([tower.Id, library.Id]));
        await Choose(Mages);
        Check(CardOf(tower).Contains(casters, StringComparison.Ordinal) && !CardOf(tower).Contains("already", StringComparison.Ordinal), $"a second tower has mana for others, not \"{CardOf(tower)}\"");
        Check(CardOf(library).Contains("New spells: ", StringComparison.Ordinal) && CardOf(library).Contains("Nobody from here casts spells yet.", StringComparison.Ordinal) && !CardOf(library).Contains("already", StringComparison.Ordinal),
            $"a second library teaches others, not \"{CardOf(library)}\"");
        await Photograph(picture);

        string CardOf(BuildingDef building) => Find<Button>(main.TownScreen).OfType<BuildingCard>().Single(card => card.Text == building.Name).Words;
    }

    /// <summary>
    /// A note finds its room for any arrow: right beside it on free land, further away with a line where something is in the way,
    /// and never on anything else as long as there is room.
    /// </summary>
    private static void CheckNotesOfWays()
    {
        string[] lines = ["Turn 12: 3 followers", "Turn 13: Archer to guard"];
        foreach (Vector2 way in (Vector2[])[new(300, 0), new(-300, 0), new(0, 260), new(0, -260), new(240, 120), new(-240, 120), new(60, -30), new(5000, 2500)])
        {
            (Vector2 From, Vector2 To) arrow = (new Vector2(40, 70), new Vector2(40, 70) + way);
            WayNote free = WayNote.Beyond(arrow, lines, [], []);
            Check(free.Gap <= 10 && !free.IsAside && !free.Box.HasPoint((arrow.From + arrow.To) / 2), $"on free land the note of a way of {way} lies right beside it, not {free.Gap} away");

            // The way back lies beside it, on the other side.
            Vector2 aside = new Vector2(-way.Y, way.X).Normalized() * 10;
            WayNote back = WayNote.Beyond((arrow.To - aside, arrow.From - aside), lines, [free.Box], [arrow]);
            Check(!back.Box.Intersects(free.Box) && !back.IsAside, $"the notes of a way of {way} and of the way back both have room");

            // Something large stands where the note would be.
            Rect2 building = free.Box.Grow(40);
            WayNote moved = WayNote.Beyond(arrow, lines, [building], []);
            Check(!moved.Box.Intersects(building) && moved.Gap <= 160, $"the note of a way of {way} makes room for a building, and is still {moved.Gap} from its arrow");

            // Without any room it still says what it has to.
            WayNote crowded = WayNote.Beyond(arrow, lines, [new Rect2(-9000, -9000, 18000, 18000)], []);
            Check(crowded.Lines.SequenceEqual(lines) && crowded.Gap <= 10, $"the note of a way of {way} shows at its arrow when nothing is free");
        }

        // Whoever stays has no arrow, and their note is above the place. An army beside it can be in the way of a long one.
        Vector2 foot = new(400, 300);
        Rect2 above = WayNote.Above(foot, lines).Box;
        Check(Mathf.IsEqualApprox(above.GetCenter().X, foot.X) && Mathf.IsEqualApprox(above.End.Y, foot.Y), $"the note of those who stay is right above their place, not at {above}");
        foreach (Vector2 army in (Vector2[])[new(above.Position.X - 30, foot.Y - 20), new(above.End.X - 18, foot.Y - 20), new(above.Position.X, foot.Y - 70)])
        {
            Rect2 taken = new(army, new Vector2(48, 48));
            WayNote moved = WayNote.Near(foot, lines, [taken], []);
            Check(taken.Intersects(above) && !taken.Intersects(moved.Box) && moved.Gap <= 40, $"it makes room for an army at {taken}, but not more than it has to, at {moved.Box}");
        }

        // An arrow that leads up from the place is not in the way like an army, but it is better seen.
        (Vector2 From, Vector2 To) up = (foot, foot - new Vector2(0, 200));
        WayNote beside = WayNote.Near(foot, lines, [], [up]);
        Check(!beside.Box.HasPoint(new Vector2(foot.X, beside.Box.GetCenter().Y)) && beside.Gap <= 40, $"it lies beside an arrow, at {beside.Box}");
        Check(WayNote.Near(foot, lines, [new Rect2(-9000, -9000, 18000, 18000)], []).Box == above, "and without any room it stays above the place");
    }

    /// <summary>What the arrows of followers say stands at the arrow that it belongs to, or a line leads back, and it covers nothing.</summary>
    /// <param name="notes">How many arrows and frames show at least. At a seam of the map the same way shows twice.</param>
    /// <param name="guard">Who comes to stand guard, if anybody does. In a pack that can be a long name, and a wider plate needs that much more room between the places.</param>
    private void ReadTheWays(int notes, string? guard = null)
    {
        (IReadOnlyList<WayNote> shown, IReadOnlyList<Rect2> taken) = main.World.WayNotes;
        Check(shown.Count >= notes, $"{notes} notes about the ways of followers show, not {shown.Count}");
        foreach (WayNote note in shown)
        {
            string text = string.Join(", ", note.Lines);
            Check(!taken.Any(box => box.Intersects(note.Box)), $"\"{text}\" covers no place and no army");
            Check(!shown.Any(other => other != note && other.Box.Intersects(note.Box)), $"\"{text}\" covers no other note");
            Check(note.Gap <= 80 + WiderThanUsual(text), $"\"{text}\" is close to its own arrow, and not {note.Gap} away");
        }

        float WiderThanUsual(string text) => guard is not null && text.Contains(guard, StringComparison.Ordinal) ? Math.Max(0, WidthOf(guard) - WidthOf("Archer")) : 0;

        static float WidthOf(string name) => ThemeDB.FallbackFont.GetStringSize(name, fontSize: 14).X;
    }

    /// <summary>Where the only explanation is that shows now.</summary>
    private Rect2 OpenExplanation()
    {
        PopupPanel open = main.GetTree().Root.FindChildren("*", nameof(PopupPanel), recursive: true, owned: false).OfType<PopupPanel>()
            .Single(popup => popup.Visible && popup.ThemeTypeVariation == "TooltipPanel");
        return new Rect2(open.Position, open.Size);
    }
}
