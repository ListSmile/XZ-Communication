using System.Collections.Generic;

namespace XZCommunication;

/// <summary>序列化时的连接条目: 名字 + 配置。</summary>
public sealed class ConnectionDescriptor
{
    /// <summary>连接名 (用于 ConnectionManager.AddConnection)。</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>连接配置 (具体类型由 IDriverRegistry 按 scheme 解析得到)。</summary>
    public ConnectionConfigBase Config { get; set; } = null!;
}

/// <summary>配置文件根对象。</summary>
public sealed class ConnectionConfigFile
{
    /// <summary>
    /// 连接定义列表。加载后通常会按顺序调用 ConnectionManager.AddConnection 注册。
    /// </summary>
    public List<ConnectionDescriptor> Connections { get; set; } = new();
}
