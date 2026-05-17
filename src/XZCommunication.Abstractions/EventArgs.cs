using System;

namespace XZCommunication;

/// <summary>连接状态变更事件参数。</summary>
public sealed class ConnectionStateChangedEventArgs : EventArgs
{
    /// <summary>状态切换前的旧状态。</summary>
    public ConnectionState OldState { get; }
    /// <summary>状态切换后的新状态。</summary>
    public ConnectionState NewState { get; }
    /// <summary>若由异常导致状态变化, 此处为异常对象; 否则为 null。</summary>
    public Exception? Error { get; }
    /// <summary>状态切换事件发生时间 (UTC)。</summary>
    public DateTime Timestamp { get; }

    /// <summary>
    /// 初始化状态变更事件参数。
    /// </summary>
    /// <param name="oldState">切换前状态。</param>
    /// <param name="newState">切换后状态。</param>
    /// <param name="error">若状态因异常变化, 传入该异常。</param>
    public ConnectionStateChangedEventArgs(ConnectionState oldState, ConnectionState newState, Exception? error = null)
    {
        OldState = oldState;
        NewState = newState;
        Error = error;
        Timestamp = DateTime.UtcNow;
    }
}

/// <summary>Tag 值变化事件参数。</summary>
public sealed class ValueChangedEventArgs : EventArgs
{
    /// <summary>变化前的值。</summary>
    public object? OldValue { get; }
    /// <summary>变化后的值。</summary>
    public object? NewValue { get; }
    /// <summary>新值质量。</summary>
    public TagQuality Quality { get; }
    /// <summary>读取时间戳 (UTC)。</summary>
    public DateTime Timestamp { get; }

    /// <summary>
    /// 初始化值变化事件参数。
    /// </summary>
    /// <param name="oldValue">旧值。</param>
    /// <param name="newValue">新值。</param>
    /// <param name="quality">新值质量。</param>
    /// <param name="timestamp">新值时间戳。</param>
    public ValueChangedEventArgs(object? oldValue, object? newValue, TagQuality quality, DateTime timestamp)
    {
        OldValue = oldValue;
        NewValue = newValue;
        Quality = quality;
        Timestamp = timestamp;
    }
}
