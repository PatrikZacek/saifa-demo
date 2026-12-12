using System.Buffers.Binary;
using System.Net.Sockets;

namespace Saifa.Modbus;

/// <summary>A Modbus TCP client with the two functions SAIFA uses: read coils and write single coil.</summary>
public sealed class ModbusClient : IAsyncDisposable
{
    private readonly Stream stream;
    private readonly byte unit;
    private readonly SemaphoreSlim exchange = new(1, 1);
    private ushort transaction;

    public ModbusClient(Stream stream, byte unit = 1)
    {
        this.stream = stream;
        this.unit = unit;
    }

    public static async Task<ModbusClient> ConnectAsync(string host, int port, CancellationToken cancellation, byte unit = 1)
    {
        var client = new TcpClient { NoDelay = true };
        try
        {
            await client.ConnectAsync(host, port, cancellation);
            return new ModbusClient(client.GetStream(), unit);
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    public async Task<bool[]> ReadCoilsAsync(ushort address, ushort count, CancellationToken cancellation)
    {
        var response = await ExchangeAsync(ModbusFrame.ReadCoilsRequest(address, count), cancellation);
        return ModbusFrame.ParseCoils(response, count);
    }

    public async Task WriteSingleCoilAsync(ushort address, bool value, CancellationToken cancellation)
    {
        var request = ModbusFrame.WriteSingleCoilRequest(address, value);
        var response = await ExchangeAsync(request, cancellation);
        if (!response.AsSpan().SequenceEqual(request))
            throw new ModbusException("Write single coil was not echoed.");
    }

    private async Task<byte[]> ExchangeAsync(byte[] pdu, CancellationToken cancellation)
    {
        await exchange.WaitAsync(cancellation);
        try
        {
            var id = ++transaction;
            await stream.WriteAsync(ModbusFrame.Encode(id, unit, pdu), cancellation);

            var header = new byte[ModbusFrame.HeaderLength];
            await stream.ReadExactlyAsync(header, cancellation);
            if (BinaryPrimitives.ReadUInt16BigEndian(header) != id) throw new ModbusException("Response belongs to another transaction.");
            if (BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(2)) != 0) throw new ModbusException("Response is not Modbus.");
            var length = BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(4));
            if (length is < 2 or > 254) throw new ModbusException("Response has an invalid length.");

            var response = new byte[length - 1];
            await stream.ReadExactlyAsync(response, cancellation);
            if (response[0] == (pdu[0] | 0x80))
                throw new ModbusException($"Device refused function {pdu[0]:X2} with exception {response[1]:X2}.", response[1]);
            return response;
        }
        finally { exchange.Release(); }
    }

    public async ValueTask DisposeAsync()
    {
        exchange.Dispose();
        await stream.DisposeAsync();
    }
}
