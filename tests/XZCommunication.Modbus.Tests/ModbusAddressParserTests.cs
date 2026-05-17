using Xunit;

namespace XZCommunication.Modbus.Tests;

public class ModbusAddressParserTests
{
    private static ModbusAddress Parse(string raw)
    {
        var p = new ModbusAddressParser("modbus-tcp");
        Assert.True(p.TryParse(raw, out var a, out _), raw);
        return Assert.IsType<ModbusAddress>(a);
    }

    [Theory]
    [InlineData("40001", ModbusArea.HoldingRegister, 0)]
    [InlineData("40010", ModbusArea.HoldingRegister, 9)]
    [InlineData("30001", ModbusArea.InputRegister, 0)]
    [InlineData("10001", ModbusArea.DiscreteInput, 0)]
    [InlineData("00001", ModbusArea.Coil, 0)]
    public void Modicon_5digit_areas(string raw, ModbusArea area, int offset)
    {
        var a = Parse(raw);
        Assert.Equal(area, a.Area);
        Assert.Equal(offset, a.Offset);
    }

    [Fact]
    public void Coil_default_type_is_bool()
    {
        var a = Parse("00001");
        Assert.Equal(TagDataType.Bool, a.DataType);
    }

    [Fact]
    public void HR_default_type_is_int16()
    {
        var a = Parse("40001");
        Assert.Equal(TagDataType.Int16, a.DataType);
        Assert.Equal(1, a.UnitCount);
    }

    [Theory]
    [InlineData("40001:int32",   TagDataType.Int32,   2)]
    [InlineData("40001:uint32",  TagDataType.UInt32,  2)]
    [InlineData("40001:float32", TagDataType.Float32, 2)]
    [InlineData("40001:int64",   TagDataType.Int64,   4)]
    [InlineData("40001:float64", TagDataType.Float64, 4)]
    public void Type_suffix_drives_DataType_and_UnitCount(string raw, TagDataType expected, int regs)
    {
        var a = Parse(raw);
        Assert.Equal(expected, a.DataType);
        Assert.Equal(regs, a.UnitCount);
    }

    [Fact]
    public void String_requires_length_on_HR()
    {
        var a = Parse("40001:string[20]");
        Assert.Equal(TagDataType.String, a.DataType);
        Assert.Equal(20, a.Length);
        Assert.Equal(10, a.UnitCount); // 20 chars / 2 per register
    }

    [Fact]
    public void Array_type_marks_DataType_Array_with_ElementType()
    {
        var a = Parse("40001:int16[5]");
        Assert.Equal(TagDataType.Array, a.DataType);
        Assert.Equal(TagDataType.Int16, a.ElementType);
        Assert.Equal(5, a.Length);
        Assert.Equal(5, a.UnitCount);
    }

    [Fact]
    public void Coil_with_non_bool_type_rejected()
    {
        var p = new ModbusAddressParser("modbus-tcp");
        Assert.False(p.TryParse("00001:int16", out _, out var err));
        Assert.Contains("Coil/DI", err);
    }

    [Fact]
    public void HR_with_bool_rejected()
    {
        var p = new ModbusAddressParser("modbus-tcp");
        Assert.False(p.TryParse("40001:bool", out _, out var err));
        Assert.Contains("bool", err);
    }

    [Fact]
    public void Invalid_modicon_rejected()
    {
        var p = new ModbusAddressParser("modbus-tcp");
        Assert.False(p.TryParse("99999", out _, out _));
        Assert.False(p.TryParse("abc", out _, out _));
        Assert.False(p.TryParse("", out _, out _));
    }

    [Fact]
    public void Six_digit_Modicon_extended()
    {
        var a = Parse("400001");
        Assert.Equal(ModbusArea.HoldingRegister, a.Area);
        Assert.Equal(0, a.Offset);
    }
}
