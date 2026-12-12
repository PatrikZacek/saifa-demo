namespace Saifa.Arcl;

/// <summary>Text commands SAIFA sends over ARCL.</summary>
public static class ArclCommands
{
    public const string Status = "status";
    public const string Dock = "dock";

    /// <summary>Sends a robot to a goal through the queue, as the original "qd smtsklad".</summary>
    public static string QueueDropoff(string goal) => $"queueDropoff {Goal(goal)}";

    /// <summary>Queues a transport on the fleet manager: pickup goal, dropoff goal, priorities and job id.</summary>
    public static string QueuePickupDropoff(string pickup, string dropoff, string jobId, int pickupPriority = 10, int dropoffPriority = 20) =>
        $"queuePickupDropoff {Goal(pickup)} {Goal(dropoff)} {pickupPriority} {dropoffPriority} {Goal(jobId)}";

    private static string Goal(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Any(char.IsWhiteSpace))
            throw new ArgumentException($"'{value}' is not a valid ARCL goal or job id.", nameof(value));
        return value;
    }
}
