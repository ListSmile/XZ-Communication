using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using libplctag;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using PlcTag = libplctag.Tag;

namespace XZCommunication.EthernetIP;

/// <summary>
/// EtherNet/IP 连接 (基于 libplctag)。
///
/// libplctag 模型: 每个 PLC 标签对应一个 libplctag.Tag 实例; 实例持有自己的 socket/会话池
/// (libplctag 内部按 gateway+path 自动复用连接)。我们的 ReadBatchAsync 通过 Task.WhenAll
/// 并发触发每个 tag 的 ReadAsync, libplctag 在底层会合并请求到同一 CIP 会话。
///
/// 状态: ConnectAsync 不实际建立网络连接 — 只验证配置可用 (libplctag 是惰性连接);
/// 首次访问某个具体 tag 时才会真正发起 TCP/CIP 握手。所以"已连接"对 EIP 仅意味着
/// "可以发起 IO 请求", 真正的断线会反映在每次 Read/Write 的错误上。
/// </summary>
internal sealed class EthernetIpConnection : IConnection
{
    private readonly EthernetIpConfig _cfg;
    private readonly ILogger _logger;
    private readonly DefaultDiagnostics _diag = new();
    private readonly ConcurrentDictionary<string, PlcTag> _tags = new(StringComparer.Ordinal);
    private readonly SemaphoreSlim _stateGate = new(1, 1);
    private ConnectionState _state = ConnectionState.Disconnected;

    public string Name { get; }
    public string Scheme => "eip";
    public ConnectionState State => _state;
    public IConnectionDiagnostics Diagnostics => _diag;
    public event EventHandler<ConnectionStateChangedEventArgs>? StateChanged;

    public EthernetIpConnection(string name, EthernetIpConfig config, ILoggerFactory? loggerFactory)
    {
        Name = name ?? throw new ArgumentNullException(nameof(name));
        _cfg = config ?? throw new ArgumentNullException(nameof(config));
        _logger = (loggerFactory ?? NullLoggerFactory.Instance)
            .CreateLogger($"XZCommunication.EthernetIP[{name}]");
    }

