using Xunit;

namespace XZCommunication.Core.Tests;

public class ConnectionConfigSerializerTests
{
    private static (ConnectionConfigSerializer ser, DriverRegistry reg) Setup()
    {
        var reg = new DriverRegistry();
        reg.Register(new FakeDriver());
        return (new ConnectionConfigSerializer(reg), reg);
    }

    [Fact]
    public void Deserialize_dispatches_by_scheme_field_to_concrete_config_type()
    {
        var (ser, _) = Setup();
        const string json = """
        {
          "Connections": [
            {
              "Name": "A",
              "Config": { "Scheme": "fake", "Host": "1.2.3.4", "Port": 9999 }
            }
          ]
        }
        """;
        var file = ser.Deserialize(json);
        Assert.Single(file.Connections);
        var cfg = Assert.IsType<FakeConfig>(file.Connections[0].Config);
        Assert.Equal("1.2.3.4", cfg.Host);
        Assert.Equal(9999, cfg.Port);
    }

    [Fact]
    public void Deserialize_is_case_insensitive_on_scheme()
    {
        var (ser, _) = Setup();
        const string json = """
        { "Connections": [ { "Name": "A", "Config": { "scheme": "fake", "host": "h" } } ] }
        """;
        var file = ser.Deserialize(json);
        Assert.IsType<FakeConfig>(file.Connections[0].Config);
    }

    [Fact]
    public void Deserialize_unknown_scheme_throws_JsonException()
    {
        var (ser, _) = Setup();
        const string json = """
        { "Connections": [ { "Name": "A", "Config": { "Scheme": "nope" } } ] }
        """;
        Assert.Throws<System.Text.Json.JsonException>(() => ser.Deserialize(json));
    }

    [Fact]
    public void Roundtrip_preserves_concrete_config_fields()
    {
        var (ser, _) = Setup();
        var file = new ConnectionConfigFile
        {
            Connections = { new ConnectionDescriptor { Name = "A", Config = new FakeConfig { Host = "h", Port = 42 } } }
        };
        var json = ser.Serialize(file);
        var back = ser.Deserialize(json);
        var cfg = Assert.IsType<FakeConfig>(back.Connections[0].Config);
        Assert.Equal("h", cfg.Host);
        Assert.Equal(42, cfg.Port);
    }
}
