namespace XZCommunication.Modbus;

/// <summary>Modbus 公共配置 (TCP / RTU 共享字段)。</summary>
public abstract class ModbusConfigBase : ConnectionConfigBase
{
    /// <summary>Modbus 从站 ID (UnitId)。默认 1。</summary>
    public byte UnitId { get; set; } = 1;

    /// <summary>跨寄存器多字节值的默认字节顺序。可在每个 Tag 上覆盖, 但目前简化为全连接一致。</summary>
    public ByteOrder ByteOrder { get; set; } = ByteOrder.ABCD;

    /// <summary>连续两次请求之间的最小间隔 (ms)。某些 PLC/慢从站需要此项。0 表示不等待。</summary>
    public int InterRequestDelayMs { get; set; }

    /// <summary>单次读请求最多包含的寄存器数; 上限 125 (协议硬上限)。默认 100。</summary>
    public int MaxRegistersPerRead { get; set; } = 100;

    /// <summary>单次读请求最多包含的线圈数; 上限 2000。默认 1000。</summary>
    public int MaxCoilsPerRead { get; set; } = 1000;
}
