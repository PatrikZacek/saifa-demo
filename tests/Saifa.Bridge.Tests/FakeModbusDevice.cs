using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;

using Saifa.Modbus;

namespace Saifa.Bridge.Tests;

/// <summary>A loopback Modbus TCP device with coils that can ignore writes or refuse requests.</summary>
internal sealed class FakeModbusDevice : IAsyncDisposable
{
    private readonly TcpListener listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource stop = new();
    private readonly Task serving;
    private readonly bool[] coils = new bool[16];

    public FakeModbusDevice()
    {
        listener.Start();
        serving = ServeAsync();
    }

    public int Port => ((IPEndPoint)listener.LocalEndpoint).Port;
    public int WritesToIgnore { get; set; }
    public bool RefuseEverything { get; set; }
    public int WritesReceived { get; private set; }
    public bool this[int address] { get => coils[address]; set => coils[address] = value; }

    public Task<ModbusClient> ConnectAsync(CancellationToken cancellation) => ModbusClient.ConnectAsync("127.0.0.1", Port, cancellation);

    private async Task ServeAsync()
    {
        try
        {
            while (!stop.IsCancellationRequested)
            {
                var client = await listener.AcceptTcpClientAsync(stop.Token);
                _ = HandleAsync(client);
            }
        }
        catch (OperationCanceledException) { }
        catch (SocketException) { }
    }

    private async Task HandleAsync(TcpClient client)
    {
        using var _ = client;
        var stream = client.GetStream();
        var header = new byte[7];
        try
        {
            while (true)
            {
                await stream.ReadExactlyAsync(header, stop.Token);
                var length = BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(4));
                var pdu = new byte[length - 1];
                await stream.ReadExactlyAsync(pdu, stop.Token);
                var response = Answer(pdu);
                var frame = new byte[7 + response.Length];
                header.AsSpan(0, 4).CopyTo(frame);
                BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(4), (ushort)(response.Length + 1));
                frame[6] = header[6];
                response.CopyTo(frame, 7);
                await stream.WriteAsync(frame, stop.Token);
            }
        }
        catch (Exception error) when (error is EndOfStreamException or IOException or OperationCanceledException) { }
    }

    private byte[] Answer(byte[] pdu)
    {
        if (RefuseEverything) return [(byte)(pdu[0] | 0x80), 0x02];
        var address = BinaryPrimitives.ReadUInt16BigEndian(pdu.AsSpan(1));
        switch (pdu[0])
        {
            case 0x01:
                var count = BinaryPrimitives.ReadUInt16BigEndian(pdu.AsSpan(3));
                var bytes = (count + 7) / 8;
                var response = new byte[2 + bytes];
                response[0] = 0x01;
                response[1] = (byte)bytes;
                for (var i = 0; i < count; i++)
                    if (coils[address + i]) response[2 + i / 8] |= (byte)(1 << (i % 8));
                return response;
            case 0x05:
                WritesReceived++;
                if (WritesToIgnore > 0) WritesToIgnore--;
                else coils[address] = BinaryPrimitives.ReadUInt16BigEndian(pdu.AsSpan(3)) == 0xFF00;
                return pdu;
            default:
                return [(byte)(pdu[0] | 0x80), 0x01];
        }
    }

    public async ValueTask DisposeAsync()
    {
        await stop.CancelAsync();
        listener.Stop();
        await serving;
        stop.Dispose();
    }
}
