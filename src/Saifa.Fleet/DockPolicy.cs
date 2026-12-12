using Saifa.Arcl;

namespace Saifa.Fleet;

/// <summary>
/// A robot parked at the storage goal is sent to its dock, unless it is waiting there on purpose
/// (its extended status names "wait" plus the storage goal). The original checked this 3 s after the status changed.
/// </summary>
public static class DockPolicy
{
    public static readonly TimeSpan Delay = TimeSpan.FromSeconds(3);

    public static bool ShouldDock(RobotStatus status, string storageGoal) =>
        status.Status.Contains("Parked", StringComparison.OrdinalIgnoreCase)
        && status.ExtendedStatus.Contains(storageGoal, StringComparison.OrdinalIgnoreCase)
        && !status.ExtendedStatus.Contains("wait" + storageGoal, StringComparison.OrdinalIgnoreCase);
}
