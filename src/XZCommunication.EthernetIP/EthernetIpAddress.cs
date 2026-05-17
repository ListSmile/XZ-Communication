using System;

namespace XZCommunication.EthernetIP;

/// <summary>EtherNet/IP (AB Logix) 地址。</summary>
public sealed class EthernetIpAddress : ITagAddress
{
    public string Raw { get; }
    public string Scheme { get; }
    public TagDataType DataType { get; }
    public ByteOrder ByteOrder { get; }
    public int? Length { get; }
    public TagDataType? ElementType { get; }

    /// <summary>libplctag 使用的 tag 名 (含 "Program:Main.Speed" 等限定路径; 不含类型后缀)。</summary>
    public string TagName { get; }

    /// <summary>该数据类型在 PLC 内的单元素字节大小 (用于 libplctag.Tag.ElementSize)。</summary>
    public int ElementSize { get; }

    /// <summary>libplctag.Tag.ElementCount; 标量为 1, 数组/字符串按需。</summary>
    public int ElementCount { get; }

    public EthernetIpAddress(string raw, string scheme, string tagName,
        TagDataType dataType, int elementSize, int elementCount,
        int? length, TagDataType? elementType)
    {
        Raw = raw ?? throw new ArgumentNullException(nameof(raw));
        Scheme = scheme ?? throw new ArgumentNullException(nameof(scheme));
        TagName = tagName ?? throw new ArgumentNullException(nameof(tagName));
        DataType = dataType;
        ByteOrder = ByteOrder.ABCD; // EIP CIP 在 libplctag 层已处理字节序; 这里仅作占位
        ElementSize = elementSize;
        ElementCount = elementCount;
        Length = length;
        ElementType = elementType;
    }
}
