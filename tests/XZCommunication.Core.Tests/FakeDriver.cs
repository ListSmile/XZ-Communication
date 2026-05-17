using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Xunit;

namespace XZCommunication.Core.Tests;

/// <summary>
/// 测试用最简 fake 驱动: scheme="fake", 地址语法 = 任意字符串 (DataType=Int16),
/// CreateConnection 返回不会真正通讯的 stub。
/// </summary>
internal sealed class FakeConfig : ConnectionConfigBase
{
    public override string Scheme => "fake";
    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 1234;
}

internal sealed class FakeAddress : ITagAddress
{
    public FakeAddress(string raw) { Raw = raw; }
    public string Raw { get; }
    public TagDataType DataType => TagDataType.Int16;
    public ByteOrder ByteOrder => ByteOrder.ABCD;
    public int? Length => null;
    public TagDataType? ElementType => null;
    public string Scheme => "fake";
}

internal sealed class FakeAddressParser : IAddressParser
{
    public string Scheme => "fake";
    public bool TryParse(string raw, out ITagAddress? address, out string? error)
    {
        if (string.IsNullOrWhiteSpace(raw)) { address = null; error = "empty"; return false; }
        address = new FakeAddress(raw); error = null; return true;
    }
    public string Format(ITagAddress address) => address.Raw;
}

internal sealed class FakeConnection : IConnection
{
    private ConnectionState _state = ConnectionState.Disconnected;
    public FakeConnection(string name) { Name = name; }
    public string Name { get; }
    public string Scheme => "fake";
    public ConnectionState State => _state;
    public IConnectionDiagnostics Diagnostics { get; } = new DefaultDiagnostics();
    public event EventHandler<ConnectionStateChangedEventArgs>? StateChanged;

    private void SetState(ConnectionState ns)
    {
        var old = _state; if (old == ns) return; _state = ns;
        StateChanged?.Invoke(this, new ConnectionStateChangedEventArgs(old, ns, null));
    }

    public Task ConnectAsync(CancellationToken ct = default) { SetState(ConnectionState.Connected); return Task.CompletedTask; }
    public Task DisconnectAsync(CancellationToken ct = default) { SetState(ConnectionState.Disconnected); return Task.CompletedTask; }

    public Task<System.Collections.Generic.IReadOnlyList<TagReadResult>> ReadBatchAsync(
        System.Collections.Generic.IReadOnlyList<ITagAddress> addresses, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var arr = new TagReadResult[addresses.Count];
        for (var i = 0; i < addresses.Count; i++)
            arr[i] = TagReadResult.Ok(addresses[i], (short)i, now);
        return Task.FromResult<System.Collections.Generic.IReadOnlyList<TagReadResult>>(arr);
    }

    public Task WriteAsync(ITagAddress address, object value, CancellationToken ct = default) => Task.CompletedTask;
    public ValueTask DisposeAsync() => default;
}

internal sealed class FakeDriver : IConnectionDriver
{
    public string Scheme => "fake";
    public Type ConfigType => typeof(FakeConfig);
    public IAddressParser AddressParser { get; } = new FakeAddressParser();
    public ConnectionConfigBase CreateDefaultConfig() => new FakeConfig();
    public IConnection CreateConnection(string name, ConnectionConfigBase config, ILoggerFactory? loggerFactory = null)
        => new FakeConnection(name);
}
