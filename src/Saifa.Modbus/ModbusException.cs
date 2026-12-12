namespace Saifa.Modbus;

/// <summary>A Modbus exception response or a malformed reply.</summary>
public sealed class ModbusException(string message, byte exceptionCode = 0) : Exception(message)
{
    public byte ExceptionCode { get; } = exceptionCode;
}
