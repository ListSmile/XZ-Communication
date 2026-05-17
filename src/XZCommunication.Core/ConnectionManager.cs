using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace XZCommunication;

/// <summary>
/// 默认 IConnectionManager 实现。线程安全, 一般以单例形式使用。
///
/// 职责:
/// - 持有 DriverRegistry, 按 scheme 路由配置到对应驱动;
/// - 创建/持有 IConnection 实例, 并为每个连接创建一个 BatchScheduler;
/// - 解析 "{connectionName}.{rawAddress}" 字符串路径, 创建 Tag 并注册到对应调度器;
/// - 监听 IConnection.StateChanged, 在断线时按 <see cref="ReconnectPolicy"/> 自动重连。
/// </summary>
public sealed class ConnectionManager : IConnectionManager, IAsyncDisposable
{
    private readonly object _gate = new();
    private readonly Dictionary<string, ConnectionEntry> _entries =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly ILogger _logger;
    private bool _disposed;

    public IDriverRegistry Drivers { get; }
    public ILoggerFactory LoggerFactory { get; }

    /// <summary>默认重连策略; 新增连接时复制一份给该连接独占使用。</summary>
    public ReconnectPolicy DefaultReconnectPolicy { get; set; } = new();

    /// <summary>
    /// 初始化连接管理器。
    /// </summary>
    /// <param name="drivers">可选驱动注册表, 未提供时使用默认注册表实例。</param>
    /// <param name="loggerFactory">可选日志工厂, 未提供时使用空日志。</param>
    public ConnectionManager(IDriverRegistry? drivers = null, ILoggerFactory? loggerFactory = null)
    {
        Drivers = drivers ?? new DriverRegistry();
        LoggerFactory = loggerFactory ?? NullLoggerFactory.Instance;
        _logger = LoggerFactory.CreateLogger<ConnectionManager>();
    }

    public IReadOnlyCollection<IConnection> Connections
    {
        get
        {
            lock (_gate)
                return new ReadOnlyCollection<IConnection>(
                    _entries.Values.Select(e => e.Connection).ToList());
        }
    }

    public IConnection AddConnection(string name, ConnectionConfigBase config)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("name 不能为空。", nameof(name));
        if (name.Contains('.')) throw new ArgumentException("连接名不能包含 '.' (用作 Tag 路径分隔符)。", nameof(name));
        if (config is null) throw new ArgumentNullException(nameof(config));

        // 1) 先按配置 scheme 找到驱动策略。
        var driver = Drivers.Resolve(config.Scheme);
        if (!driver.ConfigType.IsInstanceOfType(config))
            throw new ArgumentException(
                $"配置类型 {config.GetType().Name} 与驱动 '{config.Scheme}' 要求的 {driver.ConfigType.Name} 不匹配。",
                nameof(config));

        // 2) 用驱动创建连接 + 为该连接绑定独立调度器和独立重连策略副本。
        var connection = driver.CreateConnection(name, config, LoggerFactory);
        var scheduler = new BatchScheduler(connection, LoggerFactory);
        var policy = ClonePolicy(DefaultReconnectPolicy);
        var entry = new ConnectionEntry(connection, scheduler, policy);

