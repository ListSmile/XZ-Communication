using System;

namespace XZCommunication;

/// <summary>单个连接的诊断指标。由各驱动实现负责维护。</summary>
public interface IConnectionDiagnostics
{
    /// <summary>最近一次成功操作的往返延时。</summary>
    TimeSpan? LastLatency { get; }

    /// <summary>累计成功操作次数。</summary>
    long SuccessCount { get; }

    /// <summary>累计失败操作次数。</summary>
    long ErrorCount { get; }

    /// <summary>累计收发字节数 (粗略, 可由驱动按能力填写)。</summary>
    long TotalBytes { get; }

    /// <summary>最近一次错误对象, 若从未出错则为 null。</summary>
    Exception? LastError { get; }

    /// <summary>最近一次错误时间戳。</summary>
    DateTime? LastErrorAt { get; }
}
