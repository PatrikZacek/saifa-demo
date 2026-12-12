namespace Saifa.Api;

internal sealed record JournalEntry(DateTimeOffset At, string Source, string Message);

/// <summary>The operator log the original showed in its main window, kept in memory.</summary>
internal sealed class Journal(TimeProvider time, int capacity = 500)
{
    private readonly LinkedList<JournalEntry> entries = new();
    private readonly Lock gate = new();

    public void Write(string source, string message)
    {
        lock (gate)
        {
            entries.AddLast(new JournalEntry(time.GetUtcNow(), source, message));
            while (entries.Count > capacity) entries.RemoveFirst();
        }
    }

    public IReadOnlyList<JournalEntry> Recent(int count)
    {
        lock (gate) return entries.Reverse().Take(count).ToList();
    }
}
