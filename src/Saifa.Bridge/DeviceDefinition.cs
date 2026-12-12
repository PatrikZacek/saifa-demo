namespace Saifa.Bridge;

/// <summary>One output of a device. The output index is also its coil address, as in the original device files.</summary>
public sealed record OutputDefinition(int Output, string Kind);

/// <summary>A Modbus TCP device that robots can operate, such as a door.</summary>
public sealed record DeviceDefinition(string Name, string Host, int Port, IReadOnlyList<OutputDefinition> Outputs)
{
    public OutputDefinition? Find(int output) => Outputs.FirstOrDefault(o => o.Output == output);
}
