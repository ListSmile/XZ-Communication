using System;
using Microsoft.Extensions.Logging;

namespace XZCommunication;

/// <summary>
/// 协议驱动 (策略模式的策略接口)。每个协议提供一个实现, 描述该协议的方案名、
/// 配置类型、地址解析器以及连接创建工厂。新增协议无需修改 Core 或 UI。
/// </summary>
public interface IConnectionDriver
{
    /// <summary>协议方案名, 全局唯一, 如 "modbus-tcp" / "modbus-rtu" / "eip" / "s7" / "opcua"。</summary>
    string Scheme { get; }

    /// <summary>该驱动需要的连接配置类型 (派生自 ConnectionConfigBase)。</summary>
    Type ConfigType { get; }

    /// <summary>地址解析策略。每协议一个。</summary>
    IAddressParser AddressParser { get; }

    /// <summary>创建一个默认配置实例 (类型为 ConfigType)。供 UI/反序列化使用。</summary>
    ConnectionConfigBase CreateDefaultConfig();

    /// <summary>根据配置构造一个连接实例。不进行实际网络 IO; 连接由 ConnectAsync 触发。</summary>
    IConnection CreateConnection(string name, ConnectionConfigBase config, ILoggerFactory? loggerFactory = null);
}
