using System;

namespace XZCommunication;

/// <summary>批量读取的单条结果。Success 与 Error 互斥。</summary>
public sealed class TagReadResult
{
    /// <summary>本条结果对应的地址。</summary>
    public ITagAddress Address { get; }
    /// <summary>是否读取成功。</summary>
    public bool Success { get; }
    /// <summary>读取到的值。失败时通常为 null。</summary>
    public object? Value { get; }
    /// <summary>该点本次读取质量。</summary>
    public TagQuality Quality { get; }
    /// <summary>该结果产生时间戳 (UTC)。</summary>
    public DateTime Timestamp { get; }
    /// <summary>失败异常。成功时为 null。</summary>
    public Exception? Error { get; }

    private TagReadResult(ITagAddress address, bool success, object? value, TagQuality quality, DateTime timestamp, Exception? error)
    {
        Address = address;
        Success = success;
        Value = value;
        Quality = quality;
        Timestamp = timestamp;
        Error = error;
    }

    /// <summary>
    /// 创建成功结果, 默认质量为 <see cref="TagQuality.Good"/>。
    /// </summary>
    public static TagReadResult Ok(ITagAddress address, object? value, DateTime timestamp)
        => new(address, true, value, TagQuality.Good, timestamp, null);

    /// <summary>
    /// 创建失败结果, 默认质量为 <see cref="TagQuality.Bad"/>。
    /// </summary>
    public static TagReadResult Fail(ITagAddress address, Exception error, DateTime timestamp)
        => new(address, false, null, TagQuality.Bad, timestamp, error);
}
