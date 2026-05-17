using System;

namespace XZCommunication.Modbus;

/// <summary>Modbus 地址 (协议特定 ITagAddress)。</summary>
public sealed class ModbusAddress : ITagAddress
{
    /// <summary>原始地址字符串。</summary>
    public string Raw { get; }
    /// <summary>协议方案名（modbus-tcp/modbus-rtu）。</summary>
    public string Scheme { get; }
    /// <summary>Modbus 区域。</summary>
    public ModbusArea Area { get; }
    /// <summary>0-based 寄存器/线圈偏移。原始 Modicon 编号减 1。</summary>
    public ushort Offset { get; }
    /// <summary>值的数据类型。</summary>
    public TagDataType DataType { get; }
    /// <summary>跨寄存器字节序。</summary>
    public ByteOrder ByteOrder { get; }
    /// <summary>字符串长度或数组长度。标量类型为 null。</summary>
    public int? Length { get; }
    /// <summary>数组元素类型。仅当 DataType=Array 时有效。</summary>
    public TagDataType? ElementType { get; }

    /// <summary>该地址占用的"寄存器/线圈"个数 (按区域类型, Coil/DI 单位为 bit, HR/IR 为 16-bit register)。</summary>
    public int UnitCount { get; }

    /// <summary>
    /// 初始化 Modbus 地址对象。
    /// </summary>
    public ModbusAddress(string raw, string scheme, ModbusArea area, ushort offset,
        TagDataType dataType, ByteOrder byteOrder, int unitCount,
        int? length = null, TagDataType? elementType = null)
    {
        Raw = raw ?? throw new ArgumentNullException(nameof(raw));
        Scheme = scheme ?? throw new ArgumentNullException(nameof(scheme));
        Area = area;
        Offset = offset;
        DataType = dataType;
        ByteOrder = byteOrder;
        UnitCount = unitCount;
        Length = length;
        ElementType = elementType;
    }
}
