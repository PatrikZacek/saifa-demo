using Saifa.Bridge;
using Saifa.Fleet;

namespace Saifa.Api;

internal sealed record RobotView(string Name, bool Online, string Status, string ExtendedStatus, double StateOfCharge,
    int X, int Y, int Heading, double LocalizationScore, double Temperature);

/// <summary>What the API reads from and asks of the running SAIFA.</summary>
internal interface ISaifaRuntime
{
    IReadOnlyList<RobotView> Robots { get; }
    IReadOnlyList<OutputState> Outputs { get; }
    IReadOnlyList<Job> Jobs { get; }
    IReadOnlyList<JournalEntry> Log(int count);
    Task<string> QueueTransportAsync(string pickup, string dropoff, CancellationToken cancellation);
}
