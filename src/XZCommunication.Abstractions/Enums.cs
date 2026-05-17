namespace XZCommunication;

/// <summary>连接状态。</summary>
public enum ConnectionState
{
    /// <summary>未连接。</summary>
    Disconnected,
    /// <summary>正在连接。</summary>
    Connecting,
    /// <summary>已连接, 正常工作。</summary>
    Connected,
    /// <summary>断开后正在重连。</summary>
    Reconnecting,
    /// <summary>故障停止, 重试已用尽或不可恢复。</summary>
    Faulted,
}

/// <summary>Tag 值的质量, 借鉴 OPC 语义。</summary>
public enum TagQuality
{
    /// <summary>尚未读取过。</summary>
    Unknown = 0,
    /// <summary>值可信。</summary>
    Good = 1,
    /// <summary>值存疑 (例如刚连接、刚断线)。</summary>
    Uncertain = 2,
    /// <summary>值不可信 (通讯错误、类型不匹配)。</summary>
    Bad = 3,
}

/// <summary>Tag 数据类型。</summary>
public enum TagDataType
{
    Unknown = 0,
    Bool,
    Int16,
    UInt16,
    Int32,
    UInt32,
    Int64,
    UInt64,
    Float32,
    Float64,
    String,
    /// <summary>基础类型的连续数组, 元素类型在 ITagAddress.ElementType 中给出。一期仅支持基础数组。</summary>
    Array,
}

/// <summary>跨寄存器 32/64 位数据的字节顺序。常见 PLC 厂家差异点。</summary>
public enum ByteOrder
{
    /// <summary>ABCD - 大端, 高字在前。</summary>
    ABCD,
    /// <summary>BADC - 字内交换, 字间不变。</summary>
    BADC,
    /// <summary>CDAB - 字间交换, 字内不变 (Modbus 常见)。</summary>
    CDAB,
    /// <summary>DCBA - 小端, 完全反转。</summary>
    DCBA,
}
