using Xunit;
using Saifa.Modbus;

namespace Saifa.Modbus.Tests;

public sealed class CoilWriterTests
{
    private static readonly CancellationToken Cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(20)).Token;

    [Fact]
    public async Task Coil_is_written_and_confirmed()
    {
        await using var device = new FakeModbusDevice();
        await using var client = await device.ConnectAsync(Cancellation);

        var writes = await CoilWriter.SetAsync(client, 2, true, TimeSpan.FromSeconds(5), TimeProvider.System, Cancellation);

        Assert.Equal(1, writes);
        Assert.True(device[2]);
    }

    [Fact]
    public async Task Coil_already_in_state_is_not_written()
    {
        await using var device = new FakeModbusDevice { [1] = true };
        await using var client = await device.ConnectAsync(Cancellation);

        Assert.Equal(0, await CoilWriter.SetAsync(client, 1, true, TimeSpan.FromSeconds(5), TimeProvider.System, Cancellation));
        Assert.Equal(0, device.WritesReceived);
    }

    [Fact]
    public async Task Ignored_writes_are_retried_until_the_readback_matches()
    {
        await using var device = new FakeModbusDevice { WritesToIgnore = 2 };
        await using var client = await device.ConnectAsync(Cancellation);

        var writes = await CoilWriter.SetAsync(client, 0, true, TimeSpan.FromSeconds(5), TimeProvider.System, Cancellation, TimeSpan.FromMilliseconds(1));

        Assert.Equal(3, writes);
        Assert.True(device[0]);
    }

    [Fact]
    public async Task Coil_that_never_confirms_times_out()
    {
        await using var device = new FakeModbusDevice { WritesToIgnore = int.MaxValue };
        await using var client = await device.ConnectAsync(Cancellation);

        await Assert.ThrowsAsync<TimeoutException>(() =>
            CoilWriter.SetAsync(client, 0, true, TimeSpan.FromMilliseconds(150), TimeProvider.System, Cancellation, TimeSpan.FromMilliseconds(5)));
        Assert.False(device[0]);
    }

    [Fact]
    public async Task Device_exception_is_reported()
    {
        await using var device = new FakeModbusDevice { RefuseEverything = true };
        await using var client = await device.ConnectAsync(Cancellation);

        var error = await Assert.ThrowsAsync<ModbusException>(() => client.ReadCoilsAsync(0, 1, Cancellation));
        Assert.Equal(0x02, error.ExceptionCode);
    }
}
