using System;
using System.Threading;
using Xunit;

namespace XZCommunication.Core.Tests;

public class TagTests
{
    private static BoundTag NewTag(string raw = "X")
    {
        var addr = new FakeAddress(raw);
        return new BoundTag("PLC1", addr);
    }

    [Fact]
    public void SetValue_raises_PropertyChanged_on_first_write()
    {
        var t = NewTag();
        t.MinDispatchInterval = TimeSpan.Zero;
        var count = 0;
        t.PropertyChanged += (_, _) => count++;
        t.SetValueInternal((short)42, TagQuality.Good, DateTime.UtcNow);
        // Value/Quality/Timestamp 三条
        Assert.Equal(3, count);
        Assert.Equal((short)42, t.Value);
        Assert.Equal(TagQuality.Good, t.Quality);
    }

    [Fact]
    public void SetValue_with_same_value_does_not_raise()
    {
        var t = NewTag();
        t.MinDispatchInterval = TimeSpan.Zero;
        t.SetValueInternal((short)1, TagQuality.Good, DateTime.UtcNow);
        var count = 0;
        t.PropertyChanged += (_, _) => count++;
        t.SetValueInternal((short)1, TagQuality.Good, DateTime.UtcNow);
        Assert.Equal(0, count);
    }

    [Fact]
    public void SetValue_with_different_quality_raises_even_if_value_unchanged()
    {
        var t = NewTag();
        t.MinDispatchInterval = TimeSpan.Zero;
        t.SetValueInternal((short)1, TagQuality.Good, DateTime.UtcNow);
        var count = 0;
        t.PropertyChanged += (_, _) => count++;
        t.SetValueInternal((short)1, TagQuality.Bad, DateTime.UtcNow);
        Assert.True(count > 0);
        Assert.Equal(TagQuality.Bad, t.Quality);
    }

    [Fact]
    public void Deadband_suppresses_small_changes()
    {
        var t = NewTag();
        t.MinDispatchInterval = TimeSpan.Zero;
        t.Deadband = 0.5;
        t.SetValueInternal(10.0, TagQuality.Good, DateTime.UtcNow);
        var count = 0;
        t.PropertyChanged += (_, _) => count++;
        t.SetValueInternal(10.2, TagQuality.Good, DateTime.UtcNow);
        Assert.Equal(0, count);
        t.SetValueInternal(11.0, TagQuality.Good, DateTime.UtcNow);
        Assert.True(count > 0);
    }

    [Fact]
    public void Throttle_drops_intermediate_events_but_persists_value()
    {
        var t = NewTag();
        t.MinDispatchInterval = TimeSpan.FromMilliseconds(500);
        t.SetValueInternal((short)1, TagQuality.Good, DateTime.UtcNow);
        var count = 0;
        t.PropertyChanged += (_, _) => count++;
        t.SetValueInternal((short)2, TagQuality.Good, DateTime.UtcNow); // 在节流窗内
        Assert.Equal(0, count);
        // 值仍然写入 (UI 可下次刷新读到最新)
        Assert.Equal((short)2, t.Value);
    }
}
