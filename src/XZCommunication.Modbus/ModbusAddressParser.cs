using System;
using System.Globalization;

namespace XZCommunication.Modbus;

/// <summary>
/// Modbus 地址解析器。支持 Modicon 编号 + 可选类型后缀。
///
/// 示例:
///   "40001"             — 保持寄存器 #1, Int16
///   "30001:uint16"      — 输入寄存器 #1, UInt16
///   "40001:int32"       — 保持寄存器 #1..2, Int32
///   "40001:float32"     — 保持寄存器 #1..2, Float32
///   "40001:string[20]"  — 保持寄存器 #1..10, String(20)
///   "40001:int16[5]"    — 保持寄存器 #1..5, Array Of Int16
///   "00001"             — 线圈 #1, Bool
///   "10001"             — 离散输入 #1, Bool
///
/// 区域由第一位数字决定: 0→Coil, 1→DI, 3→IR, 4→HR。
/// 偏移 = (Modicon 编号 - 1)。
/// </summary>
public sealed class ModbusAddressParser : IAddressParser
{
    /// <summary>协议方案名。</summary>
    public string Scheme { get; }

    /// <summary>默认字节顺序; 解析地址时若未通过其它方式指定将使用该值。</summary>
    public ByteOrder DefaultByteOrder { get; set; } = ByteOrder.ABCD;

    /// <summary>
    /// 初始化 Modbus 地址解析器。
    /// </summary>
    /// <param name="scheme">协议方案名。</param>
    public ModbusAddressParser(string scheme)
    {
        if (string.IsNullOrWhiteSpace(scheme)) throw new ArgumentException("scheme 不能为空。", nameof(scheme));
        Scheme = scheme;
    }

    /// <summary>
    /// 解析 Modbus 地址字符串。
    /// </summary>
    /// <param name="raw">原始地址文本。</param>
    /// <param name="address">解析成功后的地址对象。</param>
    /// <param name="error">解析失败原因。</param>
    public bool TryParse(string raw, out ITagAddress? address, out string? error)
    {
        address = null;
        if (string.IsNullOrWhiteSpace(raw)) { error = "地址为空。"; return false; }
        var trimmed = raw.Trim();

        // 切分 "<modicon>[:<type>[<[len]>]]"
        var colon = trimmed.IndexOf(':');
        var numericPart = colon < 0 ? trimmed : trimmed.Substring(0, colon);
        var typePart = colon < 0 ? null : trimmed.Substring(colon + 1).Trim();

        if (!int.TryParse(numericPart, NumberStyles.Integer, CultureInfo.InvariantCulture, out var modicon)
            || modicon <= 0)
        {
            error = $"Modicon 编号非法: '{numericPart}'。";
            return false;
        }

        if (!TryDeriveArea(modicon, out var area, out var rebasedOffset))
        {
            error = $"Modicon 编号 {modicon} 不在 0xxxx/1xxxx/3xxxx/4xxxx 范围内。";
            return false;
        }
        if (rebasedOffset > ushort.MaxValue)
        {
            error = $"地址偏移 {rebasedOffset} 超过 65535 上限。";
            return false;
        }

        // 根据区域给出默认类型，后续可被类型后缀覆盖。
        // 默认类型: Coil/DI = Bool, HR/IR = Int16
        TagDataType dataType = area == ModbusArea.Coil || area == ModbusArea.DiscreteInput
            ? TagDataType.Bool : TagDataType.Int16;
        int? arrayLen = null;
        TagDataType? elementType = null;

        if (!string.IsNullOrEmpty(typePart))
        {
            if (!TryParseTypeSuffix(typePart!, area, out dataType, out arrayLen, out elementType, out error))
                return false;
        }

        var unitCount = CalcUnitCount(area, dataType, arrayLen, elementType);
        address = new ModbusAddress(raw, Scheme, area, (ushort)rebasedOffset,
            dataType, DefaultByteOrder, unitCount, arrayLen, elementType);
        error = null;
        return true;
    }

    /// <summary>
    /// 将地址对象格式化回原始文本。当前直接返回 Raw。
    /// </summary>
    public string Format(ITagAddress address) => address.Raw;

    /// <summary>
    /// 根据 Modicon 编号推导区域与 0-based 偏移。
    /// </summary>
    private static bool TryDeriveArea(int modicon, out ModbusArea area, out int offset)
    {
        // Modicon 编号 1-based。10000 范围划分。我们也兼容 "1" 单纯当 HR 偏移 — 这里先严格按 5 位编号。
        // 1..9999             → Coil (1-based)
        // 10001..19999        → DI
        // 30001..39999        → IR
        // 40001..49999        → HR
        // 1xxxxx (6位)        → 同上区域扩展, 兼容大地址
        area = default;
        offset = 0;
        if (modicon >= 400000 && modicon <= 465536) { area = ModbusArea.HoldingRegister; offset = modicon - 400001; return true; }
        if (modicon >= 300000 && modicon <= 365536) { area = ModbusArea.InputRegister;   offset = modicon - 300001; return true; }
        if (modicon >= 100000 && modicon <= 165536) { area = ModbusArea.DiscreteInput;   offset = modicon - 100001; return true; }
        if (modicon >= 40001  && modicon <= 49999)  { area = ModbusArea.HoldingRegister; offset = modicon - 40001;  return true; }
        if (modicon >= 30001  && modicon <= 39999)  { area = ModbusArea.InputRegister;   offset = modicon - 30001;  return true; }
        if (modicon >= 10001  && modicon <= 19999)  { area = ModbusArea.DiscreteInput;   offset = modicon - 10001;  return true; }
        if (modicon >= 1      && modicon <= 9999)   { area = ModbusArea.Coil;            offset = modicon - 1;      return true; }
        return false;
    }

