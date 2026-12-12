namespace Saifa.Fleet;

/// <summary>
/// One "QueueUpdate:" line from the fleet manager, for example
/// <c>QueueUpdate: DROPOFF12 OS2_12 20 Completed None Goal "storage" "R1" 01/08/2019 10:23:16 0</c>.
/// Fields after the robot name are ignored.
/// </summary>
public sealed record QueueUpdate(string SegmentId, string JobId, int Priority, string Status, string Substatus, string Goal, string? Robot)
{
    public const string Prefix = "QueueUpdate:";

    public bool IsDropoff => SegmentId.StartsWith("DROPOFF", StringComparison.OrdinalIgnoreCase);
    public bool IsPickup => SegmentId.StartsWith("PICKUP", StringComparison.OrdinalIgnoreCase);

    public static bool TryParse(string line, out QueueUpdate update)
    {
        update = null!;
        if (!line.StartsWith(Prefix, StringComparison.Ordinal)) return false;
        var tokens = Tokenize(line[Prefix.Length..]);
        if (tokens.Count < 8 || !int.TryParse(tokens[2], out var priority) || tokens[5] != "Goal") return false;
        var robot = tokens[7] is "" or "None" ? null : tokens[7];
        update = new QueueUpdate(tokens[0], tokens[1], priority, tokens[3], tokens[4], tokens[6], robot);
        return true;
    }

    private static List<string> Tokenize(string text)
    {
        var tokens = new List<string>();
        var i = 0;
        while (i < text.Length)
        {
            if (char.IsWhiteSpace(text[i])) { i++; continue; }
            if (text[i] == '"')
            {
                var end = text.IndexOf('"', i + 1);
                if (end < 0) end = text.Length;
                tokens.Add(text[(i + 1)..end]);
                i = end + 1;
                continue;
            }
            var start = i;
            while (i < text.Length && !char.IsWhiteSpace(text[i])) i++;
            tokens.Add(text[start..i]);
        }
        return tokens;
    }
}
