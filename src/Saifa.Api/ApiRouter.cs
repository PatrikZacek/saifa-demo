using System.Net;
using System.Text.Json;

namespace Saifa.Api;

internal sealed record ApiResponse(int Status, string Body);

internal sealed record TransportRequest(string? Pickup, string? Dropoff);

/// <summary>Maps HTTP requests to <see cref="SaifaApi"/> operations.</summary>
internal sealed class ApiRouter(SaifaApi api)
{
    public async Task<ApiResponse> HandleAsync(string method, string path, string body, CancellationToken cancellation)
    {
        var route = path.TrimEnd('/').ToLowerInvariant();
        try
        {
            return (method, route) switch
            {
                ("GET", "/api/robots") => Ok(api.GetRobots()),
                ("GET", "/api/devices") => Ok(api.GetDevices()),
                ("GET", "/api/jobs") => Ok(api.GetJobs()),
                ("GET", "/api/log") => Ok(api.GetLog()),
                ("POST", "/api/jobs") => await QueueAsync(body, cancellation),
                (_, "/api/robots" or "/api/devices" or "/api/jobs" or "/api/log") => Error(HttpStatusCode.MethodNotAllowed, "Method not allowed."),
                _ => Error(HttpStatusCode.NotFound, "Not found."),
            };
        }
        catch (ArgumentException error) { return Error(HttpStatusCode.BadRequest, error.Message); }
        catch (InvalidOperationException error) { return Error(HttpStatusCode.ServiceUnavailable, error.Message); }
    }

    private async Task<ApiResponse> QueueAsync(string body, CancellationToken cancellation)
    {
        TransportRequest? request;
        try { request = JsonSerializer.Deserialize<TransportRequest>(body, SaifaOptions.Json); }
        catch (JsonException) { return Error(HttpStatusCode.BadRequest, "Body must be JSON with pickup and dropoff."); }
        if (string.IsNullOrWhiteSpace(request?.Pickup) || string.IsNullOrWhiteSpace(request.Dropoff))
            return Error(HttpStatusCode.BadRequest, "Pickup and dropoff are required.");
        return new ApiResponse(202, await api.QueueTransport(request.Pickup, request.Dropoff, cancellation));
    }

    private static ApiResponse Ok(string body) => new(200, body);

    private static ApiResponse Error(HttpStatusCode status, string message) =>
        new((int)status, JsonSerializer.Serialize(new { error = message }, SaifaOptions.Json));
}