        lock (_gate)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(ConnectionManager));
            if (_entries.ContainsKey(name))
                throw new InvalidOperationException($"已存在名为 '{name}' 的连接。");
            _entries[name] = entry;
        }

        // 3) 监听状态变化, 驱动重连流程。
        connection.StateChanged += (s, e) => OnConnectionStateChanged(entry, e);
        _logger.LogInformation("已注册连接 {Name} (scheme={Scheme})", name, config.Scheme);
        return connection;
    }

    /// <summary>
    /// 获取指定连接。未找到抛异常。
    /// </summary>
    public IConnection GetConnection(string name)
    {
        if (TryGetConnection(name, out var c) && c is not null) return c;
        throw new KeyNotFoundException($"未找到名为 '{name}' 的连接。");
    }

    /// <summary>
    /// 尝试获取连接。名称为空白时返回 false。
    /// </summary>
    public bool TryGetConnection(string name, out IConnection? connection)
    {
        if (string.IsNullOrWhiteSpace(name)) { connection = null; return false; }
        lock (_gate)
        {
            if (_entries.TryGetValue(name, out var entry)) { connection = entry.Connection; return true; }
            connection = null;
            return false;
        }
    }

    /// <summary>
    /// 通过 "{connectionName}.{rawAddress}" 路径创建 Tag。
    /// </summary>
    public Tag CreateTag(string path, string? name = null)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("path 不能为空。", nameof(path));
        var dot = path.IndexOf('.');
        if (dot <= 0 || dot >= path.Length - 1)
            throw new ArgumentException(
                "path 必须形如 \"{connectionName}.{rawAddress}\", 例如 \"PLC1.40001\"。",
                nameof(path));

        // 仅在第一个点号处分割, 允许 rawAddress 内再包含点号 (由协议解析器解释)。
        var connName = path.Substring(0, dot);
        var rawAddress = path.Substring(dot + 1);

        var entry = GetEntry(connName);
        var driver = Drivers.Resolve(entry.Connection.Scheme);
        // 地址解析失败在此统一转为 TagException, 保留协议解析返回的错误文本。
        if (!driver.AddressParser.TryParse(rawAddress, out var address, out var err) || address is null)
            throw new TagException($"地址解析失败: {err}", name, rawAddress);

        return CreateTagCore(entry, address, name);
    }

    /// <summary>
    /// 通过显式地址对象创建 Tag, 跳过字符串解析。
    /// </summary>
    public Tag CreateTag(string connectionName, ITagAddress address, string? name = null)
    {
        if (address is null) throw new ArgumentNullException(nameof(address));
        var entry = GetEntry(connectionName);
        return CreateTagCore(entry, address, name);
    }

    /// <summary>
    /// 创建并注册 BoundTag 到该连接对应的批调度器。
    /// </summary>
    private Tag CreateTagCore(ConnectionEntry entry, ITagAddress address, string? name)
    {
        var tag = new BoundTag(entry.Connection.Name, address, name);
        entry.Scheduler.Register(tag);
        return tag;
    }

    /// <summary>
    /// 获取内部连接条目。
    /// </summary>
    private ConnectionEntry GetEntry(string name)
    {
        lock (_gate)
        {
            if (_entries.TryGetValue(name, out var entry)) return entry;
        }
        throw new KeyNotFoundException($"未找到名为 '{name}' 的连接。");
    }

    /// <summary>
    /// 连接状态变更回调。Connected 时重置重试计数; 断线/故障时触发后台重连。
    /// </summary>
    private void OnConnectionStateChanged(ConnectionEntry entry, ConnectionStateChangedEventArgs e)
    {
        if (e.NewState == ConnectionState.Connected)
        {
            entry.Policy.Reset();
            return;
        }

        if (e.NewState == ConnectionState.Disconnected || e.NewState == ConnectionState.Faulted)
        {
            // 仅当不是用户主动 Disconnect 触发的我们才尝试重连。
            // 简化策略: 若 _disposed 或 entry 已移除, 不重连; 否则一律尝试。
            // 实际驱动可在 DisconnectAsync 内将状态切到 Disconnected 后, 我们也会进入这里 —
            // 为避免在 Dispose 路径下死循环, 通过 entry.ManualStop 标志拦截。
            if (entry.ManualStop || _disposed) return;
            _ = ReconnectLoopAsync(entry);
        }
    }

    /// <summary>
    /// 单连接重连循环。通过 ReconnectGate 保证每个连接同一时刻只有一个重连任务。
    /// </summary>
    private async Task ReconnectLoopAsync(ConnectionEntry entry)
    {
        if (!await entry.ReconnectGate.WaitAsync(0).ConfigureAwait(false)) return; // 已在重连中
        try
        {
            while (!_disposed && !entry.ManualStop)
            {
                // 退避策略返回 null 表示已达上限, 停止重连。
                var delay = entry.Policy.NextDelay();
                if (delay is null)
                {
                    _logger.LogWarning("连接 {Name} 重试次数已用尽, 放弃重连。", entry.Connection.Name);
                    return;
                }
                try
                {
                    // Task.Delay 使用可取消等待, 便于 Dispose/ManualStop 快速退出。
                    await Task.Delay(delay.Value).ConfigureAwait(false);
                    _logger.LogInformation("重连 {Name} (第 {Attempt} 次, 延时 {Delay})",
                        entry.Connection.Name, entry.Policy.AttemptCount, delay);
                    // ConnectAsync 成功后再次检查状态, 防御某些驱动“未异常但未进入 Connected”的情况。
                    await entry.Connection.ConnectAsync().ConfigureAwait(false);
                    if (entry.Connection.State == ConnectionState.Connected)
                    {
                        entry.Policy.Reset();
                        return;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "重连尝试失败 {Name}", entry.Connection.Name);
                }
            }
        }
        finally
        {
            entry.ReconnectGate.Release();
        }
    }

    /// <summary>
    /// 释放全部连接及其调度器。该方法幂等。
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        ConnectionEntry[] entries;
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            entries = _entries.Values.ToArray();
            _entries.Clear();
        }

        foreach (var e in entries)
        {
            // 先标记 ManualStop 再释放资源, 防止 Dispose 过程中触发新的重连循环。
            e.ManualStop = true;
            try { await e.Scheduler.DisposeAsync().ConfigureAwait(false); } catch { }
            try { await e.Connection.DisposeAsync().ConfigureAwait(false); } catch { }
            e.ReconnectGate.Dispose();
        }
    }

    /// <summary>
    /// 克隆重连策略。每个连接持有独立策略实例, 避免尝试次数相互污染。
    /// </summary>
    private static ReconnectPolicy ClonePolicy(ReconnectPolicy src) => new()
    {
        InitialDelay = src.InitialDelay,
        MaxDelay = src.MaxDelay,
        Multiplier = src.Multiplier,
        MaxAttempts = src.MaxAttempts,
    };

    private sealed class ConnectionEntry
    {
        /// <summary>连接实例。</summary>
        public IConnection Connection { get; }
        /// <summary>与该连接绑定的轮询调度器。</summary>
        public BatchScheduler Scheduler { get; }
        /// <summary>连接独占重连策略副本。</summary>
        public ReconnectPolicy Policy { get; }
        /// <summary>重连互斥门。保证单连接重连循环不重入。</summary>
        public SemaphoreSlim ReconnectGate { get; } = new(1, 1);
        /// <summary>用户主动停止标记。置 true 后重连循环应退出。</summary>
        public bool ManualStop { get; set; }

        public ConnectionEntry(IConnection conn, BatchScheduler sched, ReconnectPolicy policy)
        {
            Connection = conn;
            Scheduler = sched;
            Policy = policy;
        }
    }
}
