namespace Saifa.Fleet;

/// <summary>
/// When a robot takes a job and another robot is online, SAIFA sends a docked spare robot to the
/// storage goal after a delay, so the next transport can start from storage. The original sent
/// "qd smtsklad" to the first docked robot other than the one that took the job; the spare is now
/// the docked robot with the most charge, so a robot that has just come back to charge stays docked.
/// </summary>
public static class SparePolicy
{
    /// <summary>
    /// Chooses the spare for a job just assigned to <paramref name="assigned"/>: the docked robot with the
    /// highest state of charge, the earlier one in configuration order on a tie.
    /// </summary>
    public static FleetRobot? ChooseSpare(string assigned, IReadOnlyList<FleetRobot> robots)
    {
        if (robots.Count(robot => robot.Online) < 2) return null;
        return robots.Where(robot => robot.Online
                && !robot.Name.Equals(assigned, StringComparison.OrdinalIgnoreCase)
                && robot.Status.IsDocked)
            .MaxBy(robot => robot.Status.StateOfCharge);
    }

    /// <summary>Checked again when the delay ends: the spare must still be online and docked.</summary>
    public static bool StillAvailable(FleetRobot? spare) => spare is { Online: true } && spare.Status.IsDocked;

    /// <summary>
    /// Another docked robot for a spare that lost its connection while it waited. Null when the spare is still connected:
    /// if it left its dock, it took a job itself and that job sends its own spare.
    /// </summary>
    public static FleetRobot? Substitute(string spare, string assigned, IReadOnlyList<FleetRobot> robots)
    {
        var connected = robots.Any(robot => robot.Online && robot.Name == spare);
        return connected ? null : ChooseSpare(assigned, robots);
    }
}
