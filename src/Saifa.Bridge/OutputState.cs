namespace Saifa.Bridge;

/// <summary>What SAIFA last confirmed for one device output.</summary>
public sealed record OutputState(string Device, int Output, string Kind, bool? Value, int Writes, string? LastError, DateTimeOffset? ConfirmedAt);