    /// <summary>
    /// 解析类型后缀并校验其与区域兼容性。
    /// </summary>
    private static bool TryParseTypeSuffix(
        string typePart, ModbusArea area,
        out TagDataType dataType, out int? arrayLen, out TagDataType? elementType, out string? error)
    {
        dataType = TagDataType.Unknown;
        arrayLen = null;
        elementType = null;
        error = null;

        // 可能形式: "int16" / "string[20]" / "int16[5]"
        string baseType = typePart;
        int? len = null;
        var bracket = typePart.IndexOf('[');
        if (bracket > 0)
        {
            if (!typePart.EndsWith("]", StringComparison.Ordinal))
            {
                error = $"类型后缀 '{typePart}' 缺少 ']'。";
                return false;
            }
            baseType = typePart.Substring(0, bracket).Trim();
            var inside = typePart.Substring(bracket + 1, typePart.Length - bracket - 2).Trim();
            if (!int.TryParse(inside, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) || n <= 0)
            {
                error = $"类型后缀长度非法: '{inside}'。";
                return false;
            }
            len = n;
        }

        var baseLow = baseType.ToLowerInvariant();
        if (baseLow == "string")
        {
            if (area != ModbusArea.HoldingRegister && area != ModbusArea.InputRegister)
            { error = "string 类型仅适用于 HR/IR。"; return false; }
            if (len is null) { error = "string 必须指定长度, 如 string[20]。"; return false; }
            dataType = TagDataType.String;
            arrayLen = len;
            return true;
        }

        if (!TryMapPrimitive(baseLow, out var prim))
        {
            error = $"不支持的类型 '{baseType}'。";
            return false;
        }

        // 数组语义: int16[5] 表示 5 个 int16
        if (len is not null)
        {
            if (area != ModbusArea.HoldingRegister && area != ModbusArea.InputRegister)
            { error = "数组类型仅适用于 HR/IR。"; return false; }
            dataType = TagDataType.Array;
            elementType = prim;
            arrayLen = len;
            return true;
        }

        // 标量约束
        if (prim == TagDataType.Bool && area != ModbusArea.Coil && area != ModbusArea.DiscreteInput)
        { error = "bool 类型仅适用于 Coil/DI。"; return false; }
        if (prim != TagDataType.Bool && (area == ModbusArea.Coil || area == ModbusArea.DiscreteInput))
        { error = "Coil/DI 仅支持 bool 类型。"; return false; }

        dataType = prim;
        return true;
    }

    /// <summary>
    /// 将字符串类型名映射为 <see cref="TagDataType"/>。
    /// </summary>
    private static bool TryMapPrimitive(string name, out TagDataType type)
    {
        switch (name)
        {
            case "bool":    type = TagDataType.Bool;    return true;
            case "int16":   type = TagDataType.Int16;   return true;
            case "uint16":  type = TagDataType.UInt16;  return true;
            case "int32":   type = TagDataType.Int32;   return true;
            case "uint32":  type = TagDataType.UInt32;  return true;
            case "int64":   type = TagDataType.Int64;   return true;
            case "uint64":  type = TagDataType.UInt64;  return true;
            case "float32":
            case "float":   type = TagDataType.Float32; return true;
            case "float64":
            case "double":  type = TagDataType.Float64; return true;
            default:        type = TagDataType.Unknown; return false;
        }
    }

    /// <summary>
    /// 计算该地址占用的“协议单位”数量。
    /// Coil/DI 单位为 bit，HR/IR 单位为 16-bit register。
    /// </summary>
    internal static int CalcUnitCount(ModbusArea area, TagDataType dataType, int? arrayLen, TagDataType? elementType)
    {
        // Coil/DI: 单位是 bit
        if (area == ModbusArea.Coil || area == ModbusArea.DiscreteInput) return 1;

        // HR/IR: 单位是 16-bit register
        if (dataType == TagDataType.Array && elementType is not null && arrayLen is not null)
            return arrayLen.Value * RegistersPerPrimitive(elementType.Value);

        if (dataType == TagDataType.String && arrayLen is not null)
            return (arrayLen.Value + 1) / 2; // 每寄存器 2 字符, 向上取整

        return RegistersPerPrimitive(dataType);
    }

    /// <summary>
    /// 返回标量类型所占寄存器数。
    /// </summary>
    private static int RegistersPerPrimitive(TagDataType type) => type switch
    {
        TagDataType.Bool    => 1,
        TagDataType.Int16   => 1,
        TagDataType.UInt16  => 1,
        TagDataType.Int32   => 2,
        TagDataType.UInt32  => 2,
        TagDataType.Float32 => 2,
        TagDataType.Int64   => 4,
        TagDataType.UInt64  => 4,
        TagDataType.Float64 => 4,
        _ => 1,
    };
}
