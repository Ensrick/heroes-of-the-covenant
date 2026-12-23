using Covenant.Core.Battles;
using Godot;

namespace Covenant.Game;

/// <summary>Says what captains expect of a battle, in words and as swords. Both come from the same forecast, so they always agree.</summary>
internal static class ForecastText
{
    public const string Thinking = "Your captains are weighing it up";

    /// <summary>What the swords on the map mean, for whoever asks.</summary>
    public const string Swords = "Swords beside the name of a place say what your captains expect if this army attacks it: "
        + "one for a victory that costs little, two if it can cost much or go either way, three for a defeat.";

    /// <summary>A victory is cheap if this much of the strength is left, in basis points.</summary>
    private const int Cheap = 7000;

    /// <summary>Losses are hardly worth a word if this much of the strength is left, in basis points.</summary>
    private const int Untouched = 9000;

    /// <summary>One sword for a victory that costs little even with bad luck, two for one that can be dear or that nobody can be sure of, three for a defeat.</summary>
    public static Danger DangerOf(Forecast forecast) => forecast.Outlook switch
    {
        Outlook.Victory => forecast.StrengthLeft.Worst >= Cheap ? Danger.Weaker : Danger.Even,
        Outlook.LikelyVictory or Outlook.Open => Danger.Even,
        _ => Danger.Stronger,
    };

    /// <summary>A line that says who should win and what that costs, and a second one if the lord is in danger.</summary>
    public static string Describe(Forecast? forecast)
    {
        if (forecast is null)
        {
            return Thinking;
        }

        string words = forecast.Outlook switch
        {
            Outlook.Victory => $"Your captains expect: a victory, {Losses(forecast)}{WithBadLuck(forecast)}",
            Outlook.LikelyVictory => $"Your captains expect: probably a victory, {Losses(forecast)}",
            Outlook.LikelyDefeat => $"Your captains expect: probably a defeat, {Survivors(forecast)}",
            Outlook.Defeat => $"Your captains expect: a defeat, {Survivors(forecast)}",
            _ => "Your captains cannot tell: it can go either way",
        };
        return forecast.LordFalls == 0 ? words : $"{words}\nYour lord {(forecast.LordFalls * 2 > forecast.Battles ? "would" : "could")} fall";
    }

    /// <summary>The same words, and a line that is too wide goes on in the next one after a comma, not anywhere.</summary>
    public static string Broken(string words, float widest, Func<string, float> widthOf) => string.Join('\n', words.Split('\n').Select(line =>
    {
        List<string> lines = [];
        foreach (string part in line.Split(", "))
        {
            if (lines.Count > 0 && widthOf($"{lines[^1]}, {part}") <= widest)
            {
                lines[^1] = $"{lines[^1]}, {part}";
            }
            else
            {
                lines.Add(part);
            }
        }

        return string.Join(",\n", lines);
    }));

    /// <summary>What a victory costs most of the time. If whole squads fall, it is never the same number, so it says between which numbers.</summary>
    private static string Losses(Forecast forecast)
    {
        (int most, int fewest) = (forecast.Squads - forecast.SquadsLeft.Worst, forecast.Squads - forecast.SquadsLeft.Best);
        return SquadsUsuallyLost(forecast) == 0 ? InWords(forecast.Strength)
            : most == 1 ? fewest == 1 ? "one squad lost" : "up to one squad lost"
            : fewest == most ? $"{most} of {forecast.Squads} squads lost"
            : $"{(fewest == 0 ? "up to" : $"{fewest} to")} {most} of {forecast.Squads} squads lost";
    }

    /// <summary>What a victory that usually costs no squad can cost too. Nothing if that is hardly worse.</summary>
    private static string WithBadLuck(Forecast forecast)
    {
        int most = forecast.Squads - forecast.SquadsLeft.Worst;
        return SquadsUsuallyLost(forecast) > 0 ? string.Empty
            : most > 0 ? $", with bad luck {(most == 1 ? "a whole squad" : $"{most} of {forecast.Squads} squads")}"
            : InWords(forecast.StrengthLeft.Worst) == InWords(forecast.Strength) ? string.Empty
            : forecast.StrengthLeft.Worst >= Cheap ? ", with bad luck some"
            : ", with bad luck heavy ones";
    }

    private static int SquadsUsuallyLost(Forecast forecast) => Rounded((forecast.Squads * 100) - forecast.Left);

    /// <param name="strength">What is left of it, in basis points.</param>
    private static string InWords(int strength) => strength >= Untouched ? "hardly any losses" : strength >= Cheap ? "some losses" : "heavy losses";

    private static string Survivors(Forecast forecast)
    {
        // Figures are lost in every defeat, so "everybody" would never be true.
        int left = Rounded(forecast.Left);
        return forecast.Left == 0 ? "nobody would come back"
            : left == 0 ? forecast.Squads == 1 ? "with little hope to get away" : "few would come back"
            : left < forecast.Squads ? $"about {left} of {forecast.Squads} squads would get away"
            : forecast.Squads == 1 ? $"but your squad {(forecast.Left == 100 ? "would" : "could")} get away"
            : forecast.Left == forecast.Squads * 100 ? "but every squad would get away"
            : "but nearly every squad would get away";
    }

    /// <summary>From hundredths.</summary>
    private static int Rounded(int hundredths) => (hundredths + 50) / 100;
}

/// <summary>Says what captains expect of a battle as soon as they know.</summary>
internal sealed partial class ForecastLabel(Expectation expectation) : Label
{
    public override void _Ready()
    {
        HorizontalAlignment = HorizontalAlignment.Center;
        AutowrapMode = TextServer.AutowrapMode.WordSmart;
        Resized += Tell;
        Tell();
    }

    public override void _Process(double delta)
    {
        if (expectation.Forecast is not null)
        {
            Tell();
        }
    }

    private void Tell()
    {
        Text = ForecastText.Broken(ForecastText.Describe(expectation.Forecast), Size.X, line => GetThemeFont("font").GetStringSize(line, fontSize: GetThemeFontSize("font_size")).X);
        AddThemeColorOverride("font_color", Banner.ColorOf(expectation.Forecast is { } forecast ? ForecastText.DangerOf(forecast) : Danger.Unknown));
        SetProcess(expectation.Forecast is null);
    }
}
