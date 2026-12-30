using Xunit;
using Saifa.Arcl;
using Saifa.Fleet;

namespace Saifa.Fleet.Tests;

public sealed class PolicyTests
{
    private static readonly RobotStatus Docked = RobotStatus.Unknown.Apply("Status: DockingState: Docked ForcedState: Unforced ChargeState: Float");
    private static readonly RobotStatus Driving = RobotStatus.Unknown.Apply("Status: Going to line");

    [Fact]
    public void Spare_is_the_first_other_docked_robot()
    {
        var spare = SparePolicy.ChooseSpare("R1", [new("R1", true, Driving), new("R2", true, Driving), new("R3", true, Docked)]);
        Assert.Equal("R3", spare?.Name);
    }

    [Fact]
    public void Spare_is_the_docked_robot_with_the_most_charge()
    {
        RobotStatus Charged(double soc) => Docked.Apply("StateOfCharge: " + soc.ToString(System.Globalization.CultureInfo.InvariantCulture));
        var spare = SparePolicy.ChooseSpare("R1", [new("R1", true, Driving), new("R2", true, Charged(41.5)), new("R3", true, Charged(96.0)), new("R4", true, Charged(96.0))]);
        Assert.Equal("R3", spare?.Name);
    }

    [Fact]
    public void No_spare_with_a_single_robot_online() =>
        Assert.Null(SparePolicy.ChooseSpare("R1", [new("R1", true, Driving), new("R2", false, Docked)]));

    [Fact]
    public void Robot_that_took_the_job_is_never_its_own_spare() =>
        Assert.Null(SparePolicy.ChooseSpare("r1", [new("R1", true, Docked), new("R2", true, Driving)]));

    [Fact]
    public void Spare_must_still_be_docked_when_the_delay_ends()
    {
        Assert.True(SparePolicy.StillAvailable(new("R2", true, Docked)));
        Assert.False(SparePolicy.StillAvailable(new("R2", true, Driving)));
        Assert.False(SparePolicy.StillAvailable(new("R2", false, Docked)));
        Assert.False(SparePolicy.StillAvailable(null));
    }

    [Fact]
    public void Offline_spare_is_replaced_by_another_docked_robot()
    {
        FleetRobot offline = new("R1", false, Docked);
        Assert.Equal("R2", SparePolicy.ReplaceOffline(offline, "R3", [offline, new("R2", true, Docked), new("R3", true, Driving)])?.Name);
        Assert.Null(SparePolicy.ReplaceOffline(offline, "R3", [offline, new("R2", true, Driving), new("R3", true, Driving)]));
    }

    [Fact]
    public void Spare_that_is_still_online_is_not_replaced()
    {
        FleetRobot docked = new("R1", true, Docked), driving = new("R1", true, Driving), other = new("R2", true, Docked);
        Assert.Null(SparePolicy.ReplaceOffline(docked, "R3", [docked, other, new("R3", true, Driving)]));
        Assert.Null(SparePolicy.ReplaceOffline(driving, "R3", [driving, other, new("R3", true, Driving)]));
    }

    [Theory]
    [InlineData("Parked", "Parking|Parking: storage", true)]
    [InlineData("Parked", "waitstorage", false)]
    [InlineData("Parked", "Parking|Parking: Standby2", false)]
    [InlineData("Going to storage", "Going to storage", false)]
    public void Robot_parked_at_storage_is_docked(string status, string extended, bool dock) =>
        Assert.Equal(dock, DockPolicy.ShouldDock(RobotStatus.Unknown.Apply("Status: " + status).Apply("ExtendedStatusForHumans: " + extended), "storage"));
}
