using System;
using System.Text;

namespace XZCommunication.Modbus;

/// <summary>
/// Modbus 编解码: 寄存器 (ushort[]) ↔ CLR 值, 按 <see cref="ByteOrder"/> 处理跨寄存器字节序。
///
/// 寄存器规约: 每个寄存器为 16-bit 大端 (高字节在前)。跨寄存器的 32/64 位值字节序由 ByteOrder 决定。
/// </summary>
internal static class ModbusCodec
{
    // ----- 解码: ushort[] → object -----

    /// <summary>
    /// 将寄存器数组按地址定义解码为 CLR 值。
    /// </summary>
    /// <param name="regs">整段寄存器数据。</param>
    /// <param name="offset">当前地址在 <paramref name="regs"/> 内的起始偏移。</param>
    /// <param name="address">地址类型与字节序定义。</param>
    public static object? Decode(ushort[] regs, int offset, ModbusAddress address)
    {
        var bo = address.ByteOrder;
        return address.DataType switch
        {
            TagDataType.Int16   => (short)regs[offset],
            TagDataType.UInt16  => regs[offset],
            TagDataType.Int32   => BitConverter.ToInt32(ReorderBytes32(regs, offset, bo), 0),
            TagDataType.UInt32  => BitConverter.ToUInt32(ReorderBytes32(regs, offset, bo), 0),
            TagDataType.Float32 => BitConverter.ToSingle(ReorderBytes32(regs, offset, bo), 0),
            TagDataType.Int64   => BitConverter.ToInt64(ReorderBytes64(regs, offset, bo), 0),
            TagDataType.UInt64  => BitConverter.ToUInt64(ReorderBytes64(regs, offset, bo), 0),
            TagDataType.Float64 => BitConverter.ToDouble(ReorderBytes64(regs, offset, bo), 0),
            TagDataType.String  => DecodeString(regs, offset, address.Length ?? 0),
            TagDataType.Array   => DecodeArray(regs, offset, address),
            _ => null,
        };
    }

    /// <summary>
    /// 按“每寄存器 2 字节”规则解码 ASCII 字符串。
    /// </summary>
    private static string DecodeString(ushort[] regs, int offset, int charLen)
    {
        if (charLen <= 0) return string.Empty;
        var bytes = new byte[charLen];
        int regCount = (charLen + 1) / 2;
        for (int i = 0; i < regCount; i++)
        {
            var r = regs[offset + i];
            int b1 = i * 2;
            int b2 = i * 2 + 1;
            if (b1 < charLen) bytes[b1] = (byte)(r >> 8);
            if (b2 < charLen) bytes[b2] = (byte)(r & 0xFF);
        }
        var s = Encoding.ASCII.GetString(bytes);
        var zero = s.IndexOf('\0');
        return zero >= 0 ? s.Substring(0, zero) : s;
    }

    /// <summary>
    /// 解码数组类型（目前支持 Int16/UInt16 数组）。
    /// </summary>
    private static Array DecodeArray(ushort[] regs, int offset, ModbusAddress address)
    {
        var et = address.ElementType ?? TagDataType.Int16;
        var n = address.Length ?? 0;
        switch (et)
        {
            case TagDataType.Int16:
                {
                    var a = new short[n];
                    for (int i = 0; i < n; i++) a[i] = (short)regs[offset + i];
                    return a;
                }
            case TagDataType.UInt16:
                {
                    var a = new ushort[n];
                    for (int i = 0; i < n; i++) a[i] = regs[offset + i];
                    return a;
                }
            default:
                throw new NotSupportedException($"Array of {et} 暂未实现。");
        }
    }

    // ----- 编码: object → ushort[] -----

