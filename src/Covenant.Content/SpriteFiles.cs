using System.Text.Json;
using Covenant.Core.Definitions;

namespace Covenant.Content;

/// <summary>Reads which units have pictures, and checks them, so that whoever makes a pack knows of every sheet that the game cannot show.</summary>
internal static class SpriteFiles
{
    /// <summary>One for every eighth of a turn.</summary>
    private const int Views = 8;

    /// <summary>
    /// So many files are opened at once. The first time that can take several thousandths of a second for each, however little anybody
    /// reads, and a pack can have ten thousands of them. Most of that is waiting.
    /// </summary>
    private const int AtOnce = 8;

    /// <summary>A portrait can have more pixels to a point than what moves in a battle, because there is only one of it.</summary>
    private const int LargestScale = 8;
    private const int LargestScaleOfPortrait = 16;

    /// <summary>With these four, the game can stand in for everything else.</summary>
    private static readonly SpriteAction[] Needed = [SpriteAction.Idle, SpriteAction.Walk, SpriteAction.Attack, SpriteAction.Die];

    /// <summary>A mount without a rider does nothing else.</summary>
    private static readonly SpriteAction[] NeededOfMounts = [SpriteAction.Walk];

    /// <summary>A pack replaces the pictures that packs before it have for the same people: the same unit, culture, way to fight, weapon and step of armour, and lords or everybody.</summary>
    /// <param name="opensAll">Whether to open pressed sheets, too, that are as long as they have to be.</param>
    public static void Collect(string pack, PackFiles files, bool opensAll, Dictionary<SpriteKey, SpriteDef> into, List<string> problems)
    {
        string list = Path.Combine(pack, "sprites.json");
        Look look = new(files, opensAll, problems);
        HashSet<SpriteKey> seen = [];
        foreach (SpriteDef sprites in File.Exists(list) ? ContentLoader.Read<List<SpriteDef>>(list, problems) ?? [] : [])
        {
            SpriteKey key = SpriteKey.Of(sprites);
            string name = NameOf(key);
            if (!seen.Add(key))
            {
                problems.Add($"{name} appears twice in this pack.");
            }

            problems.AddRange(
            [
                .. ContentChecks.InRange(name, "framesPerSecond", sprites.FramesPerSecond, 1, 120),
                .. ContentChecks.InRange(name, "scale", sprites.Scale, 1, LargestScale),
                .. (sprites.FigureOnly ? NeededOfMounts : Needed).Where(needed => !sprites.Motions.Any(motion => motion.Action == needed)).Select(needed => $"{name} needs '{NameOf(needed)}'."),
                .. sprites.Motions.GroupBy(motion => motion.Action).Where(same => same.Key != SpriteAction.Attack && same.Count() > 1)
                    .Select(same => $"{name} has '{NameOf(same.Key)}' twice. Only 'attack' can have several."),
                .. sprites is { FigureOnly: true, Portrait: not null } ? (string[])[$"{name} has a 'portrait', but nobody ever looks at a mount alone."] : [],
            ]);
            into[key] = sprites with
            {
                Motions = [.. sprites.Motions.Select(motion => Check(name, motion, look))],
                Portrait = sprites.Portrait is { } portrait ? Check($"{name}: portrait", portrait, look) : null,
            };
        }

        look.OpenSheets();
    }

    /// <summary>Whom a record is for, as messages say it.</summary>
    public static string NameOf(SpriteKey key)
    {
        string culture = key.Culture is null ? string.Empty : $" of {key.Culture}";
        string[] kit =
        [
            .. new[] { key.Grip?.ToString(), key.Weapon?.ToString() }.OfType<string>().Select(JsonNamingPolicy.CamelCase.ConvertName),
            .. key.Armour is { } armour ? [$"armour {armour}"] : Array.Empty<string>(),
        ];
        return $"sprites.json: {key.Unit}{(key.Lord ? " as lord" : string.Empty)}{culture}{(kit.Length == 0 ? string.Empty : $" with {string.Join(" and ", kit)}")}";
    }

