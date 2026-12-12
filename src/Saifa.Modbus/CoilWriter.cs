namespace Saifa.Modbus;

/// <summary>
/// Sets a coil and confirms it by reading it back, retrying the write until the readback matches
/// or the timeout passes. This is the behaviour of the original SetOutput.
/// </summary>
public static class CoilWriter
{
    public static readonly TimeSpan DefaultRetryInterval = TimeSpan.FromMilliseconds(10);

    /// <returns>The number of writes that were needed (0 when the coil already had the value).</returns>
    public static async Task<int> SetAsync(ModbusClient client, ushort address, bool value, TimeSpan timeout,
        TimeProvider time, CancellationToken cancellation, TimeSpan? retryInterval = null)
    {
        var started = time.GetTimestamp();
        var writes = 0;
        while (true)
        {
            var current = (await client.ReadCoilsAsync(address, 1, cancellation))[0];
            if (current == value) return writes;
            if (time.GetElapsedTime(started) >= timeout)
                throw new TimeoutException($"Coil {address} did not confirm {(value ? "ON" : "OFF")} within {timeout.TotalSeconds:0.#} s.");

            await client.WriteSingleCoilAsync(address, value, cancellation);
            writes++;
            await Task.Delay(retryInterval ?? DefaultRetryInterval, time, cancellation);
        }
    }
}
