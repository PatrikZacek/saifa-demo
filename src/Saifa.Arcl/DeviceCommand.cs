namespace Saifa.Arcl;

/// <summary>
/// A request a robot sends with an ARCLSendText task when it reaches a goal, for example
/// "smtsklad_open" or "smtsklad_0_close": device name, output index and the requested state.
/// Without an index the request targets output 0, as in the original SAIFA.
/// </summary>
public sealed record DeviceCommand(string Device, int Output, bool Open)
{
    public static bool TryParse(string line, out DeviceCommand command)
    {
        command = null!;
        var parts = line.Trim().Split('_', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length is < 2 or > 3) return false;
        if (parts.Any(part => part.Contains(' ') || part.Contains(':'))) return false;

        bool? open = parts[^1].ToLowerInvariant() switch { "open" => true, "close" => false, _ => null };
        if (open is null) return false;

        var output = 0;
        if (parts.Length == 3 && (!int.TryParse(parts[1], out output) || output < 0)) return false;

        command = new DeviceCommand(parts[0], output, open.Value);
        return true;
    }

    public override string ToString() => $"{Device}_{Output}_{(Open ? "open" : "close")}";
}
