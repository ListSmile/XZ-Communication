using Xunit;

namespace XZCommunication.EthernetIP.Tests;

public class EthernetIpAddressParserTests
{
    private static EthernetIpAddress Parse(string raw)
    {
        var p = new EthernetIpAddressParser("eip");
        Assert.True(p.TryParse(raw, out var a, out _), raw);
        return Assert.IsType<EthernetIpAddress>(a);
    }

    [Fact]
    public void Bare_tag_defaults_to_DINT_Int32()
    {
        var a = Parse("MyTag");
        Assert.Equal("MyTag", a.TagName);
        Assert.Equal(TagDataType.Int32, a.DataType);
        Assert.Equal(4, a.ElementSize);
        Assert.Equal(1, a.ElementCount);
    }

    [Theory]
    [InlineData("X|bool",    TagDataType.Bool,    1)]
    [InlineData("X|int",     TagDataType.Int16,   2)]
    [InlineData("X|int16",   TagDataType.Int16,   2)]
    [InlineData("X|dint",    TagDataType.Int32,   4)]
    [InlineData("X|int32",   TagDataType.Int32,   4)]
    [InlineData("X|lint",    TagDataType.Int64,   8)]
    [InlineData("X|real",    TagDataType.Float32, 4)]
    [InlineData("X|float32", TagDataType.Float32, 4)]
    [InlineData("X|lreal",   TagDataType.Float64, 8)]
    public void Type_suffix_maps_AB_aliases(string raw, TagDataType type, int size)
    {
        var a = Parse(raw);
        Assert.Equal(type, a.DataType);
        Assert.Equal(size, a.ElementSize);
        Assert.Equal(1, a.ElementCount);
    }

    [Fact]
    public void Array_suffix_marks_DataType_Array_and_count()
    {
        var a = Parse("Arr|int16[10]");
        Assert.Equal(TagDataType.Array, a.DataType);
        Assert.Equal(TagDataType.Int16, a.ElementType);
        Assert.Equal(10, a.Length);
        Assert.Equal(10, a.ElementCount);
        Assert.Equal(2, a.ElementSize); // INT16 = 2 bytes
    }

    [Fact]
    public void String_uses_AB_STRING_UDT_size()
    {
        var a = Parse("S|string[82]");
        Assert.Equal(TagDataType.String, a.DataType);
        Assert.Equal(82, a.Length);
        Assert.Equal(88, a.ElementSize); // AB STRING UDT size
        Assert.Equal(1, a.ElementCount);
    }

    [Fact]
    public void String_default_length_is_82_when_omitted_with_explicit_string_type()
    {
        var p = new EthernetIpAddressParser("eip");
        Assert.True(p.TryParse("S|string", out var a, out _));
        var eip = Assert.IsType<EthernetIpAddress>(a);
        Assert.Equal(TagDataType.String, eip.DataType);
        Assert.Equal(82, eip.Length);
    }

    [Fact]
    public void Program_scoped_tag_preserves_colon()
    {
        var a = Parse("Program:Main.Speed|float32");
        Assert.Equal("Program:Main.Speed", a.TagName);
        Assert.Equal(TagDataType.Float32, a.DataType);
    }

    [Fact]
    public void Last_pipe_used_as_type_delimiter()
    {
        // 如果 tag 名里出现 '|' (实际上 AB 不允许, 但解析器应取最后一个 '|')
        var a = Parse("Some|Tag|dint");
        Assert.Equal("Some|Tag", a.TagName);
        Assert.Equal(TagDataType.Int32, a.DataType);
    }

    [Fact]
    public void Empty_raw_rejected()
    {
        var p = new EthernetIpAddressParser("eip");
        Assert.False(p.TryParse("", out _, out var err));
        Assert.NotNull(err);
    }

    [Fact]
    public void Unknown_type_rejected()
    {
        var p = new EthernetIpAddressParser("eip");
        Assert.False(p.TryParse("X|widget", out _, out var err));
        Assert.Contains("widget", err);
    }

    [Fact]
    public void Invalid_array_length_rejected()
    {
        var p = new EthernetIpAddressParser("eip");
        Assert.False(p.TryParse("X|int16[0]", out _, out _));
        Assert.False(p.TryParse("X|int16[abc]", out _, out _));
        Assert.False(p.TryParse("X|int16[10", out _, out _));
    }
}
