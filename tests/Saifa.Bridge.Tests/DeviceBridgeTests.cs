using Xunit;
using Saifa.Arcl;
using Saifa.Bridge;
using Saifa.Modbus;

namespace Saifa.Bridge.Tests;

public sealed class DeviceBridgeTests
{
    private static readonly CancellationToken Cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(20)).Token;

    [Fact]
    public async Task Robot_request_opens_the_door_and_is_confirmed()
    {
        await using var device = new FakeModbusDevice();
        var bridge = Bridge(device, TimeSpan.FromSeconds(5));

        var result = await bridge.HandleAsync("R1", new DeviceCommand("storage", 0, true), Cancellation);

        Assert.True(result.Confirmed);
        Assert.True(device[0]);
        var state = Assert.Single(bridge.Outputs);
        Assert.Equal((true, 1, (string?)null), (state.Value, state.Writes, state.LastError));
        Assert.NotNull(state.ConfirmedAt);
    }

    [Fact]
    public async Task Duplicate_request_causes_no_write()
    {
        await using var device = new FakeModbusDevice();
        var bridge = Bridge(device, TimeSpan.FromSeconds(5));
        await bridge.HandleAsync("R1", new DeviceCommand("storage", 0, true), Cancellation);

        var again = await bridge.HandleAsync("R1", new DeviceCommand("storage", 0, true), Cancellation);

        Assert.Equal(RouteKind.Duplicate, again.Route.Kind);
        Assert.Equal(1, device.WritesReceived);
    }

    [Fact]
    public async Task Unconfirmed_write_is_reported_and_can_be_retried()
    {
        await using var device = new FakeModbusDevice { WritesToIgnore = int.MaxValue };
        var bridge = Bridge(device, TimeSpan.FromMilliseconds(100));

        var failed = await bridge.HandleAsync("R1", new DeviceCommand("storage", 0, true), Cancellation);
        Assert.False(failed.Confirmed);
        Assert.Contains("did not confirm", failed.Error);
        Assert.NotNull(Assert.Single(bridge.Outputs).LastError);

        device.WritesToIgnore = 0;
        var retried = await bridge.HandleAsync("R1", new DeviceCommand("storage", 0, true), Cancellation);
        Assert.True(retried.Confirmed);
        Assert.Null(Assert.Single(bridge.Outputs).LastError);
    }

    [Fact]
    public async Task Unreachable_device_is_reported()
    {
        int port;
        await using (var gone = new FakeModbusDevice()) port = gone.Port;
        var definition = new DeviceDefinition("storage", "127.0.0.1", port, [new OutputDefinition(0, "door")]);
        var bridge = new DeviceBridge([definition], (d, c) => ModbusClient.ConnectAsync(d.Host, d.Port, c), TimeProvider.System);

        var result = await bridge.HandleAsync("R1", new DeviceCommand("storage", 0, true), Cancellation);

        Assert.False(result.Confirmed);
        Assert.NotNull(result.Error);
    }

    private static DeviceBridge Bridge(FakeModbusDevice device, TimeSpan timeout) =>
        new([new DeviceDefinition("storage", "127.0.0.1", device.Port, [new OutputDefinition(0, "door")])],
            (_, cancellation) => device.ConnectAsync(cancellation), TimeProvider.System, timeout);
}