    /// <summary>
    /// 将 CLR 值编码为寄存器数组。
    /// </summary>
    /// <param name="value">待编码值。</param>
    /// <param name="address">地址类型与字节序定义。</param>
    public static ushort[] Encode(object value, ModbusAddress address)
    {
        var bo = address.ByteOrder;
        switch (address.DataType)
        {
            case TagDataType.Int16:
                return new[] { unchecked((ushort)Convert.ToInt16(value)) };
            case TagDataType.UInt16:
                return new[] { Convert.ToUInt16(value) };
            case TagDataType.Int32:
                return BytesToRegisters32(BitConverter.GetBytes(Convert.ToInt32(value)), bo);
            case TagDataType.UInt32:
                return BytesToRegisters32(BitConverter.GetBytes(Convert.ToUInt32(value)), bo);
            case TagDataType.Float32:
                return BytesToRegisters32(BitConverter.GetBytes(Convert.ToSingle(value)), bo);
            case TagDataType.Int64:
                return BytesToRegisters64(BitConverter.GetBytes(Convert.ToInt64(value)), bo);
            case TagDataType.UInt64:
                return BytesToRegisters64(BitConverter.GetBytes(Convert.ToUInt64(value)), bo);
            case TagDataType.Float64:
                return BytesToRegisters64(BitConverter.GetBytes(Convert.ToDouble(value)), bo);
            case TagDataType.String:
                return EncodeString(Convert.ToString(value) ?? string.Empty, address.Length ?? 0);
            default:
                throw new NotSupportedException($"写入 {address.DataType} 暂未实现。");
        }
    }

    /// <summary>
    /// 将字符串编码为寄存器数组（高字节在前）。
    /// </summary>
    private static ushort[] EncodeString(string value, int charLen)
    {
        int regCount = (charLen + 1) / 2;
        var regs = new ushort[regCount];
        var bytes = Encoding.ASCII.GetBytes(value);
        for (int i = 0; i < regCount; i++)
        {
            int b1 = i * 2;
            int b2 = i * 2 + 1;
            byte hi = b1 < bytes.Length && b1 < charLen ? bytes[b1] : (byte)0;
            byte lo = b2 < bytes.Length && b2 < charLen ? bytes[b2] : (byte)0;
            regs[i] = (ushort)((hi << 8) | lo);
        }
        return regs;
    }

    // ----- 字节序辅助: 4-byte (32-bit) -----
    // 寄存器内为大端 (BCL BitConverter.GetBytes 是小端, 因此需重排到目标语义)。
    // 目标: 返回适合 BitConverter.To* 的小端字节序列。
    // 寄存器原始字节顺序: reg[0]=AB, reg[1]=CD → AB CD (ABCD)
    //                  reg[0]=BA, reg[1]=DC → BA DC (BADC, 字内交换)
    //                  reg[0]=CD, reg[1]=AB → CD AB (CDAB, 字间交换)
    //                  reg[0]=DC, reg[1]=BA → DC BA (DCBA, 完全反转)

    /// <summary>
    /// 32 位值解码时执行字节重排，返回可直接喂给 BitConverter 的字节序列。
    /// </summary>
    private static byte[] ReorderBytes32(ushort[] regs, int offset, ByteOrder order)
    {
        // 假设 reg[offset]=hi, reg[offset+1]=lo (按本地大端读取)
        byte A = (byte)(regs[offset] >> 8);
        byte B = (byte)(regs[offset] & 0xFF);
        byte C = (byte)(regs[offset + 1] >> 8);
        byte D = (byte)(regs[offset + 1] & 0xFF);
        // 目标值的大端字节顺序: ABCD (按 ByteOrder 反置)。然后转为小端供 BitConverter 使用。
        byte b0, b1, b2, b3;
        switch (order)
        {
            case ByteOrder.ABCD: b0 = A; b1 = B; b2 = C; b3 = D; break;
            case ByteOrder.BADC: b0 = B; b1 = A; b2 = D; b3 = C; break;
            case ByteOrder.CDAB: b0 = C; b1 = D; b2 = A; b3 = B; break;
            case ByteOrder.DCBA: b0 = D; b1 = C; b2 = B; b3 = A; break;
            default:             b0 = A; b1 = B; b2 = C; b3 = D; break;
        }
        // 现在 b0..b3 是值的大端字节; 转小端
        return BitConverter.IsLittleEndian
            ? new[] { b3, b2, b1, b0 }
            : new[] { b0, b1, b2, b3 };
    }

