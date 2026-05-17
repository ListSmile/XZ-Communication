using System.Collections.Generic;
using Microsoft.Extensions.Logging;

namespace XZCommunication;

/// <summary>
/// 全局连接管理器。负责持有所有已注册驱动、所有运行中连接, 并对外提供 Tag 创建入口。
/// 控件、业务代码通常拿到一个 IConnectionManager 实例 (一般是全局单例)。
/// </summary>
public interface IConnectionManager
{
    /// <summary>驱动注册表 (策略注册中心)。</summary>
    IDriverRegistry Drivers { get; }

    /// <summary>日志工厂; 由实现接受注入或使用 NullLoggerFactory。</summary>
    ILoggerFactory LoggerFactory { get; }

    /// <summary>
    /// 注册一个连接配置。返回创建的 IConnection 实例 (尚未实际连接, 需 ConnectAsync)。
    /// </summary>
    IConnection AddConnection(string name, ConnectionConfigBase config);

    /// <summary>按名称获取连接。不存在时抛 KeyNotFoundException。</summary>
    IConnection GetConnection(string name);

    /// <summary>尝试按名称获取连接。</summary>
    bool TryGetConnection(string name, out IConnection? connection);

    /// <summary>已注册的全部连接。</summary>
    IReadOnlyCollection<IConnection> Connections { get; }

    /// <summary>
    /// 按字符串路径创建 Tag。路径格式: "{connectionName}.{rawAddress}"。
    /// 例如 "PLC1.40001" 或 "PLC1.Program:Main.Speed"。
    /// 第一个 "." 用作分隔; 因此 connectionName 不能包含 "."。
    /// </summary>
    Tag CreateTag(string path, string? name = null);

    /// <summary>按显式地址对象创建 Tag。绕过字符串解析。</summary>
    Tag CreateTag(string connectionName, ITagAddress address, string? name = null);
}
