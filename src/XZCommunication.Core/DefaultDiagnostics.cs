using System;
using System.Threading;

namespace XZCommunication;

/// <summary>
/// 默认 IConnectionDiagnostics 实现。线程安全, 可供任意 IConnection 实现复用。
/// </summary>
public sealed class DefaultDiagnostics : IConnectionDiagnostics
{
    private long _success;
    private long _error;
    private long _bytes;
    private long _lastLatencyTicks;
    private Exception? _lastError;
    private DateTime? _lastErrorAt;
    private readonly object _gate = new();

    /// <summary>
    /// 最近一次成功调用耗时。内部以 ticks 存储, 通过 Interlocked 保证并发读写安全。
    /// </summary>
    public TimeSpan? LastLatency
    {
        get
        {
            var t = Interlocked.Read(ref _lastLatencyTicks);
            return t == 0 ? null : TimeSpan.FromTicks(t);
        }
    }

    /// <summary>累计成功次数。</summary>
    public long SuccessCount => Interlocked.Read(ref _success);
    /// <summary>累计失败次数。</summary>
    public long ErrorCount => Interlocked.Read(ref _error);
    /// <summary>累计字节量 (近似值, 由调用方传入统计)。</summary>
    public long TotalBytes => Interlocked.Read(ref _bytes);

    /// <summary>最近一次异常对象快照。</summary>
    public Exception? LastError { get { lock (_gate) return _lastError; } }
    /// <summary>最近一次异常时间快照 (UTC)。</summary>
    public DateTime? LastErrorAt { get { lock (_gate) return _lastErrorAt; } }

    /// <summary>
    /// 记录一次成功调用。
    /// </summary>
    /// <param name="latency">本次耗时。</param>
    /// <param name="bytes">本次处理字节数。</param>
    public void RecordSuccess(TimeSpan latency, long bytes = 0)
    {
        Interlocked.Increment(ref _success);
        Interlocked.Exchange(ref _lastLatencyTicks, latency.Ticks);
        if (bytes > 0) Interlocked.Add(ref _bytes, bytes);
    }

    /// <summary>
    /// 记录一次失败调用并更新时间与异常快照。
    /// </summary>
    /// <param name="ex">失败异常。</param>
    public void RecordError(Exception ex)
    {
        Interlocked.Increment(ref _error);
        lock (_gate)
        {
            _lastError = ex;
            _lastErrorAt = DateTime.UtcNow;
        }
    }
}
