using Xunit;

namespace XZCommunication.Modbus.Tests;

public class ModbusCodecTests
{
    private static ModbusAddress Hr(TagDataType type, ByteOrder order = ByteOrder.ABCD, int unitCount = 1)
        => new("40001", "modbus-tcp", ModbusArea.HoldingRegister, 0, type, order, unitCount);

    [Fact]
    public void Int16_roundtrip()
    {
        var addr = Hr(TagDataType.Int16, ByteOrder.ABCD, 1);
        var regs = ModbusCodec.Encode((short)-1234, addr);
        Assert.Single(regs);
        var back = ModbusCodec.Decode(regs, 0, addr);
        Assert.Equal((short)-1234, back);
    }

    [Theory]
    [InlineData(ByteOrder.ABCD)]
    [InlineData(ByteOrder.BADC)]
    [InlineData(ByteOrder.CDAB)]
    [InlineData(ByteOrder.DCBA)]
    public void Int32_roundtrip_all_byte_orders(ByteOrder bo)
    {
        var addr = Hr(TagDataType.Int32, bo, 2);
        const int val = 0x12345678;
        var regs = ModbusCodec.Encode(val, addr);
        Assert.Equal(2, regs.Length);
        var back = ModbusCodec.Decode(regs, 0, addr);
        Assert.Equal(val, back);
    }

    [Theory]
    [InlineData(ByteOrder.ABCD)]
    [InlineData(ByteOrder.CDAB)]
    [InlineData(ByteOrder.DCBA)]
    [InlineData(ByteOrder.BADC)]
    public void Float32_roundtrip_all_byte_orders(ByteOrder bo)
    {
        var addr = Hr(TagDataType.Float32, bo, 2);
        const float val = 123.456f;
        var regs = ModbusCodec.Encode(val, addr);
        var back = ModbusCodec.Decode(regs, 0, addr);
        Assert.Equal(val, (float)back!);
    }

    [Theory]
    [InlineData(ByteOrder.ABCD)]
    [InlineData(ByteOrder.DCBA)]
    [InlineData(ByteOrder.CDAB)]
    [InlineData(ByteOrder.BADC)]
    public void Int64_roundtrip_all_byte_orders(ByteOrder bo)
    {
        var addr = Hr(TagDataType.Int64, bo, 4);
        const long val = 0x0102030405060708L;
        var regs = ModbusCodec.Encode(val, addr);
        Assert.Equal(4, regs.Length);
        var back = ModbusCodec.Decode(regs, 0, addr);
        Assert.Equal(val, back);
    }

    [Fact]
    public void String_roundtrip_ascii()
    {
        var addr = new ModbusAddress("40001:string[10]", "modbus-tcp",
            ModbusArea.HoldingRegister, 0, TagDataType.String, ByteOrder.ABCD, 5, length: 10);
        var regs = ModbusCodec.Encode("Hi!", addr);
        Assert.Equal(5, regs.Length);
        var back = ModbusCodec.Decode(regs, 0, addr);
        Assert.Equal("Hi!", back);
    }

    [Fact]
    public void ABCD_encodes_high_word_first()
    {
        // 0x12345678, ABCD: reg0=0x1234, reg1=0x5678
        var addr = Hr(TagDataType.Int32, ByteOrder.ABCD, 2);
        var regs = ModbusCodec.Encode(0x12345678, addr);
        Assert.Equal((ushort)0x1234, regs[0]);
        Assert.Equal((ushort)0x5678, regs[1]);
    }

    [Fact]
    public void CDAB_swaps_word_order()
    {
        var addr = Hr(TagDataType.Int32, ByteOrder.CDAB, 2);
        var regs = ModbusCodec.Encode(0x12345678, addr);
        Assert.Equal((ushort)0x5678, regs[0]);
        Assert.Equal((ushort)0x1234, regs[1]);
    }
}
