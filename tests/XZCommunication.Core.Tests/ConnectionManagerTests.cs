using System;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace XZCommunication.Core.Tests;

public class ConnectionManagerTests
{
    private static ConnectionManager NewManager()
    {
        var reg = new DriverRegistry();
        reg.Register(new FakeDriver());
        return new ConnectionManager(reg);
    }

    [Fact]
    public void AddConnection_then_GetConnection_returns_same()
    {
        var m = NewManager();
        var c = m.AddConnection("A", new FakeConfig());
        Assert.Same(c, m.GetConnection("A"));
    }

    [Fact]
    public void AddConnection_with_dot_in_name_throws()
    {
        var m = NewManager();
        Assert.Throws<ArgumentException>(() => m.AddConnection("A.B", new FakeConfig()));
    }

    [Fact]
    public void AddConnection_duplicate_throws()
    {
        var m = NewManager();
        m.AddConnection("A", new FakeConfig());
        Assert.Throws<InvalidOperationException>(() => m.AddConnection("A", new FakeConfig()));
    }

    [Fact]
    public void CreateTag_path_splits_on_first_dot()
    {
        var m = NewManager();
        m.AddConnection("PLC1", new FakeConfig());
        var t = m.CreateTag("PLC1.40001:int16");
        Assert.Equal("40001:int16", t.Address.Raw);
        Assert.Equal("PLC1", t.ConnectionName);
    }

    [Fact]
    public void CreateTag_unknown_connection_throws()
    {
        var m = NewManager();
        Assert.Throws<System.Collections.Generic.KeyNotFoundException>(() => m.CreateTag("Nope.X"));
    }

    [Fact]
    public async Task Dispose_releases_connection()
    {
        var m = NewManager();
        m.AddConnection("A", new FakeConfig());
        await m.DisposeAsync();
        // 再次 AddConnection 应抛 ObjectDisposedException
        Assert.Throws<ObjectDisposedException>(() => m.AddConnection("B", new FakeConfig()));
    }
}
