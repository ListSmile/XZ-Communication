using System;

namespace XZCommunication;

/// <summary>
/// 指数退避重连策略。线程不安全, 单连接独占一个实例。
/// 调用 <see cref="NextDelay"/> 取下一次重试延时; 成功后调用 <see cref="Reset"/>。
/// 返回 null 表示已达 <see cref="MaxAttempts"/>, 应进入 Faulted 状态停止重连。
/// </summary>
public sealed class ReconnectPolicy
{
    private int _attempts;

    /// <summary>首次重试延时。默认 1 秒。</summary>
    public TimeSpan InitialDelay { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>最大重试延时上限。默认 60 秒。</summary>
    public TimeSpan MaxDelay { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>退避倍数。默认 2。</summary>
    public double Multiplier { get; set; } = 2.0;

    /// <summary>最大重试次数; 0 或负数表示无限重试。默认 0 (无限)。</summary>
    public int MaxAttempts { get; set; }

    /// <summary>已尝试次数 (累计, 直到 Reset)。</summary>
    /// <summary>
    /// 当前累计尝试次数。每次调用 <see cref="NextDelay"/>（且未到上限）都会递增一次。
    /// </summary>
    public int AttemptCount => _attempts;

    /// <summary>计算下一次重试延时; 超过 MaxAttempts 返回 null。</summary>
    public TimeSpan? NextDelay()
    {
        if (MaxAttempts > 0 && _attempts >= MaxAttempts) return null;

        // 公式: delay = InitialDelay * Multiplier^attempts, 并截断到 MaxDelay。
        var seconds = InitialDelay.TotalSeconds * Math.Pow(Multiplier, _attempts);
        _attempts++;
        var capped = Math.Min(seconds, MaxDelay.TotalSeconds);
        return TimeSpan.FromSeconds(capped);
    }

    /// <summary>重置计数。连接成功后调用。</summary>
    public void Reset() => _attempts = 0;
}
