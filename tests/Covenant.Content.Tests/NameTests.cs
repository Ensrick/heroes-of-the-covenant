using System.Collections;
using System.Globalization;
using Covenant.Core.Definitions;

namespace Covenant.Content.Tests;

/// <summary>The names in a pack can have letters of any language. See docs/procedures/make-a-pack.md.</summary>
public sealed class NameTests : IDisposable
{
    private static readonly GameContent Base = ContentLoader.Load(Folders.BaseContent);

    private readonly string _folder = Directory.CreateTempSubdirectory("covenant-tests-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Names_stand_in_the_order_of_their_plain_letters()
    {
        string[] names = ["Æblefen", "Belltowers", "Çaldmere", "Celtic", "Delta", "Fen", "Lūnamoor", "Medieval European", "Norse", "Öremarsh", "Štilwater", "Żelfen"];
        Assert.Equal(names, names.Reverse().Order(NameOrder.Instance));
        Assert.Equal(names, names.Order(StringComparer.Ordinal).Order(NameOrder.Instance));
    }

    [Fact]
    public void Names_that_differ_only_in_their_accents_are_two_and_always_stand_in_the_same_order()
    {
        string[] names = ["Fen", "Fén", "Fèn", "Fen Moor", "Aeblefen", "Æblefen", "Æblefén"];
        string[] sorted = [.. names.Order(NameOrder.Instance)];
        Assert.Equal(["Aeblefen", "Æblefen", "Æblefén", "Fen", "Fèn", "Fén", "Fen Moor"], sorted);
        Assert.Equal(sorted, names.Reverse().Order(NameOrder.Instance));
        Assert.Equal(0, NameOrder.Instance.Compare("Fèn", "Fèn"));
        Assert.NotEqual(0, NameOrder.Instance.Compare("Fèn", "Fén"));
        Assert.Equal((-1, 1, 0), (Math.Sign(NameOrder.Instance.Compare(null, "Fen")), Math.Sign(NameOrder.Instance.Compare("Fen", null)), NameOrder.Instance.Compare(null, null)));
    }

    /// <summary>All of Latin-1 and of Latin Extended-A but the signs for times and for divided by.</summary>
    [Fact]
    public void Every_letter_with_an_accent_has_a_plain_one_of_the_same_size()
    {
        char[] letters = [.. Enumerable.Range('À', 'ſ' - 'À' + 1).Select(number => (char)number).Where(letter => letter is not ('×' or '÷'))];
        Assert.All(letters, letter =>
        {
            string plain = NameOrder.Plain(letter.ToString());
            Assert.True(plain.Length is 1 or 2 && plain.All(char.IsAsciiLetter), $"{letter} is written '{plain}'.");
            Assert.True(char.IsAsciiLetterUpper(plain[0]) == (char.GetUnicodeCategory(letter) == UnicodeCategory.UppercaseLetter), $"{letter} is written '{plain}'.");
        });
        Assert.Equal("Strasse nach Lodz", NameOrder.Plain("Straße nach Łódź"));
        Assert.Equal("水 × 2, Fen", NameOrder.Plain("水 × 2, Fen"));
    }

    /// <summary>So nobody who plays without packs finds anything in another place than before.</summary>
    [Fact]
    public void Everything_in_the_open_set_stands_where_it_would_stand_without_this_order()
    {
        string[] names = [.. ContentNames.Of(Base).Select(entry => entry.Name), .. MapFile.LoadAll(Base, Folders.BaseContent).SelectMany(map => map.Sites).Select(site => site.Name)];
        Assert.True(names.Length > 100);
        Assert.Equal(names.Order(StringComparer.Ordinal), names.Order(NameOrder.Instance));
    }

    /// <summary>Whoever looks at all names, like the check for loose accents, must not miss those of a new kind of thing.</summary>
    [Fact]
    public void The_list_of_all_names_has_everything_that_has_a_name()
    {
        GameContent content = MarshPack.Load(_folder, $"{MarshPack.Reedlings}, {MarshPack.Mudlings}", cultures: MarshPack.Cultures);
        HashSet<(string Id, string Name)> listed = [.. ContentNames.Of(content)];
        (string Id, string Name)[] all =
        [
            .. typeof(GameContent).GetProperties().Where(property => property.GetIndexParameters().Length == 0).Select(property => property.GetValue(content)).OfType<IDictionary>()
                .SelectMany(things => things.Values.OfType<object>()).Concat(content.Rules.Difficulties)
                .Where(thing => thing is not UnitDef { Race: { } race } || content.Races[race].Traits is null)
                .Where(thing => thing.GetType().GetProperty("Name")?.PropertyType == typeof(string) && thing.GetType().GetProperty("Id")?.PropertyType == typeof(string))
                .Select(thing => ((string)thing.GetType().GetProperty("Id")!.GetValue(thing)!, (string)thing.GetType().GetProperty("Name")!.GetValue(thing)!)),
        ];
        Assert.True(all.Length > 100);
        Assert.Empty(all.Except(listed));
        Assert.Superset(
            new HashSet<(string, string)>
            {
                ("marsh:reedfolk", "Reedling"), ("marsh:reedfolk", "Reed"), ("marsh:reedfolk", "Great Reedling"), ("marsh:reedfolk", "Great Reed"), ("marsh:reedfolk", "Steam"),
                (Base.Places.Values.First(place => place.Raw is not null).Id, Base.Places.Values.First(place => place.Raw is not null).Raw!.Name),
            },
            listed);

        // The names of the versions that a race has of each troop are made of the names in the list.
        string[] known = [.. listed.Select(entry => entry.Name)];
        Assert.All(content.Units.Values, unit => Assert.Contains(known, name => unit.Name.EndsWith(name, StringComparison.Ordinal)));
    }

    [Fact]
    public void An_accent_that_is_a_sign_of_its_own_is_refused_in_every_name()
    {
        string cultures = """{ "id": "marsh:oremarsh", "name": "O\u0308remarsh", "races": ["base:human"] }""";
        string race = MarshPack.Reedlings.Replace("\"Reed\"", "\"Re\\u0304d\"", StringComparison.Ordinal);
        Assert.Equal(
            [
                "marsh:oremarsh: a letter of the name 'O\u0308remarsh' and its accent are two signs. Write both as one.",
                "marsh:reedfolk: a letter of the name 'Re\u0304d' and its accent are two signs. Write both as one.",
            ],
            Assert.Throws<ContentException>(() => MarshPack.Load(_folder, race, cultures: cultures)).Problems);
        _ = MarshPack.Load(_folder, race.Replace("e\\u0304", "ē", StringComparison.Ordinal), cultures: cultures.Replace("O\\u0308", "Ö", StringComparison.Ordinal));
    }

    [Fact]
    public void The_names_on_the_maps_of_a_pack_are_checked_like_all_others()
    {
        MapFile map = MapFile.LoadAll(Base, Folders.BaseContent)[0];
        Assert.Superset(new HashSet<string> { map.Name, map.Starts[0].Faction.Name, map.Sites[^1].Name, map.Events[0].Name }, ContentNames.Of(map).Select(entry => entry.Name).ToHashSet());
        MapFile loose = map with { Id = "marsh:moor", Name = "Lu\u0304namoor", Sites = [.. map.Sites.Take(map.Sites.Count - 1), map.Sites[^1] with { Name = "O\u0308remarsh" }] };
        string file = loose.Write(Path.Combine(Directory.CreateDirectory(Path.Combine(_folder, "maps")).FullName, "moor.map.json"));
        Assert.Equal(
            [
                "moor.map.json: marsh:moor: a letter of the name 'Lu\u0304namoor' and its accent are two signs. Write both as one.",
                $"moor.map.json: {map.Sites[^1].Id}: a letter of the name 'O\u0308remarsh' and its accent are two signs. Write both as one.",
            ],
            Assert.Throws<ContentException>(() => MapFile.LoadAll(Base, _folder)).Problems);

        // Whoever makes a map in the game can write its names as they like.
        Assert.Equal(loose.Name, MapFile.Load(file, Base).Name);
    }

    /// <summary>CI plays the self-test with this pack too. It gives the open cultures other names, adds more, and has another race for each of the usual ones there.</summary>
    [Fact]
    public void The_pack_for_the_self_test_changes_who_lives_in_the_open_cultures()
    {
        GameContent content = ContentLoader.Load(Folders.BaseContent, Folders.PackForTheSelfTest);
        Assert.All(Base.Cultures.Values, culture => Assert.NotEqual(culture.Name, content.Cultures[culture.Id].Name));
        Assert.True(content.Cultures.Count > Base.Cultures.Count);
        Assert.All(Base.Races.Keys, race => Assert.Contains(content.Races.Values, other => other.Branch?.Of == race));
        Assert.All(content.ReadyMadeFactions(), faction => Assert.DoesNotContain(faction.Races, Base.Races.ContainsKey));
        Assert.Contains(content.Races.Values, race => race.Branch is { Elements.Count: > 0, Beside.Count: > 0 } && race.Kinds?.Count > 0);
        Assert.Contains(Base.Cultures.Keys, id => content.Cultures[id].Customs is null);
        Assert.Contains(ContentNames.Of(content), entry => entry.Name.Contains('ū', StringComparison.Ordinal));
    }
}
