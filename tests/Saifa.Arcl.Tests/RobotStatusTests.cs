using Xunit;
using Saifa.Arcl;

namespace Saifa.Arcl.Tests;

public sealed class RobotStatusTests
{
    [Fact]
    public void Status_lines_build_the_robot_state()
    {
        var status = RobotStatus.Unknown;
        foreach (var line in new[]
        {
            "Status: Going to storage",
            "ExtendedStatusForHumans: Going to storage",
            "StateOfCharge: 93.7",
            "Location: 12850 -3410 87",
            "LocalizationScore: 0.81",
            "Temperature: 31",
        })
            status = status.Apply(line);

        Assert.Equal("Going to storage", status.Status);
        Assert.Equal("Going to storage", status.ExtendedStatus);
        Assert.Equal(93.7, status.StateOfCharge);
        Assert.Equal(new RobotLocation(12850, -3410, 87), status.Location);
        Assert.Equal(0.81, status.LocalizationScore);
        Assert.Equal(31, status.Temperature);
    }

    [Fact]
    public void Numbers_use_invariant_culture()
    {
        var previous = Thread.CurrentThread.CurrentCulture;
        Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("cs-CZ");
        try { Assert.Equal(86.23, RobotStatus.Unknown.Apply("StateOfCharge: 86.23").StateOfCharge); }
        finally { Thread.CurrentThread.CurrentCulture = previous; }
    }

    [Fact]
    public void Extended_status_does_not_overwrite_status()
    {
        var status = RobotStatus.Unknown.Apply("Status: Parked").Apply("ExtendedStatusForHumans: Parking|Parking: Standby2");
        Assert.Equal("Parked", status.Status);
        Assert.Equal("Parking|Parking: Standby2", status.ExtendedStatus);
    }

    [Theory]
    [InlineData("Location: 1 2")]
    [InlineData("StateOfCharge: full")]
    [InlineData("Unrelated line")]
    [InlineData("End of commands")]
    public void Unusable_lines_leave_the_state_unchanged(string line) =>
        Assert.Same(RobotStatus.Unknown, RobotStatus.Unknown.Apply(line));

    [Theory]
    [InlineData("DockingState: Docked ForcedState: Unforced ChargeState: Float", true)]
    [InlineData("DockingState: Undocked ForcedState: Unforced ChargeState: Not", false)]
    [InlineData("Going to storage", false)]
    public void Docked_is_read_from_the_status(string status, bool docked) =>
        Assert.Equal(docked, RobotStatus.Unknown.Apply("Status: " + status).IsDocked);
}
