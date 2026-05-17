using System;
using System.Globalization;

namespace XZCommunication.EthernetIP;

/// <summary>
/// EtherNet/IP 地址解析器。
///
/// 语法: "&lt;TagName&gt;[|&lt;type&gt;[&lt;[len]&gt;]]"
/// TagName 可以是控制器作用域 (e.g. "MyTag", "MyArray[5]") 或程序作用域 (e.g. "Program:Main.Speed")。
/// 因为 AB 路径里 ':' 是合法分隔符, 这里改用 '|' 作为类型后缀分隔符以避免歧义。
///
/// 示例:
///   "MyDint"                  — 控制器 DINT (默认 int32)
///   "MyReal|float32"          — 控制器 REAL
///   "MyArr|int16[10]"         — 数组, 10 个 INT
///   "MyString|string[82]"     — STRING (容量 82)
///   "Program:Main.Speed|float32"
/// </summary>
public sealed class EthernetIpAddressParser : IAddressParser
{
    public string Scheme { get; }

    public EthernetIpAddressParser(string scheme)
    {
        if (string.IsNullOrWhiteSpace(scheme)) throw new ArgumentException("scheme 不能为空。", nameof(scheme));
        Scheme = scheme;
    }

    public bool TryParse(string raw, out ITagAddress? address, out string? error)
    {
        address = null;
        if (string.IsNullOrWhiteSpace(raw)) { error = "地址为空。"; return false; }
        var trimmed = raw.Trim();

        string tagName;
        string? typePart;
        var bar = trimmed.LastIndexOf('|');
        if (bar < 0) { tagName = trimmed; typePart = null; }
        else { tagName = trimmed.Substring(0, bar).Trim(); typePart = trimmed.Substring(bar + 1).Trim(); }

        if (string.IsNullOrEmpty(tagName)) { error = "tag 名为空。"; return false; }

        // 默认 DINT (int32, ElementSize=4)
        TagDataType dataType = TagDataType.Int32;
        int elementSize = 4;
        int elementCount = 1;
        int? length = null;
        TagDataType? elementType = null;

        if (!string.IsNullOrEmpty(typePart))
        {
            if (!TryParseType(typePart!, out dataType, out elementSize, out length, out elementType, out error))
                return false;
            if (length is not null && dataType == TagDataType.Array) elementCount = length.Value;
            else if (length is not null && dataType == TagDataType.String) elementCount = 1; // libplctag 把 string 视作单元素
        }

        address = new EthernetIpAddress(raw, Scheme, tagName, dataType, elementSize, elementCount, length, elementType);
        error = null;
        return true;
    }

    public string Format(ITagAddress address) => address.Raw;

    private static bool TryParseType(
        string typePart,
        out TagDataType dataType, out int elementSize,
        out int? length, out TagDataType? elementType, out string? error)
    {
        dataType = TagDataType.Unknown;
        elementSize = 0;
        length = null;
        elementType = null;
        error = null;

        string baseType = typePart;
        int? len = null;
        var lb = typePart.IndexOf('[');
        if (lb > 0)
        {
            if (!typePart.EndsWith("]", StringComparison.Ordinal))
            { error = $"类型后缀 '{typePart}' 缺少 ']'。"; return false; }
            baseType = typePart.Substring(0, lb).Trim();
            var inside = typePart.Substring(lb + 1, typePart.Length - lb - 2).Trim();
            if (!int.TryParse(inside, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) || n <= 0)
            { error = $"类型后缀长度非法: '{inside}'。"; return false; }
            len = n;
        }

        var key = baseType.ToLowerInvariant();
        if (key == "string")
        {
            // libplctag string 一般用 STRING UDT, ElementSize 88 是 AB STRING 的标准结构大小
            dataType = TagDataType.String;
            elementSize = 88;
            length = len ?? 82;
            return true;
        }

        if (!TryMapPrimitive(key, out var prim, out var sz))
        { error = $"不支持的类型 '{baseType}'。"; return false; }

        if (len is not null)
        {
            dataType = TagDataType.Array;
            elementType = prim;
            elementSize = sz;
            length = len;
            return true;
        }

        dataType = prim;
        elementSize = sz;
        return true;
    }

    private static bool TryMapPrimitive(string name, out TagDataType type, out int size)
    {
        // AB 类型对照: BOOL=1, SINT=1, INT=2, DINT=4, LINT=8, REAL=4, LREAL=8
        switch (name)
        {
            case "bool":    type = TagDataType.Bool;    size = 1; return true;
            case "sint":
            case "int8":    type = TagDataType.Int16;   size = 1; return true; // 用 Int16 承载 SINT
            case "usint":
            case "uint8":   type = TagDataType.UInt16;  size = 1; return true;
            case "int":
            case "int16":   type = TagDataType.Int16;   size = 2; return true;
            case "uint":
            case "uint16":  type = TagDataType.UInt16;  size = 2; return true;
            case "dint":
            case "int32":   type = TagDataType.Int32;   size = 4; return true;
            case "udint":
            case "uint32":  type = TagDataType.UInt32;  size = 4; return true;
            case "lint":
            case "int64":   type = TagDataType.Int64;   size = 8; return true;
            case "ulint":
            case "uint64":  type = TagDataType.UInt64;  size = 8; return true;
            case "real":
            case "float32": type = TagDataType.Float32; size = 4; return true;
            case "lreal":
            case "float64": type = TagDataType.Float64; size = 8; return true;
            default:        type = TagDataType.Unknown; size = 0; return false;
        }
    }
}
