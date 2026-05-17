using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NModbus;

namespace XZCommunication.Modbus;

/// <summary>
/// Modbus TCP/RTU 连接的公共实现。负责:
/// - 状态机 (Connecting → Connected/Disconnected/Faulted) 与 StateChanged 事件;
/// - 串行化 IO (单一 SemaphoreSlim 保证调用 NModbus master 的请求顺序);
/// - 批读: 按区域分组, 同区域内贪心合并为 "min..max 一次拉" 的请求, 受 MaxRegistersPerRead/MaxCoilsPerRead 上限切片;
/// - 字节序编解码 (委托给 ModbusCodec);
/// - 请求间最小间隔 (InterRequestDelayMs)。
///
/// 子类只需实现传输层 (TCP 打开 TcpClient / RTU 打开 SerialPort), 共享所有协议逻辑。
/// </summary>
internal abstract class ModbusConnectionBase : IConnection
{
    private readonly ModbusConfigBase _config;
    protected readonly ILogger Logger;
    private readonly SemaphoreSlim _ioGate = new(1, 1);
    private readonly DefaultDiagnostics _diag = new();
    private IModbusMaster? _master;
    private ConnectionState _state = ConnectionState.Disconnected;
    private DateTime _lastReqUtc;

    /// <summary>连接名称。</summary>
    public string Name { get; }
    /// <summary>协议方案名 (由子类给出)。</summary>
    public abstract string Scheme { get; }
    /// <summary>当前连接状态。</summary>
    public ConnectionState State => _state;
    /// <summary>连接诊断数据。</summary>
    public IConnectionDiagnostics Diagnostics => _diag;
    /// <summary>状态变更事件。</summary>
    public event EventHandler<ConnectionStateChangedEventArgs>? StateChanged;

    protected ModbusConfigBase Config => _config;

    /// <summary>
    /// 初始化 Modbus 连接公共逻辑。
    /// </summary>
    /// <param name="name">连接名。</param>
    /// <param name="config">Modbus 配置。</param>
    /// <param name="loggerFactory">日志工厂。</param>
    protected ModbusConnectionBase(string name, ModbusConfigBase config, ILoggerFactory? loggerFactory)
    {
        Name = name ?? throw new ArgumentNullException(nameof(name));
        _config = config ?? throw new ArgumentNullException(nameof(config));
        Logger = (loggerFactory ?? NullLoggerFactory.Instance)
            .CreateLogger($"XZCommunication.Modbus[{name}]");
    }

    /// <summary>子类: 打开传输层并返回 NModbus master 实例。</summary>
    protected abstract Task<IModbusMaster> OpenMasterAsync(CancellationToken cancellationToken);

    /// <summary>子类: 释放底层传输 (TcpClient / SerialPort)。</summary>
    protected abstract void DisposeTransport();

