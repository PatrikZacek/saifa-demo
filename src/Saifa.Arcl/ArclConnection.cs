using System.Net.Sockets;
using System.Text;

namespace Saifa.Arcl;

/// <summary>
/// A line-based ARCL session over a stream: answers the password prompt, then sends commands
/// and reads lines. Robots and the fleet manager speak the same protocol.
/// </summary>
public sealed class ArclConnection : IAsyncDisposable
{
    private readonly Stream stream;
    private readonly StreamReader reader;
    private readonly StreamWriter writer;
    private readonly SemaphoreSlim writeLock = new(1, 1);

    public ArclConnection(Stream stream)
    {
        this.stream = stream;
        reader = new StreamReader(stream, Encoding.ASCII, false, 1024, leaveOpen: true);
        writer = new StreamWriter(stream, Encoding.ASCII, 1024, leaveOpen: true) { NewLine = "\r\n", AutoFlush = true };
    }

    public static async Task<ArclConnection> ConnectAsync(string host, int port, string password, CancellationToken cancellation)
    {
        var client = new TcpClient { NoDelay = true };
        try
        {
            await client.ConnectAsync(host, port, cancellation);
            var connection = new ArclConnection(client.GetStream());
            await connection.LoginAsync(password, cancellation);
            return connection;
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    /// <summary>Waits for the "Enter password:" prompt, sends the password and waits for "End of commands".</summary>
    public async Task LoginAsync(string password, CancellationToken cancellation)
    {
        await ExpectAsync(line => line.StartsWith("Enter password", StringComparison.OrdinalIgnoreCase), cancellation);
        await SendAsync(password, cancellation);
        await ExpectAsync(line => line.StartsWith("End of commands", StringComparison.OrdinalIgnoreCase), cancellation);
    }

    public async Task SendAsync(string command, CancellationToken cancellation)
    {
        await writeLock.WaitAsync(cancellation);
        try { await writer.WriteLineAsync(command.AsMemory(), cancellation); }
        finally { writeLock.Release(); }
    }

    /// <summary>Reads the next line, or null when the peer closed the connection.</summary>
    public async Task<string?> ReadLineAsync(CancellationToken cancellation) =>
        await reader.ReadLineAsync(cancellation);

    private async Task ExpectAsync(Func<string, bool> match, CancellationToken cancellation)
    {
        while (await ReadLineAsync(cancellation) is { } line)
        {
            if (line.StartsWith("Bad password", StringComparison.OrdinalIgnoreCase))
                throw new UnauthorizedAccessException("ARCL rejected the password.");
            if (match(line)) return;
        }
        throw new IOException("ARCL connection closed during login.");
    }

    public async ValueTask DisposeAsync()
    {
        writeLock.Dispose();
        reader.Dispose();
        await writer.DisposeAsync();
        await stream.DisposeAsync();
    }
}
