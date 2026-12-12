using Saifa.Arcl;
using Saifa.Modbus;

namespace Saifa.Bridge;

public sealed record BridgeResult(Route Route, bool Confirmed, int Writes, string? Error);

/// <summary>
/// Executes robot device requests: routes them, writes the coil and waits for the readback.
/// Writes to one device run one at a time. The original confirmation timeout was 50 s.
/// </summary>
public sealed class DeviceBridge
{
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(50);

    private readonly CommandRouter router;
    private readonly Func<DeviceDefinition, CancellationToken, Task<ModbusClient>> connect;
    private readonly TimeProvider time;
    private readonly TimeSpan timeout;
    private readonly Dictionary<string, SemaphoreSlim> deviceLocks;
    private readonly Dictionary<(string, int), OutputState> states = new();
    private readonly Lock gate = new();

    public DeviceBridge(IReadOnlyList<DeviceDefinition> devices,
        Func<DeviceDefinition, CancellationToken, Task<ModbusClient>> connect, TimeProvider time, TimeSpan? timeout = null)
    {
        router = new CommandRouter(devices);
        this.connect = connect;
        this.time = time;
        this.timeout = timeout ?? DefaultTimeout;
        deviceLocks = devices.ToDictionary(d => d.Name, _ => new SemaphoreSlim(1, 1), StringComparer.OrdinalIgnoreCase);
        foreach (var device in devices)
            foreach (var output in device.Outputs)
                states[(device.Name, output.Output)] = new OutputState(device.Name, output.Output, output.Kind, null, 0, null, null);
    }

    public IReadOnlyList<OutputState> Outputs
    {
        get { lock (gate) return states.Values.OrderBy(s => s.Device).ThenBy(s => s.Output).ToList(); }
    }

    public async Task<BridgeResult> HandleAsync(string robot, DeviceCommand command, CancellationToken cancellation)
    {
        var route = router.Route(robot, command);
        if (route.Kind != RouteKind.Write) return new BridgeResult(route, false, 0, null);

        var device = route.Device!;
        var gateForDevice = deviceLocks[device.Name];
        await gateForDevice.WaitAsync(cancellation);
        try
        {
            await using var client = await connect(device, cancellation);
            var writes = await CoilWriter.SetAsync(client, (ushort)command.Output, command.Open, timeout, time, cancellation);
            Update(device.Name, command.Output, s => s with { Value = command.Open, Writes = s.Writes + writes, LastError = null, ConfirmedAt = time.GetUtcNow() });
            return new BridgeResult(route, true, writes, null);
        }
        catch (Exception error) when (error is TimeoutException or ModbusException or IOException or System.Net.Sockets.SocketException)
        {
            router.Forget(robot);
            Update(device.Name, command.Output, s => s with { LastError = error.Message });
            return new BridgeResult(route, false, 0, error.Message);
        }
        finally { gateForDevice.Release(); }
    }

    private void Update(string device, int output, Func<OutputState, OutputState> change)
    {
        lock (gate) states[(device, output)] = change(states[(device, output)]);
    }
}
