using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace XZCommunication;

/// <summary>
/// 协议无关的连接抽象。一个 IConnection 实例代表一个具体 PLC/设备的会话。
/// 实现必须线程安全, 至少 ReadBatchAsync / WriteAsync 可由调度器从单一后台线程串行调用。
/// </summary>
public interface IConnection : IAsyncDisposable
{
    /// <summary>用户指定的连接名 (在 ConnectionManager 中唯一)。</summary>
    string Name { get; }

    /// <summary>所属协议方案 (与 IConnectionDriver.Scheme 对应)。</summary>
    string Scheme { get; }

    /// <summary>当前状态。</summary>
    ConnectionState State { get; }

    /// <summary>诊断指标。</summary>
    IConnectionDiagnostics Diagnostics { get; }

    /// <summary>连接状态变更事件。可能在后台线程触发, 订阅者自行处理派发。</summary>
    event EventHandler<ConnectionStateChangedEventArgs>? StateChanged;

    /// <summary>
    /// 建立到设备的连接并进入 <see cref="ConnectionState.Connected"/>。
    /// 实现应保证幂等: 重复调用在已连接状态下应快速返回。
    /// </summary>
    /// <param name="cancellationToken">用于取消连接过程的令牌。</param>
    Task ConnectAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 主动断开连接并释放本次会话关联的网络/串口等运行时资源。
    /// 该方法用于“有意停机”场景, 不应被当成故障。
    /// </summary>
    /// <param name="cancellationToken">用于取消断开过程的令牌。</param>
    Task DisconnectAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 批量读取。实现应尽可能合并为协议级单次请求 (如 Modbus 一次读多个寄存器)。
    /// 返回的结果数组顺序与入参一致。单点失败不应抛异常, 而是用 TagReadResult.Fail 表达。
    /// 全局错误 (网络不通、协议握手失败) 仍以抛异常方式上报。
    /// </summary>
    Task<IReadOnlyList<TagReadResult>> ReadBatchAsync(
        IReadOnlyList<ITagAddress> addresses,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// 写单点。值的运行时类型必须与 <paramref name="address"/> 对应的数据类型兼容。
    /// 实现可按协议限制只支持部分区域/功能码写入。
    /// </summary>
    /// <param name="address">目标点位地址。</param>
    /// <param name="value">待写入值。</param>
    /// <param name="cancellationToken">用于取消写入过程的令牌。</param>
    Task WriteAsync(
        ITagAddress address,
        object value,
        CancellationToken cancellationToken = default);
}
