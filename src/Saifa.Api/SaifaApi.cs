using System.Runtime.CompilerServices;
using System.Text.Json;

[assembly: InternalsVisibleTo("Saifa.Api.Tests")]

namespace Saifa.Api;

/// <summary>
/// The SAIFA API. Its public methods are the declared operations: each answers JSON.
/// Adding a public method here changes the API surface that the reference contract checks.
/// </summary>
public sealed class SaifaApi
{
    private readonly ISaifaRuntime runtime;

    internal SaifaApi(ISaifaRuntime runtime) => this.runtime = runtime;

    public string GetRobots() => Json(runtime.Robots);

    public string GetDevices() => Json(runtime.Outputs);

    public string GetJobs() => Json(runtime.Jobs.OrderByDescending(job => job.QueuedAt));

    public string GetLog() => Json(runtime.Log(200));

    public async Task<string> QueueTransport(string pickup, string dropoff, CancellationToken cancellation)
    {
        var jobId = await runtime.QueueTransportAsync(pickup, dropoff, cancellation);
        return Json(new { jobId, pickup, dropoff });
    }

    private static string Json<T>(T value) => JsonSerializer.Serialize(value, SaifaOptions.Json);
}
