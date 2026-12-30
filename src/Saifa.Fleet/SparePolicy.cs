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
    /// Chooses again when the spare went offline during the delay. A spare that is online but has left its dock is not
    /// replaced: it took a job of its own, and that assignment sends a spare already.
    /// </summary>
    public static FleetRobot? ReplaceOffline(FleetRobot? spare, string assigned, IReadOnlyList<FleetRobot> robots) =>
        spare is { Online: false } ? ChooseSpare(assigned, robots) : null;
}