    /// <summary>The motion with whole paths.</summary>
    private static SpriteMotion Check(string unit, SpriteMotion motion, Look look)
    {
        string name = $"{unit}: {NameOf(motion.Action)}";
        bool isOnTheWay = motion.Action is SpriteAction.Walk or SpriteAction.Run;
        look.Problems.AddRange(
        [
            .. ContentChecks.InRange(name, "frames", motion.Frames, 1, 1000),
            .. ContentChecks.InRange(name, "contact", motion.Contact, 0, Math.Max(1, motion.Frames) - 1),
            .. ContentChecks.InRange(name, "stride", motion.Stride, isOnTheWay ? 1 : 0, isOnTheWay ? 100_000 : 0),
            .. motion.Views.Count == Views ? (string[])[] : [$"{name} needs {Views} views, not {motion.Views.Count}."],
            .. motion.Action == SpriteAction.Shot && motion.Contact != 0 ? (string[])[$"{name}: what flies has no 'contact'. The motion of whoever throws is '{NameOf(SpriteAction.Shoot)}'."] : [],
            .. motion.Action is SpriteAction.Shoot or SpriteAction.Breathe ? motion.Views.SelectMany(sheet => CheckFrom(name, motion, sheet))
                : motion.Views.Any(sheet => sheet.From is not null) ? [$"{name}: 'from' belongs to '{NameOf(SpriteAction.Shoot)}' and '{NameOf(SpriteAction.Breathe)}'."] : [],
            .. motion.Until is not { } until ? (IEnumerable<string>)[]
                : motion.Action != SpriteAction.Breathe ? [$"{name}: 'until' belongs to '{NameOf(SpriteAction.Breathe)}'."]
                : ContentChecks.InRange(name, "until", until, Math.Max(0, motion.Contact), Math.Max(1, motion.Frames) - 1),
            .. motion.Blow is not null && motion.Action != SpriteAction.Attack ? (string[])[$"{name}: 'blow' belongs to '{NameOf(SpriteAction.Attack)}'."] : [],
        ]);
        return motion with { Views = [.. motion.Views.Select(sheet => Check(name, sheet, motion.Frames, look))] };
    }

    /// <summary>The portrait with its whole path.</summary>
    private static PortraitDef Check(string name, PortraitDef portrait, Look look)
    {
        look.Problems.AddRange(
        [
            .. ContentChecks.InRange(name, "frames", portrait.Frames, 1, 1000),
            .. ContentChecks.InRange(name, "framesPerSecond", portrait.FramesPerSecond, 1, 120),
            .. ContentChecks.InRange(name, "scale", portrait.Scale, 1, LargestScaleOfPortrait),
        ]);
        SpriteSheet sheet = new(portrait.File, portrait.Width, portrait.Height, portrait.Columns, portrait.X, portrait.Y);
        return portrait with { File = Check(name, sheet, portrait.Frames, look).File };
    }

    /// <summary>Whether a view says properly where a shot leaves or where the mouth is, if it does.</summary>
    private static IEnumerable<string> CheckFrom(string name, SpriteMotion motion, SpriteSheet sheet)
    {
        name = $"{name}: '{sheet.File}'";
        int breathes = motion.LastOfBreath() - motion.Contact + 1;
        return sheet.From is not { } from ? []
            : motion.Action == SpriteAction.Shoot && from.Count != 1 ? [$"{name} has 'from' with {from.Count} points. A shot leaves from one."]
            : motion.Action == SpriteAction.Breathe && from.Count != 1 && from.Count != breathes
                ? [$"{name} has 'from' with {from.Count} points. It needs one, or {breathes}: one for every frame from 'contact' to 'until'."]
            : from.FirstOrDefault(point => point.Count != 2) is { } odd ? [$"{name}: a point of 'from' has two numbers, not {odd.Count}."]
            : from.SelectMany(point => ContentChecks.InRange(name, "from.x", point[0], -SheetFile.Largest, SheetFile.Largest).Concat(ContentChecks.InRange(name, "from.y", point[1], -SheetFile.Largest, SheetFile.Largest)));
    }

    /// <summary>
    /// Whether the units do what their pictures show: whether they have a breath, and whether every blow of those with several of them
    /// has a motion, and every motion for only one blow a unit that strikes it. Otherwise somebody would be seen to bite while the
    /// rules let them kick.
    /// </summary>
    public static IEnumerable<string> CheckUse(GameContent content) => content.Sprites
        .OrderBy(pair => NameOf(pair.Key), StringComparer.Ordinal)
        .SelectMany(pair => content.ShownAs(pair.Key.Unit) is { } unit ? CheckUse(NameOf(pair.Key), pair.Value, unit) : []);

