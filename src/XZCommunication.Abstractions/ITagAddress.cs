namespace XZCommunication;

/// <summary>
/// 协议无关的 Tag 地址。原生格式与含义由各协议实现自行解释 (策略模式)。
/// </summary>
public interface ITagAddress
{
    /// <summary>原始地址字符串, 如 "40001"、"Program:Main.Speed"、"DB10.DBD0"。</summary>
    string Raw { get; }

    /// <summary>该地址承载的数据类型。</summary>
    TagDataType DataType { get; }

    /// <summary>跨寄存器多字节值的字节顺序; 单字节/单字情况下忽略。</summary>
    ByteOrder ByteOrder { get; }

    /// <summary>对于字符串/数组类型, 元素个数 (字符串视作字符元素); 标量类型为 null。</summary>
    int? Length { get; }

    /// <summary>当 DataType 为 Array 时, 数组元素的基本类型; 否则为 null。一期仅支持基础数组。</summary>
    TagDataType? ElementType { get; }

    /// <summary>所属协议方案名 (与 IConnectionDriver.Scheme 对应), 如 "modbus-tcp"、"eip"。</summary>
    string Scheme { get; }
}
