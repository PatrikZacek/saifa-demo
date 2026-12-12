using Xunit;
using Saifa.Modbus;

namespace Saifa.Modbus.Tests;

public sealed class ModbusFrameTests
{
    [Fact]
    public void Header_carries_transaction_length_and_unit()
    {
        var frame = ModbusFrame.Encode(0x0102, 7, ModbusFrame.ReadCoilsRequest(3, 1));
        Assert.Equal(new byte[] { 0x01, 0x02, 0x00, 0x00, 0x00, 0x06, 0x07, 0x01, 0x00, 0x03, 0x00, 0x01 }, frame);
    }

    [Theory]
    [InlineData(true, 0xFF)]
    [InlineData(false, 0x00)]
    public void Write_single_coil_uses_ff00_for_on(bool value, byte high) =>
        Assert.Equal(new byte[] { 0x05, 0x00, 0x04, high, 0x00 }, ModbusFrame.WriteSingleCoilRequest(4, value));

    [Fact]
    public void Coil_bits_are_unpacked_least_significant_first() =>
        Assert.Equal(new[] { true, false, true, true, false, false, false, false, true },
            ModbusFrame.ParseCoils(new byte[] { 0x01, 0x02, 0b0000_1101, 0b0000_0001 }, 9));

    [Fact]
    public void Short_coil_response_is_refused() =>
        Assert.Throws<ModbusException>(() => ModbusFrame.ParseCoils(new byte[] { 0x01, 0x02, 0xFF }, 9));

    [Fact]
    public void Count_must_be_valid() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => ModbusFrame.ReadCoilsRequest(0, 0));
}
