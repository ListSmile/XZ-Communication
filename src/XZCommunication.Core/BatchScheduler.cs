using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace XZCommunication;

/// <summary>
/// 单连接批量轮询调度器。按 Tag.ScanRate 分组, 每组一个 Timer; 每次 tick 取该组全部 Tag 的地址,
/// 调用 <see cref="IConnection.ReadBatchAsync"/> 拿到批量结果, 顺序回写到对应 Tag。
///
/// 线程模型:
/// - <see cref="_readGate"/> 串行化所有读请求 (符合 IConnection 注释: 调度器从单一后台线程串行调用)。
/// - Tag.SetValueInternal 自身线程安全并通过 SynchronizationContext 派发到 UI 线程。
///
/// 生命周期:
/// - 订阅 IConnection.StateChanged: Connected → Start; 其它 → Stop。
/// - Register/Unregister 之后, 若处于运行中会立即重建 Timer 分组。
///
/// 注: 修改已注册 Tag 的 ScanRate 后, 需重新 Register/Unregister 才能落入新的分组桶。
/// </summary>
public sealed class BatchScheduler : IAsyncDisposable
{
    private readonly IConnection _connection;
    private readonly ILogger _logger;
    private readonly SemaphoreSlim _readGate = new(1, 1);
    private readonly object _gate = new();
    private readonly HashSet<Tag> _tags = new();
    private readonly Dictionary<TimeSpan, Timer> _timers = new();
    private CancellationTokenSource? _cts;
    private bool _running;
    private bool _disposed;

    public BatchScheduler(IConnection connection, ILoggerFactory? loggerFactory = null)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _logger = (loggerFactory ?? NullLoggerFactory.Instance)
            .CreateLogger($"XZCommunication.BatchScheduler[{connection.Name}]");
        _connection.StateChanged += OnConnectionStateChanged;
    }

    /// <summary>当前已注册的 Tag 数量。</summary>
    /// <summary>当前已注册 Tag 数量。</summary>
    public int TagCount { get { lock (_gate) return _tags.Count; } }

    /// <summary>是否处于运行中 (Connected 时为 true)。</summary>
    public bool IsRunning { get { lock (_gate) return _running; } }

    /// <summary>
    /// 注册 Tag 到调度器。若调度器正在运行会立即重建分组定时器。
    /// </summary>
    public void Register(Tag tag)
    {
        if (tag is null) throw new ArgumentNullException(nameof(tag));
        bool changed;
        lock (_gate)
        {
            changed = _tags.Add(tag);
        }
        if (changed) RebuildTimersIfRunning();
    }

    /// <summary>
    /// 注销 Tag。返回值表示是否成功移除。
    /// </summary>
    public bool Unregister(Tag tag)
    {
        if (tag is null) return false;
        bool changed;
        lock (_gate) changed = _tags.Remove(tag);
        if (changed) RebuildTimersIfRunning();
        return changed;
    }

    /// <summary>
    /// 启动轮询。通常由连接状态变为 Connected 时触发。
    /// </summary>
    public void Start()
    {
        lock (_gate)
        {
            if (_disposed || _running) return;
            _running = true;
            _cts = new CancellationTokenSource();
            RebuildTimersLocked();
            _logger.LogDebug("调度器已启动, Tag 数 {Count}", _tags.Count);
        }
    }

    /// <summary>
    /// 停止轮询并释放所有 Timer。
    /// </summary>
    public void Stop()
    {
        CancellationTokenSource? toCancel;
        Timer[] toDispose;
        lock (_gate)
        {
            if (!_running) return;
            _running = false;
            toCancel = _cts;
            _cts = null;
            toDispose = _timers.Values.ToArray();
            _timers.Clear();
        }
        try { toCancel?.Cancel(); } catch { }
        foreach (var t in toDispose) t.Dispose();
        toCancel?.Dispose();
        _logger.LogDebug("调度器已停止");
    }

    /// <summary>
    /// 连接状态事件处理: Connected 启动调度, 其它状态停止调度。
    /// </summary>
    private void OnConnectionStateChanged(object? sender, ConnectionStateChangedEventArgs e)
    {
        if (e.NewState == ConnectionState.Connected) Start();
        else Stop();
    }

    /// <summary>
    /// 若当前正在运行, 按最新 Tag 集合重建全部分组定时器。
    /// </summary>
    private void RebuildTimersIfRunning()
    {
        lock (_gate)
        {
            if (!_running) return;
            foreach (var t in _timers.Values) t.Dispose();
            _timers.Clear();
            RebuildTimersLocked();
        }
    }

    /// <summary>
    /// 在锁内按 ScanRate 分组创建定时器。每个分组一个周期性 Timer。
    /// </summary>
    private void RebuildTimersLocked()
    {
        foreach (var grp in _tags.GroupBy(t => t.ScanRate))
        {
            var rate = grp.Key;
            if (rate <= TimeSpan.Zero) rate = TimeSpan.FromMilliseconds(200);
            var capturedRate = rate;
            _timers[capturedRate] = new Timer(
                _ => _ = PollGroupAsync(capturedRate),
                null, capturedRate, capturedRate);
        }
    }

    /// <summary>
    /// 执行单个 ScanRate 分组的一次轮询。
    /// </summary>
    /// <remarks>
    /// 该方法可能被多个 Timer 并发触发, 但通过 <see cref="_readGate"/> 保证同一时刻仅一个读批次执行。
    /// </remarks>
    private async Task PollGroupAsync(TimeSpan scanRate)
    {
        CancellationToken ct;
        Tag[] tags;
        lock (_gate)
        {
            if (!_running || _cts is null) return;
            ct = _cts.Token;
            tags = _tags.Where(t => t.ScanRate == scanRate).ToArray();
        }
        if (tags.Length == 0) return;
        if (_connection.State != ConnectionState.Connected) return;

        // 上一次还没结束就直接跳过, 而不是排队 — 防止慢连接堆积与延迟放大。
        if (!await _readGate.WaitAsync(0, ct).ConfigureAwait(false)) return;
        try
        {
            var addresses = tags.Select(t => t.Address).ToList();
            IReadOnlyList<TagReadResult> results;
            try
            {
                results = await _connection.ReadBatchAsync(addresses, ct).ConfigureAwait(false);
                
            }
            catch (OperationCanceledException) { return; }
            catch (Exception ex)
            {
                // 批读整体失败时, 将本组全部 Tag 置 Bad, 保持 UI 感知一致。
                _logger.LogWarning(ex, "批读失败 ({Count} 点)", tags.Length);
                var now = DateTime.UtcNow;
                foreach (var t in tags) t.SetValueInternal(null, TagQuality.Bad, now);
                return;
            }

            // 防御性处理: 若驱动返回数量异常, 仅按最小长度回写, 避免越界。
            var count = Math.Min(tags.Length, results.Count);
            for (int i = 0; i < count; i++)
            {
                var r = results[i];
                tags[i].SetValueInternal(r.Success ? r.Value : null, r.Quality, r.Timestamp);
            }
        }
        finally
        {
            try { _readGate.Release(); } catch (ObjectDisposedException) { }
        }
    }

    /// <summary>
    /// 释放调度器资源并解除连接状态订阅。
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        _connection.StateChanged -= OnConnectionStateChanged;
        Stop();
        _readGate.Dispose();
        await Task.CompletedTask;
    }
}
