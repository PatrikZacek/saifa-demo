using System.Text.Json;
using Saifa.Bridge;

namespace Saifa.Api;

internal sealed record EndpointOptions(string Host, int Port, string Password);

internal sealed record RobotOptions(string Name, string Host, int Port, string Password);

/// <summary>SAIFA configuration: the robots, the fleet manager, the devices and the timing the original kept in config.ini.</summary>
internal sealed record SaifaOptions
{
    public IReadOnlyList<RobotOptions> Robots { get; init; } = [];
    public EndpointOptions? FleetManager { get; init; }
    public IReadOnlyList<DeviceDefinition> Devices { get; init; } = [];
    public string StorageGoal { get; init; } = "storage";
    public double SpareDelaySeconds { get; init; } = 60;
    public double OutputTimeoutSeconds { get; init; } = 50;
    public double StatusIntervalSeconds { get; init; } = 1;
    public double ReconnectSeconds { get; init; } = 5;
    public string ApiPrefix { get; init; } = "http://127.0.0.1:5190/";

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public static SaifaOptions Load(string path) =>
        JsonSerializer.Deserialize<SaifaOptions>(File.ReadAllText(path), Json)
        ?? throw new InvalidDataException($"{path} is empty.");
}
