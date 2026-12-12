using Xunit;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Saifa.Arcl;

namespace Saifa.Arcl.Tests;

public sealed class ArclConnectionTests
{
    [Fact]
    public async Task Login_then_commands_and_lines()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;

        var server = Task.Run(async () =>
        {
            using var socket = await listener.AcceptTcpClientAsync(timeout.Token);
            var stream = socket.GetStream();
            var reader = new StreamReader(stream, Encoding.ASCII);
            var writer = new StreamWriter(stream, Encoding.ASCII) { NewLine = "\r\n", AutoFlush = true };
            await writer.WriteLineAsync("Enter password:");
            Assert.Equal("adept", await reader.ReadLineAsync(timeout.Token));
            await writer.WriteLineAsync("Welcome to the server.");
            await writer.WriteLineAsync("End of commands");
            Assert.Equal("status", await reader.ReadLineAsync(timeout.Token));
            await writer.WriteLineAsync("Status: Parked");
        });

        await using var connection = await ArclConnection.ConnectAsync("127.0.0.1", port, "adept", timeout.Token);
        await connection.SendAsync(ArclCommands.Status, timeout.Token);
        Assert.Equal("Status: Parked", await connection.ReadLineAsync(timeout.Token));
        await server;
    }

    [Fact]
    public async Task Bad_password_is_reported()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var input = new MemoryStream(Encoding.ASCII.GetBytes("Enter password:\r\nBad password\r\n"));
        await using var connection = new ArclConnection(new DuplexStream(input));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => connection.LoginAsync("wrong", timeout.Token));
    }

    private sealed class DuplexStream(Stream input) : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => input.Read(buffer, offset, count);
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) { }
    }
}
