using Xunit;
using System.Text.Json;
using Saifa.Api;
using Saifa.Bridge;
using Saifa.Fleet;

namespace Saifa.Api.Tests;

public sealed class ApiTests
{
    private readonly FakeRuntime runtime = new();
    private readonly ApiRouter router;

    public ApiTests() => router = new ApiRouter(new SaifaApi(runtime));

    [Fact]
    public async Task Robots_are_listed()
    {
        var response = await router.HandleAsync("GET", "/api/robots", "", CancellationToken.None);
        Assert.Equal(200, response.Status);
        var robot = JsonDocument.Parse(response.Body).RootElement[0];
        Assert.Equal("R1", robot.GetProperty("name").GetString());
        Assert.Equal(88.5, robot.GetProperty("stateOfCharge").GetDouble());
    }

    [Fact]
    public async Task Devices_jobs_and_log_are_listed()
    {
        foreach (var path in new[] { "/api/devices", "/api/jobs/", "/API/log" })
            Assert.Equal(200, (await router.HandleAsync("GET", path, "", CancellationToken.None)).Status);
    }

    [Fact]
    public async Task Transport_is_queued()
    {
        var response = await router.HandleAsync("POST", "/api/jobs", "{\"pickup\":\"storage\",\"dropoff\":\"line\"}", CancellationToken.None);
        Assert.Equal(202, response.Status);
        Assert.Equal("SAIFA_1", JsonDocument.Parse(response.Body).RootElement.GetProperty("jobId").GetString());
        Assert.Equal(("storage", "line"), runtime.Queued.Single());
    }

    [Theory]
    [InlineData("{\"pickup\":\"storage\"}")]
    [InlineData("not json")]
    public async Task Incomplete_transport_is_refused(string body) =>
        Assert.Equal(400, (await router.HandleAsync("POST", "/api/jobs", body, CancellationToken.None)).Status);

    [Fact]
    public async Task Transport_without_fleet_manager_is_unavailable()
    {
        runtime.FleetConnected = false;
        Assert.Equal(503, (await router.HandleAsync("POST", "/api/jobs", "{\"pickup\":\"a\",\"dropoff\":\"b\"}", CancellationToken.None)).Status);
    }

    [Theory]
    [InlineData("GET", "/api/nothing", 404)]
    [InlineData("DELETE", "/api/jobs", 405)]
    public async Task Unknown_requests_are_refused(string method, string path, int status) =>
        Assert.Equal(status, (await router.HandleAsync(method, path, "", CancellationToken.None)).Status);

    [Fact]
    public void Api_surface_is_the_declared_contract()
    {
        var operations = typeof(SaifaApi).Assembly.GetExportedTypes()
            .SelectMany(type => type.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.DeclaredOnly)
                .Select(method => $"{type.FullName}.{method.Name}"))
            .Order(StringComparer.Ordinal);
        Assert.Equal(
            ["Saifa.Api.SaifaApi.GetDevices", "Saifa.Api.SaifaApi.GetJobs", "Saifa.Api.SaifaApi.GetLog", "Saifa.Api.SaifaApi.GetRobots", "Saifa.Api.SaifaApi.QueueTransport"],
            operations);
    }

    private sealed class FakeRuntime : ISaifaRuntime
    {
        public bool FleetConnected { get; set; } = true;
        public List<(string, string)> Queued { get; } = [];

        public IReadOnlyList<RobotView> Robots { get; } = [new("R1", true, "Parked", "Parking", 88.5, 1000, 2000, 90, 0.8, 30)];
        public IReadOnlyList<OutputState> Outputs { get; } = [new("storage", 0, "door", true, 1, null, DateTimeOffset.UnixEpoch)];
        public IReadOnlyList<Job> Jobs { get; } = [new("SAIFA_0", "storage", "line", "R1", JobState.Completed, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch)];
        public IReadOnlyList<JournalEntry> Log(int count) => [new(DateTimeOffset.UnixEpoch, "saifa", "Started")];

        public Task<string> QueueTransportAsync(string pickup, string dropoff, CancellationToken cancellation)
        {
            if (!FleetConnected) throw new InvalidOperationException("The fleet manager is not connected.");
            Queued.Add((pickup, dropoff));
            return Task.FromResult($"SAIFA_{Queued.Count}");
        }
    }
}