    private static IEnumerable<string> CheckUse(string name, SpriteDef sprites, UnitDef unit)
    {
        SpriteMotion[] attacks = [.. sprites.Motions.Where(motion => motion.Action == SpriteAction.Attack)];
        string[] shown = [.. attacks.Select(motion => motion.Blow).OfType<string>().Distinct()];
        string[] struck = [.. (unit.Melee.Blows ?? []).Select(blow => blow.Name)];
        return
        [
            .. unit.Breath is null && sprites.Motions.Any(motion => motion.Action == SpriteAction.Breathe)
                ? (string[])[$"{name}: they have no breath, so there cannot be a '{NameOf(SpriteAction.Breathe)}'."] : [],
            .. shown.Except(struck).Select(blow => $"{name}: {NameOf(SpriteAction.Attack)}: '{unit.Id}' has no blow '{blow}'."),
            .. shown.Length == 0 || Array.Exists(attacks, motion => motion.Blow is null) ? []
                : struck.Except(shown).Select(blow => $"{name}: {NameOf(SpriteAction.Attack)}: nothing shows the blow '{blow}'. A motion without 'blow' shows all that have none of their own."),
        ];
    }

    /// <summary>The sheet with its whole path and its rows.</summary>
    private static SpriteSheet Check(string motion, SpriteSheet sheet, int frames, Look look)
    {
        string name = $"{motion}: '{sheet.File}'";
        string[] wrong =
        [
            .. ContentChecks.InRange(name, "width", sheet.Width, 1, SheetFile.Largest),
            .. ContentChecks.InRange(name, "height", sheet.Height, 1, SheetFile.Largest),
            .. ContentChecks.InRange(name, "columns", sheet.Columns, 1, SheetFile.Largest),
            .. ContentChecks.InRange(name, "x", sheet.X, -SheetFile.Largest, SheetFile.Largest),
            .. ContentChecks.InRange(name, "y", sheet.Y, -SheetFile.Largest, SheetFile.Largest),
        ];
        look.Problems.AddRange(wrong);
        if ((look.Files.Find(sheet.File, ".png") ?? look.Files.Find(sheet.File, ".dds")) is not { } file)
        {
            look.Problems.Add($"{name} is not a .png or .dds file in this pack.");
            return sheet;
        }

        sheet = sheet with { File = file.Path };
        if (wrong.Length > 0 || frames is < 1 or > 1000)
        {
            return sheet;
        }

        sheet = sheet with { Rows = (frames + sheet.Columns - 1) / sheet.Columns };
        if (look.OpensAll || file.Length is not { } length || !SheetFile.HasRightLength(sheet, length))
        {
            look.Open(name, sheet);
        }

        return sheet;
    }

    private static string NameOf(SpriteAction action) => JsonNamingPolicy.CamelCase.ConvertName(action.ToString());

    /// <summary>What the checks of one pack work with, and what they find.</summary>
    private sealed record Look(PackFiles Files, bool OpensAll, List<string> Problems)
    {
        /// <summary>The sheets that have to be opened, and where there is room among the problems for what is wrong with each.</summary>
        private readonly List<(int At, string Name, SpriteSheet Sheet)> _sheets = [];

        /// <summary>Opens this sheet later, together with others. Whatever is wrong with it is told in the same order as everything else.</summary>
        public void Open(string name, SpriteSheet sheet)
        {
            _sheets.Add((Problems.Count, name, sheet));
            Problems.Add(string.Empty);
        }

        public void OpenSheets()
        {
            string?[] found = new string?[_sheets.Count];
            Parallel.For(0, found.Length, new ParallelOptions { MaxDegreeOfParallelism = AtOnce }, number => found[number] = ProblemOf(_sheets[number].Sheet));
            foreach ((int number, (int at, string name, _)) in _sheets.Index())
            {
                Problems[at] = found[number] is { } problem ? $"{name} {problem}" : string.Empty;
            }

            Problems.RemoveAll(problem => problem.Length == 0);
        }

        private static string? ProblemOf(SpriteSheet sheet)
        {
            Span<byte> start = stackalloc byte[SheetFile.Header];
            try
            {
                using FileStream file = File.OpenRead(sheet.File);
                int read = file.ReadAtLeast(start, start.Length, throwOnEndOfStream: false);
                return SheetFile.ProblemOf(sheet, start[..read], file.Length);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // Whoever cannot read it cannot show it either.
                return SheetFile.ProblemOf(sheet, [], length: 0);
            }
        }
    }
}
