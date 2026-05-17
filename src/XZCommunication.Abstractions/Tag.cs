using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Threading;

namespace XZCommunication;

/// <summary>
/// 通讯标签 (Tag) 抽象基类。是 UI 控件、业务代码与通讯运行时之间的桥梁。
///
/// 设计要点:
/// 1. 实现 <see cref="INotifyPropertyChanged"/>, 与 WinForms/WPF/MAUI 等标准数据绑定无缝集成。
/// 2. 同时暴露 <see cref="ValueChanged"/> 事件供非绑定场景使用。
/// 3. 在第一次被订阅 (PropertyChanged 或 ValueChanged) 时, 自动捕获当前
///    <see cref="SynchronizationContext"/>; 后续在后台线程调用 <see cref="SetValueInternal"/>
///    更新值时, 通知会被 Post 到捕获的上下文 — 通常即 UI 线程。
///    这让 Core 无需引用任何具体 UI 框架程序集即可正确派发。
/// 4. 内置 CoV (Change-of-Value): 仅当新值与旧值不同时才触发事件, 可叠加 Deadband (数值类)。
/// 5. 节流: 可设最小派发间隔 (默认 33ms ≈ 30Hz), 避免高频值刷爆 UI。
/// </summary>
public abstract class Tag : INotifyPropertyChanged
{
    private readonly object _gate = new();
    private SynchronizationContext? _syncContext;
    private PropertyChangedEventHandler? _propertyChanged;
    private EventHandler<ValueChangedEventArgs>? _valueChanged;

    private object? _value;
    private TagQuality _quality = TagQuality.Unknown;
    private DateTime _timestamp;
    private DateTime _lastDispatchUtc;

    /// <summary>Tag 名称 (用户可读的别名), 可为 null 表示匿名 Tag。</summary>
    public string? Name { get; }

    /// <summary>Tag 地址 (协议无关抽象)。</summary>
    public ITagAddress Address { get; }

    /// <summary>所属连接的名称。</summary>
    public string ConnectionName { get; }

    /// <summary>建议的扫描周期; BatchScheduler 据此分组合批。</summary>
    public TimeSpan ScanRate { get; set; } = TimeSpan.FromMilliseconds(200);

    /// <summary>UI 派发最小间隔 (节流)。默认 33ms (~30Hz)。</summary>
    public TimeSpan MinDispatchInterval { get; set; } = TimeSpan.FromMilliseconds(33);

    /// <summary>数值类型的死区, 变化小于此值不触发事件; 非数值类型忽略。</summary>
    public double Deadband { get; set; }

    /// <summary>当前值。后台读取后由运行时通过 <see cref="SetValueInternal"/> 写入。</summary>
    public object? Value
    {
        get { lock (_gate) return _value; }
    }

    /// <summary>当前质量。</summary>
    public TagQuality Quality
    {
        get { lock (_gate) return _quality; }
    }

    /// <summary>最后一次值更新的时间戳。</summary>
    public DateTime Timestamp
    {
        get { lock (_gate) return _timestamp; }
    }

    protected Tag(string connectionName, ITagAddress address, string? name = null)
    {
        ConnectionName = connectionName ?? throw new ArgumentNullException(nameof(connectionName));
        Address = address ?? throw new ArgumentNullException(nameof(address));
        Name = name;
    }

    /// <summary>INotifyPropertyChanged 实现; 首次订阅时捕获当前 SynchronizationContext。</summary>
    public event PropertyChangedEventHandler? PropertyChanged
    {
        add { CaptureContextIfNeeded(); _propertyChanged += value; }
        remove { _propertyChanged -= value; }
    }

    /// <summary>值变化事件; 首次订阅时捕获当前 SynchronizationContext。</summary>
    public event EventHandler<ValueChangedEventArgs>? ValueChanged
    {
        add { CaptureContextIfNeeded(); _valueChanged += value; }
        remove { _valueChanged -= value; }
    }

    private void CaptureContextIfNeeded()
    {
        if (_syncContext is null)
        {
            // 仅在首次订阅时捕获。若调用方位于后台线程而首次订阅也发生在后台,
            // 则 SyncContext 可能为 null, 此时事件直接在触发线程上同步触发。
            _syncContext = SynchronizationContext.Current;
        }
    }

    /// <summary>
    /// 由运行时 (BatchScheduler) 调用, 写入最新读取到的值。
    /// 内部完成 CoV 比对、节流, 然后通过 SynchronizationContext 派发事件。
    /// </summary>
    /// <param name="newValue">新值; null 表示读取失败。</param>
    /// <param name="quality">值质量。</param>
    /// <param name="timestamp">读取时间戳。</param>
    public void SetValueInternal(object? newValue, TagQuality quality, DateTime timestamp)
    {
        object? oldValue;
        bool changed;
        bool throttled;

        lock (_gate)
        {
            oldValue = _value;
            changed = !ValuesAreEquivalent(oldValue, newValue) || _quality != quality;

            if (!changed) return;

            // 节流: 距离上次派发不够 MinDispatchInterval 时, 更新数据但不通知
            // (下一次有变化时, 节流时间一般已过, 自然合并)。
            var now = DateTime.UtcNow;
            throttled = MinDispatchInterval > TimeSpan.Zero
                        && (now - _lastDispatchUtc) < MinDispatchInterval;

            _value = newValue;
            _quality = quality;
            _timestamp = timestamp;

            if (!throttled)
            {
                _lastDispatchUtc = now;
            }
        }

        if (throttled) return;

        DispatchChange(oldValue, newValue, quality, timestamp);
    }

    private void DispatchChange(object? oldValue, object? newValue, TagQuality quality, DateTime timestamp)
    {
        var ctx = _syncContext;
        if (ctx is not null && ctx != SynchronizationContext.Current)
        {
            ctx.Post(_ => RaiseEvents(oldValue, newValue, quality, timestamp), null);
        }
        else
        {
            RaiseEvents(oldValue, newValue, quality, timestamp);
        }
    }

    private void RaiseEvents(object? oldValue, object? newValue, TagQuality quality, DateTime timestamp)
    {
        _valueChanged?.Invoke(this, new ValueChangedEventArgs(oldValue, newValue, quality, timestamp));
        var pc = _propertyChanged;
        if (pc is not null)
        {
            pc(this, new PropertyChangedEventArgs(nameof(Value)));
            pc(this, new PropertyChangedEventArgs(nameof(Quality)));
            pc(this, new PropertyChangedEventArgs(nameof(Timestamp)));
        }
    }

    private bool ValuesAreEquivalent(object? a, object? b)
    {
        if (ReferenceEquals(a, b)) return true;
        if (a is null || b is null) return false;

        // 数值类型: 应用 Deadband
        if (Deadband > 0 && IsNumeric(a) && IsNumeric(b))
        {
            double da = Convert.ToDouble(a);
            double db = Convert.ToDouble(b);
            return Math.Abs(da - db) < Deadband;
        }

        // 数组按元素比较
        if (a is Array arrA && b is Array arrB)
        {
            if (arrA.Length != arrB.Length) return false;
            for (int i = 0; i < arrA.Length; i++)
            {
                if (!Equals(arrA.GetValue(i), arrB.GetValue(i))) return false;
            }
            return true;
        }

        return a.Equals(b);
    }

    private static bool IsNumeric(object o) =>
        o is sbyte or byte or short or ushort or int or uint or long or ulong or float or double or decimal;
}
