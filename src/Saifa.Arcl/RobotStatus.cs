using System.Globalization;

namespace Saifa.Arcl;

/// <summary>Robot pose in map millimetres and heading in degrees, as reported by "Location:".</summary>
public readonly record struct RobotLocation(int X, int Y, int Heading);

/// <summary>
/// The last known state of one robot, built from the lines a robot answers to "status".
/// Mirrors the fields the original SAIFA kept for each robot.
/// </summary>
public sealed record RobotStatus
{
    public static readonly RobotStatus Unknown = new();

    public string Status { get; init; } = "";
    public string ExtendedStatus { get; init; } = "";
    public double StateOfCharge { get; init; }
    public RobotLocation Location { get; init; }
    public double LocalizationScore { get; init; }
    public double Temperature { get; init; }

    public bool IsDocked => Status.Contains("Docked", StringComparison.OrdinalIgnoreCase)
        && !Status.Contains("Undocked", StringComparison.OrdinalIgnoreCase);

    /// <summary>Returns the status updated by one ARCL line, or the same status when the line carries no status field.</summary>
    public RobotStatus Apply(string line)
    {
        if (TryValue(line, "ExtendedStatusForHumans:", out var extended)) return this with { ExtendedStatus = extended };
        if (TryValue(line, "Status:", out var status)) return this with { Status = status };
        if (TryValue(line, "StateOfCharge:", out var charge) && TryNumber(charge, out var soc)) return this with { StateOfCharge = soc };
        if (TryValue(line, "LocalizationScore:", out var score) && TryNumber(score, out var ls)) return this with { LocalizationScore = ls };
        if (TryValue(line, "Temperature:", out var temperature) && TryNumber(temperature, out var t)) return this with { Temperature = t };
        if (TryValue(line, "Location:", out var location))
        {
            var parts = location.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 3 && TryNumber(parts[0], out var x) && TryNumber(parts[1], out var y) && TryNumber(parts[2], out var h))
                return this with { Location = new RobotLocation((int)Math.Round(x), (int)Math.Round(y), (int)Math.Round(h)) };
        }
        return this;
    }

    private static bool TryValue(string line, string key, out string value)
    {
        value = "";
        if (!line.StartsWith(key, StringComparison.Ordinal)) return false;
        value = line[key.Length..].Trim();
        return true;
    }

    private static bool TryNumber(string text, out double value) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
}