    /// <summary>
    /// 64 位值解码时执行字节重排，返回可直接喂给 BitConverter 的字节序列。
    /// </summary>
    private static byte[] ReorderBytes64(ushort[] regs, int offset, ByteOrder order)
    {
        // 64 位仅支持 ABCD (全大端) 与 DCBA (全小端)
        byte[] bigEndian = new byte[8];
        for (int i = 0; i < 4; i++)
        {
            bigEndian[i * 2]     = (byte)(regs[offset + i] >> 8);
            bigEndian[i * 2 + 1] = (byte)(regs[offset + i] & 0xFF);
        }

        if (order == ByteOrder.DCBA) Array.Reverse(bigEndian);
        else if (order == ByteOrder.CDAB)
        {
            // 字间反转 (4 个 16-bit word)
            for (int i = 0; i < 2; i++)
            {
                int j = 3 - i;
                (bigEndian[i * 2], bigEndian[j * 2]) = (bigEndian[j * 2], bigEndian[i * 2]);
                (bigEndian[i * 2 + 1], bigEndian[j * 2 + 1]) = (bigEndian[j * 2 + 1], bigEndian[i * 2 + 1]);
            }
        }
        else if (order == ByteOrder.BADC)
        {
            // 字内字节交换
            for (int i = 0; i < 4; i++)
                (bigEndian[i * 2], bigEndian[i * 2 + 1]) = (bigEndian[i * 2 + 1], bigEndian[i * 2]);
        }

        if (BitConverter.IsLittleEndian) Array.Reverse(bigEndian);
        return bigEndian;
    }

    /// <summary>
    /// 32 位值编码时按目标字节序重排并打包为两个寄存器。
    /// </summary>
    private static ushort[] BytesToRegisters32(byte[] leBytes, ByteOrder order)
    {
        // leBytes: BitConverter.GetBytes 给出的小端字节
        var beBytes = BitConverter.IsLittleEndian ? (byte[])leBytes.Clone() : leBytes;
        if (BitConverter.IsLittleEndian) Array.Reverse(beBytes); // 转大端
        // beBytes = [A, B, C, D]
        byte A = beBytes[0], B = beBytes[1], C = beBytes[2], D = beBytes[3];
        ushort r0, r1;
        switch (order)
        {
            case ByteOrder.ABCD: r0 = (ushort)((A << 8) | B); r1 = (ushort)((C << 8) | D); break;
            case ByteOrder.BADC: r0 = (ushort)((B << 8) | A); r1 = (ushort)((D << 8) | C); break;
            case ByteOrder.CDAB: r0 = (ushort)((C << 8) | D); r1 = (ushort)((A << 8) | B); break;
            case ByteOrder.DCBA: r0 = (ushort)((D << 8) | C); r1 = (ushort)((B << 8) | A); break;
            default:             r0 = (ushort)((A << 8) | B); r1 = (ushort)((C << 8) | D); break;
        }
        return new[] { r0, r1 };
    }

    /// <summary>
    /// 64 位值编码时按目标字节序重排并打包为四个寄存器。
    /// </summary>
    private static ushort[] BytesToRegisters64(byte[] leBytes, ByteOrder order)
    {
        var beBytes = BitConverter.IsLittleEndian ? (byte[])leBytes.Clone() : leBytes;
        if (BitConverter.IsLittleEndian) Array.Reverse(beBytes);

        if (order == ByteOrder.DCBA) Array.Reverse(beBytes);
        else if (order == ByteOrder.CDAB)
        {
            for (int i = 0; i < 2; i++)
            {
                int j = 3 - i;
                (beBytes[i * 2], beBytes[j * 2]) = (beBytes[j * 2], beBytes[i * 2]);
                (beBytes[i * 2 + 1], beBytes[j * 2 + 1]) = (beBytes[j * 2 + 1], beBytes[i * 2 + 1]);
            }
        }
        else if (order == ByteOrder.BADC)
        {
            for (int i = 0; i < 4; i++)
                (beBytes[i * 2], beBytes[i * 2 + 1]) = (beBytes[i * 2 + 1], beBytes[i * 2]);
        }

        var regs = new ushort[4];
        for (int i = 0; i < 4; i++)
            regs[i] = (ushort)((beBytes[i * 2] << 8) | beBytes[i * 2 + 1]);
        return regs;
    }
}
