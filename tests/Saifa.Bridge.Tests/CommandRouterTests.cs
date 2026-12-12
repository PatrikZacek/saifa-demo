using Xunit;
using Saifa.Arcl;
using Saifa.Bridge;

namespace Saifa.Bridge.Tests;

public sealed class CommandRouterTests
{
    private readonly CommandRouter router = new([new DeviceDefinition("storage", "127.0.0.1", 502, [new OutputDefinition(0, "door")])]);

    [Fact]
    public void Known_output_is_written() =>
        Assert.Equal(RouteKind.Write, router.Route("R1", new DeviceCommand("STORAGE", 0, true)).Kind);

    [Fact]
    public void Repeated_request_from_the_same_robot_is_a_duplicate()
    {
        router.Route("R1", new DeviceCommand("storage", 0, true));
        Assert.Equal(RouteKind.Duplicate, router.Route("r1", new DeviceCommand("storage", 0, true)).Kind);
    }

    [Fact]
    public void Same_request_from_another_robot_is_written()
    {
        router.Route("R1", new DeviceCommand("storage", 0, true));
        Assert.Equal(RouteKind.Write, router.Route("R2", new DeviceCommand("storage", 0, true)).Kind);
    }

    [Fact]
    public void A_different_request_replaces_the_last_one()
    {
        router.Route("R1", new DeviceCommand("storage", 0, true));
        router.Route("R1", new DeviceCommand("storage", 0, false));
        Assert.Equal(RouteKind.Write, router.Route("R1", new DeviceCommand("storage", 0, true)).Kind);
    }

    [Fact]
    public void Forgotten_request_can_be_repeated()
    {
        router.Route("R1", new DeviceCommand("storage", 0, true));
        router.Forget("R1");
        Assert.Equal(RouteKind.Write, router.Route("R1", new DeviceCommand("storage", 0, true)).Kind);
    }

    [Fact]
    public void Unknown_device_and_output_are_reported()
    {
        Assert.Equal(RouteKind.UnknownDevice, router.Route("R1", new DeviceCommand("oven", 0, true)).Kind);
        Assert.Equal(RouteKind.UnknownOutput, router.Route("R2", new DeviceCommand("storage", 4, true)).Kind);
    }
}
