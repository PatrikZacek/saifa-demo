using System.Buffers.Binary;

namespace Saifa.Modbus;

/// <summary>Modbus TCP application data units: a 7-byte MBAP header followed by the PDU.</summary>
public static class ModbusFrame
{
    public const byte ReadCoils = 0x01;
    public const byte WriteSingleCoil = 0x05;
    public const int HeaderLength = 7;

    public static byte[] Encode(ushort transaction, byte unit, ReadOnlySpan<byte> pdu)
    {
        var frame = new byte[HeaderLength + pdu.Length];
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(0), transaction);
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(2), 0);
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(4), (ushort)(pdu.Length + 1));
        frame[6] = unit;
        pdu.CopyTo(frame.AsSpan(HeaderLength));
        return frame;
    }

    public static byte[] ReadCoilsRequest(ushort address, ushort count)
    {
        if (count is 0 or > 2000) throw new ArgumentOutOfRangeException(nameof(count));
        var pdu = new byte[5];
        pdu[0] = ReadCoils;
        BinaryPrimitives.WriteUInt16BigEndian(pdu.AsSpan(1), address);
        BinaryPrimitives.WriteUInt16BigEndian(pdu.AsSpan(3), count);
        return pdu;
    }

    public static byte[] WriteSingleCoilRequest(ushort address, bool value)
    {
        var pdu = new byte[5];
        pdu[0] = WriteSingleCoil;
        BinaryPrimitives.WriteUInt16BigEndian(pdu.AsSpan(1), address);
        BinaryPrimitives.WriteUInt16BigEndian(pdu.AsSpan(3), value ? (ushort)0xFF00 : (ushort)0x0000);
        return pdu;
    }

    /// <summary>Unpacks coil bits from a read-coils response PDU (function, byte count, bits).</summary>
    public static bool[] ParseCoils(ReadOnlySpan<byte> pdu, int count)
    {
        if (pdu.Length < 2 || pdu[0] != ReadCoils) throw new ModbusException("Unexpected read coils response.");
        var bytes = pdu[1];
        if (pdu.Length != 2 + bytes || bytes * 8 < count) throw new ModbusException("Read coils response has the wrong length.");
        var coils = new bool[count];
        for (var i = 0; i < count; i++)
            coils[i] = (pdu[2 + i / 8] & (1 << (i % 8))) != 0;
        return coils;
    }
}
