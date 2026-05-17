using Xunit;

namespace XZCommunication.Core.Tests;

public class DriverRegistryTests
{
    [Fact]
    public void Register_then_Resolve_returns_same_instance()
    {
        var reg = new DriverRegistry();
        var d = new FakeDriver();
        reg.Register(d);
        Assert.Same(d, reg.Resolve("fake"));
    }

    [Fact]
    public void Resolve_is_case_insensitive()
    {
        var reg = new DriverRegistry();
        reg.Register(new FakeDriver());
        Assert.Equal("fake", reg.Resolve("FAKE").Scheme);
        Assert.Equal("fake", reg.Resolve("Fake").Scheme);
    }

    [Fact]
    public void Duplicate_register_throws()
    {
        var reg = new DriverRegistry();
        reg.Register(new FakeDriver());
        Assert.Throws<System.InvalidOperationException>(() => reg.Register(new FakeDriver()));
    }

    [Fact]
    public void Resolve_unknown_throws_KeyNotFound()
    {
        var reg = new DriverRegistry();
        Assert.Throws<System.Collections.Generic.KeyNotFoundException>(() => reg.Resolve("nope"));
    }

    [Fact]
    public void TryResolve_returns_false_for_unknown_and_true_for_known()
    {
        var reg = new DriverRegistry();
        Assert.False(reg.TryResolve("nope", out _));
        reg.Register(new FakeDriver());
        Assert.True(reg.TryResolve("fake", out var d));
        Assert.NotNull(d);
    }

    [Fact]
    public void All_lists_registered()
    {
        var reg = new DriverRegistry();
        Assert.Empty(reg.All);
        reg.Register(new FakeDriver());
        Assert.Single(reg.All);
    }
}
