using System;
using Microsoft.Extensions.Logging;

namespace XZCommunication.Modbus;

/// <summary>Modbus TCP 驱动 (scheme="modbus-tcp")。</summary>
public sealed class ModbusTcpDriver : IConnectionDriver
{
    /// <summary>驱动方案名。</summary>
    public string Scheme => "modbus-tcp";
    /// <summary>该驱动支持的配置类型。</summary>
    public Type ConfigType => typeof(ModbusTcpConfig);
    /// <summary>地址解析器实例。</summary>
    public IAddressParser AddressParser { get; }

    /// <summary>初始化 TCP 驱动并构建地址解析器。</summary>
    public ModbusTcpDriver()
    {
        AddressParser = new ModbusAddressParser(Scheme);
    }

    /// <summary>创建默认 TCP 配置。</summary>
    public ConnectionConfigBase CreateDefaultConfig() => new ModbusTcpConfig();

    /// <summary>按配置创建 TCP 连接实例。</summary>
    public IConnection CreateConnection(string name, ConnectionConfigBase config, ILoggerFactory? loggerFactory = null)
    {
        if (config is not ModbusTcpConfig tcp)
            throw new ArgumentException($"期待 ModbusTcpConfig, 实际 {config?.GetType().Name}。", nameof(config));
        return new ModbusTcpConnection(name, tcp, loggerFactory);
    }
}

/// <summary>Modbus RTU 驱动 (scheme="modbus-rtu")。</summary>
public sealed class ModbusRtuDriver : IConnectionDriver
{
    /// <summary>驱动方案名。</summary>
    public string Scheme => "modbus-rtu";
    /// <summary>该驱动支持的配置类型。</summary>
    public Type ConfigType => typeof(ModbusRtuConfig);
    /// <summary>地址解析器实例。</summary>
    public IAddressParser AddressParser { get; }

    /// <summary>初始化 RTU 驱动并构建地址解析器。</summary>
    public ModbusRtuDriver()
    {
        AddressParser = new ModbusAddressParser(Scheme);
    }

    /// <summary>创建默认 RTU 配置。</summary>
    public ConnectionConfigBase CreateDefaultConfig() => new ModbusRtuConfig();

    /// <summary>按配置创建 RTU 连接实例。</summary>
    public IConnection CreateConnection(string name, ConnectionConfigBase config, ILoggerFactory? loggerFactory = null)
    {
        if (config is not ModbusRtuConfig rtu)
            throw new ArgumentException($"期待 ModbusRtuConfig, 实际 {config?.GetType().Name}。", nameof(config));
        return new ModbusRtuConnection(name, rtu, loggerFactory);
    }
}