    /// <summary>
    /// 建立连接并创建协议主站实例。
    /// </summary>
    public async Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        await _ioGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            // 若已经连接则快速返回, 避免重复建链。
            if (_state == ConnectionState.Connected) return;
            ChangeState(ConnectionState.Connecting);
            try
            {
                // 由子类提供具体传输层打开逻辑 (TCP/RTU)。
                _master = await OpenMasterAsync(cancellationToken).ConfigureAwait(false);
                ChangeState(ConnectionState.Connected);
            }
            catch (Exception ex)
            {
                _diag.RecordError(ex);
                ChangeState(ConnectionState.Disconnected, ex);
                throw new ConnectionException("Modbus 连接失败。", ex, Name);
            }
        }
        finally { _ioGate.Release(); }
    }

    /// <summary>
    /// 主动断开连接并销毁主站与底层传输对象。
    /// </summary>
    public async Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        await _ioGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            DisposeMasterAndTransport();
            ChangeState(ConnectionState.Disconnected);
        }
        finally { _ioGate.Release(); }
    }

    /// <summary>
    /// 批量读取多个地址。该实现会按区域聚合并尽量合并区间以减少报文数量。
    /// </summary>
    public async Task<IReadOnlyList<TagReadResult>> ReadBatchAsync(
        IReadOnlyList<ITagAddress> addresses,
        CancellationToken cancellationToken = default)
    {
        if (addresses is null) throw new ArgumentNullException(nameof(addresses));
        if (_state != ConnectionState.Connected || _master is null)
            throw new ConnectionException("尚未连接。", Name);

        var results = new TagReadResult?[addresses.Count];

        // 拿出合法的 ModbusAddress; 其他地址类型直接输出失败结果, 不影响其他点。
        var indexed = new List<(ModbusAddress Addr, int Index)>(addresses.Count);
        for (int i = 0; i < addresses.Count; i++)
        {
            if (addresses[i] is ModbusAddress ma) indexed.Add((ma, i));
            else results[i] = TagReadResult.Fail(addresses[i],
                new TagException("地址不是 ModbusAddress 类型。", null, addresses[i].Raw), DateTime.UtcNow);
        }

        await _ioGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            foreach (var grp in indexed.GroupBy(t => t.Addr.Area))
            {
                // 同区域内按偏移升序, 便于做“相邻区间合并”。
                var sorted = grp.OrderBy(t => t.Addr.Offset).ToList();
                bool isBit = grp.Key == ModbusArea.Coil || grp.Key == ModbusArea.DiscreteInput;
                int areaMax = isBit ? _config.MaxCoilsPerRead : _config.MaxRegistersPerRead;

                int i = 0;
                while (i < sorted.Count)
                {
                    int j = i;
                    int start = sorted[i].Addr.Offset;
                    int end = sorted[i].Addr.Offset + sorted[i].Addr.UnitCount;
                    while (j + 1 < sorted.Count)
                    {
                        var nextEnd = sorted[j + 1].Addr.Offset + sorted[j + 1].Addr.UnitCount;
                        if (nextEnd - start > areaMax) break;
                        j++;
                        if (nextEnd > end) end = nextEnd;
                    }
                    // [start, end) 是本次合并后的读取窗口。
                    int count = end - start;
                    await ApplyInterRequestDelayAsync(cancellationToken).ConfigureAwait(false);

                    var sw = Stopwatch.StartNew();
                    try
                    {
                        if (isBit)
                        {
                            // bit 区域: 每个地址读取单 bit 值。
                            bool[] bits = grp.Key == ModbusArea.Coil
                                ? await _master.ReadCoilsAsync(_config.UnitId, (ushort)start, (ushort)count).ConfigureAwait(false)
                                : await _master.ReadInputsAsync(_config.UnitId, (ushort)start, (ushort)count).ConfigureAwait(false);
                            _diag.RecordSuccess(sw.Elapsed, (count + 7) / 8);
                            var ts = DateTime.UtcNow;
                            for (int k = i; k <= j; k++)
                            {
                                var t = sorted[k];
                                var v = bits[t.Addr.Offset - start];
                                results[t.Index] = TagReadResult.Ok(t.Addr, v, ts);
                            }
                        }
                        else
                        {
                            // register 区域: 先读 ushort[], 再按地址类型/字节序解码成 CLR 值。
                            ushort[] regs = grp.Key == ModbusArea.HoldingRegister
                                ? await _master.ReadHoldingRegistersAsync(_config.UnitId, (ushort)start, (ushort)count).ConfigureAwait(false)
                                : await _master.ReadInputRegistersAsync(_config.UnitId, (ushort)start, (ushort)count).ConfigureAwait(false);
                            _diag.RecordSuccess(sw.Elapsed, count * 2);
                            var ts = DateTime.UtcNow;
                            for (int k = i; k <= j; k++)
                            {
                                var t = sorted[k];
                                int off = t.Addr.Offset - start;
                                var v = ModbusCodec.Decode(regs, off, t.Addr);
                                results[t.Index] = TagReadResult.Ok(t.Addr, v, ts);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        _diag.RecordError(ex);
                        // 单片段失败不抛出到整批, 仅把该片段点位标记为 Fail, 其余片段继续执行。
                        Logger.LogDebug(ex, "批读片段失败 area={Area} start={Start} count={Count}", grp.Key, start, count);
                        var ts = DateTime.UtcNow;
                        for (int k = i; k <= j; k++)
                        {
                            var t = sorted[k];
                            results[t.Index] = TagReadResult.Fail(t.Addr, ex, ts);
                        }
                        ChangeState( ConnectionState.Disconnected);
                    }

                    i = j + 1;
                }
            }
        }
        finally { _ioGate.Release(); }

        // 最终保证每个输入地址都有结果, 防止上层按索引消费时遇到 null。
        // 最终结果数组保证非 null
        var final = new TagReadResult[results.Length];
        for (int k = 0; k < results.Length; k++)
            final[k] = results[k] ?? TagReadResult.Fail(addresses[k],
                new TagException("未生成结果 (内部错误)。"), DateTime.UtcNow);
        return final;
    }

    /// <summary>
    /// 写单点地址。仅支持可写区域 (Coil/HoldingRegister)。
    /// </summary>
    public async Task WriteAsync(ITagAddress address, object value, CancellationToken cancellationToken = default)
    {
        if (address is null) throw new ArgumentNullException(nameof(address));
        if (value is null) throw new ArgumentNullException(nameof(value));
        if (address is not ModbusAddress addr)
            throw new TagException("地址不是 ModbusAddress 类型。", null, address.Raw);
        if (_state != ConnectionState.Connected || _master is null)
            throw new ConnectionException("尚未连接。", Name);

        await _ioGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await ApplyInterRequestDelayAsync(cancellationToken).ConfigureAwait(false);
            var sw = Stopwatch.StartNew();
            try
            {
                // Modbus 写功能码映射:
                // Coil -> FC5 (单线圈)
                // HoldingRegister -> FC6/FC16 (单/多寄存器)
                switch (addr.Area)
                {
                    case ModbusArea.Coil:
                        await _master.WriteSingleCoilAsync(_config.UnitId, addr.Offset, Convert.ToBoolean(value))
                            .ConfigureAwait(false);
                        _diag.RecordSuccess(sw.Elapsed, 1);
                        break;
                    case ModbusArea.HoldingRegister:
                    {
                        var regs = ModbusCodec.Encode(value, addr);
                        if (regs.Length == 1)
                            await _master.WriteSingleRegisterAsync(_config.UnitId, addr.Offset, regs[0])
                                .ConfigureAwait(false);
                        else
                            await _master.WriteMultipleRegistersAsync(_config.UnitId, addr.Offset, regs)
                                .ConfigureAwait(false);
                        _diag.RecordSuccess(sw.Elapsed, regs.Length * 2);
                        break;
                    }
                    default:
                        throw new TagException($"区域 {addr.Area} 不可写。", null, addr.Raw);
                }
            }
            catch (XZCommunicationException) { throw; }
            catch (Exception ex)
            {
                _diag.RecordError(ex);
                throw new ProtocolException("Modbus 写入失败。", ex);
            }
        }
        finally { _ioGate.Release(); }
    }

    /// <summary>
    /// 统一执行请求间隔节流, 保护慢设备并降低总线拥塞概率。
    /// </summary>
    private async Task ApplyInterRequestDelayAsync(CancellationToken ct)
    {
        if (_config.InterRequestDelayMs <= 0) { _lastReqUtc = DateTime.UtcNow; return; }
        var elapsed = DateTime.UtcNow - _lastReqUtc;
        var need = TimeSpan.FromMilliseconds(_config.InterRequestDelayMs) - elapsed;
        if (need > TimeSpan.Zero) await Task.Delay(need, ct).ConfigureAwait(false);
        _lastReqUtc = DateTime.UtcNow;
    }

    /// <summary>
    /// 切换状态并触发事件。若订阅方异常, 仅记录日志不影响主流程。
    /// </summary>
    protected void ChangeState(ConnectionState newState, Exception? error = null)
    {
        if (newState == _state) return;
        var old = _state;
        _state = newState;
        try { StateChanged?.Invoke(this, new ConnectionStateChangedEventArgs(old, newState, error)); }
        catch (Exception ex) { Logger.LogWarning(ex, "StateChanged 订阅者抛出异常。"); }
    }

    /// <summary>
    /// 释放主站对象与子类传输对象。
    /// </summary>
    private void DisposeMasterAndTransport()
    {
        try { _master?.Dispose(); } catch { }
        _master = null;
        try { DisposeTransport(); } catch { }
    }

    /// <summary>
    /// 异步释放连接资源。该方法幂等。
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        try { await DisconnectAsync().ConfigureAwait(false); } catch { }
        try { _ioGate.Dispose(); } catch { }
    }
}