    public async Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        await _stateGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_state == ConnectionState.Connected) return;
            ChangeState(ConnectionState.Connecting);
            // libplctag 惰性连接; 这里仅切到 Connected 即可。
            ChangeState(ConnectionState.Connected);
        }
        finally { _stateGate.Release(); }
    }

    public async Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        await _stateGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            foreach (var kv in _tags)
            {
                try { kv.Value.Dispose(); } catch { }
            }
            _tags.Clear();
            ChangeState(ConnectionState.Disconnected);
        }
        finally { _stateGate.Release(); }
    }

    public async Task<IReadOnlyList<TagReadResult>> ReadBatchAsync(
        IReadOnlyList<ITagAddress> addresses,
        CancellationToken cancellationToken = default)
    {
        if (addresses is null) throw new ArgumentNullException(nameof(addresses));
        if (_state != ConnectionState.Connected)
            throw new ConnectionException("尚未连接。", Name);

        var tasks = new Task<TagReadResult>[addresses.Count];
        for (int i = 0; i < addresses.Count; i++)
        {
            var a = addresses[i];
            tasks[i] = ReadSingleAsync(a, cancellationToken);
        }
        return await Task.WhenAll(tasks).ConfigureAwait(false);
    }

    private async Task<TagReadResult> ReadSingleAsync(ITagAddress address, CancellationToken ct)
    {
        if (address is not EthernetIpAddress eip)
            return TagReadResult.Fail(address,
                new TagException("地址不是 EthernetIpAddress 类型。", null, address.Raw), DateTime.UtcNow);

        PlcTag? tag = null;
        var sw = Stopwatch.StartNew();
        try
        {
            tag = await GetOrInitTagAsync(eip, ct).ConfigureAwait(false);
            await tag.ReadAsync(ct).ConfigureAwait(false);
            var value = DecodeTag(tag, eip);
            _diag.RecordSuccess(sw.Elapsed, (long)(tag.ElementSize ?? 0) * (tag.ElementCount ?? 0));
            return TagReadResult.Ok(eip, value, DateTime.UtcNow);
        }
        catch (Exception ex)
        {
            _diag.RecordError(ex);
            _logger.LogDebug(ex, "读取 {Tag} 失败", eip.TagName);
            return TagReadResult.Fail(eip, ex, DateTime.UtcNow);
        }
    }

    public async Task WriteAsync(ITagAddress address, object value, CancellationToken cancellationToken = default)
    {
        if (address is null) throw new ArgumentNullException(nameof(address));
        if (value is null) throw new ArgumentNullException(nameof(value));
        if (address is not EthernetIpAddress eip)
            throw new TagException("地址不是 EthernetIpAddress 类型。", null, address.Raw);
        if (_state != ConnectionState.Connected)
            throw new ConnectionException("尚未连接。", Name);

        var sw = Stopwatch.StartNew();
        try
        {
            var tag = await GetOrInitTagAsync(eip, cancellationToken).ConfigureAwait(false);
            EncodeAndSet(tag, eip, value);
            await tag.WriteAsync(cancellationToken).ConfigureAwait(false);
            _diag.RecordSuccess(sw.Elapsed, (long)(tag.ElementSize ?? 0) * (tag.ElementCount ?? 0));
        }
        catch (XZCommunicationException) { throw; }
        catch (Exception ex)
        {
            _diag.RecordError(ex);
            throw new ProtocolException($"EIP 写入 {eip.TagName} 失败。", ex);
        }
    }

    private async Task<PlcTag> GetOrInitTagAsync(EthernetIpAddress eip, CancellationToken ct)
    {
        if (_tags.TryGetValue(eip.Raw, out var existing)) return existing;

        var tag = new PlcTag
        {
            Name = eip.TagName,
            Gateway = _cfg.Gateway,
            Path = _cfg.Path,
            PlcType = _cfg.PlcType,
            Protocol = _cfg.Protocol,
            ElementSize = eip.ElementSize,
            ElementCount = eip.ElementCount,
            Timeout = _cfg.TimeoutMilliseconds > 0
                ? TimeSpan.FromMilliseconds(_cfg.TimeoutMilliseconds)
                : TimeSpan.FromSeconds(5),
        };
        await tag.InitializeAsync(ct).ConfigureAwait(false);

        var added = _tags.GetOrAdd(eip.Raw, tag);
        if (!ReferenceEquals(added, tag))
        {
            try { tag.Dispose(); } catch { }
        }
        return added;
    }

    private static object? DecodeTag(PlcTag tag, EthernetIpAddress eip)
    {
        if (eip.DataType == TagDataType.Array && eip.ElementType is { } et)
            return DecodeArray(tag, et, eip.Length ?? (tag.ElementCount ?? 1));

        return eip.DataType switch
        {
            TagDataType.Bool    => tag.GetUInt8(0) != 0,
            TagDataType.Int16   => tag.ElementSize == 1 ? (object)tag.GetInt8(0) : tag.GetInt16(0),
            TagDataType.UInt16  => tag.ElementSize == 1 ? (object)tag.GetUInt8(0) : tag.GetUInt16(0),
            TagDataType.Int32   => tag.GetInt32(0),
            TagDataType.UInt32  => tag.GetUInt32(0),
            TagDataType.Int64   => tag.GetInt64(0),
            TagDataType.UInt64  => tag.GetUInt64(0),
            TagDataType.Float32 => tag.GetFloat32(0),
            TagDataType.Float64 => tag.GetFloat64(0),
            TagDataType.String  => tag.GetString(0),
            _ => null,
        };
    }

    private static Array DecodeArray(PlcTag tag, TagDataType et, int count)
    {
        int es = tag.ElementSize ?? 1;
        switch (et)
        {
            case TagDataType.Int16:
                {
                    var a = new short[count];
                    for (int i = 0; i < count; i++) a[i] = tag.GetInt16(i * es);
                    return a;
                }
            case TagDataType.UInt16:
                {
                    var a = new ushort[count];
                    for (int i = 0; i < count; i++) a[i] = tag.GetUInt16(i * es);
                    return a;
                }
            case TagDataType.Int32:
                {
                    var a = new int[count];
                    for (int i = 0; i < count; i++) a[i] = tag.GetInt32(i * es);
                    return a;
                }
            case TagDataType.UInt32:
                {
                    var a = new uint[count];
                    for (int i = 0; i < count; i++) a[i] = tag.GetUInt32(i * es);
                    return a;
                }
            case TagDataType.Float32:
                {
                    var a = new float[count];
                    for (int i = 0; i < count; i++) a[i] = tag.GetFloat32(i * es);
                    return a;
                }
            default:
                throw new NotSupportedException($"Array of {et} 暂未实现。");
        }
    }

    private static void EncodeAndSet(PlcTag tag, EthernetIpAddress eip, object value)
    {
        switch (eip.DataType)
        {
            case TagDataType.Bool:    tag.SetUInt8(0, Convert.ToBoolean(value) ? (byte)1 : (byte)0); break;
            case TagDataType.Int16:
                if (tag.ElementSize == 1) tag.SetInt8(0, (sbyte)Convert.ToInt16(value));
                else tag.SetInt16(0, Convert.ToInt16(value));
                break;
            case TagDataType.UInt16:
                if (tag.ElementSize == 1) tag.SetUInt8(0, (byte)Convert.ToUInt16(value));
                else tag.SetUInt16(0, Convert.ToUInt16(value));
                break;
            case TagDataType.Int32:   tag.SetInt32(0, Convert.ToInt32(value));     break;
            case TagDataType.UInt32:  tag.SetUInt32(0, Convert.ToUInt32(value));   break;
            case TagDataType.Int64:   tag.SetInt64(0, Convert.ToInt64(value));     break;
            case TagDataType.UInt64:  tag.SetUInt64(0, Convert.ToUInt64(value));   break;
            case TagDataType.Float32: tag.SetFloat32(0, Convert.ToSingle(value));  break;
            case TagDataType.Float64: tag.SetFloat64(0, Convert.ToDouble(value));  break;
            case TagDataType.String:  tag.SetString(0, Convert.ToString(value) ?? string.Empty); break;
            default: throw new NotSupportedException($"写入 {eip.DataType} 暂未实现。");
        }
    }

    private void ChangeState(ConnectionState newState, Exception? error = null)
    {
        if (newState == _state) return;
        var old = _state;
        _state = newState;
        try { StateChanged?.Invoke(this, new ConnectionStateChangedEventArgs(old, newState, error)); }
        catch (Exception ex) { _logger.LogWarning(ex, "StateChanged 订阅者抛出异常。"); }
    }

    public async ValueTask DisposeAsync()
    {
        try { await DisconnectAsync().ConfigureAwait(false); } catch { }
        try { _stateGate.Dispose(); } catch { }
    }
}
