using Saifa.Arcl;

namespace Saifa.Bridge;

public enum RouteKind { Write, Duplicate, UnknownDevice, UnknownOutput }

public sealed record Route(RouteKind Kind, string Robot, DeviceCommand Command, DeviceDefinition? Device = null);

/// <summary>
/// Decides what a robot's device request should do. A robot repeating its last request is ignored,
/// because robots resend ARCL text; any other request replaces the robot's last one.
/// </summary>
public sealed class CommandRouter(IReadOnlyList<DeviceDefinition> devices)
{
    private readonly Dictionary<string, DeviceCommand> last = new(StringComparer.OrdinalIgnoreCase);
    private readonly Lock gate = new();

    public Route Route(string robot, DeviceCommand command)
    {
        lock (gate)
        {
            if (last.TryGetValue(robot, out var previous) && Same(previous, command))
                return new Route(RouteKind.Duplicate, robot, command);
            last[robot] = command;
        }

        var device = devices.FirstOrDefault(d => d.Name.Equals(command.Device, StringComparison.OrdinalIgnoreCase));
        if (device is null) return new Route(RouteKind.UnknownDevice, robot, command);
        if (device.Find(command.Output) is null) return new Route(RouteKind.UnknownOutput, robot, command, device);
        return new Route(RouteKind.Write, robot, command, device);
    }

    /// <summary>Forgets the robot's last request, so that it can be repeated after a failed write.</summary>
    public void Forget(string robot)
    {
        lock (gate) last.Remove(robot);
    }

    private static bool Same(DeviceCommand a, DeviceCommand b) =>
        a.Device.Equals(b.Device, StringComparison.OrdinalIgnoreCase) && a.Output == b.Output && a.Open == b.Open;
}
