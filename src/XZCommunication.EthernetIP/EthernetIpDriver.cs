using System;
using Microsoft.Extensions.Logging;

namespace XZCommunication.EthernetIP;

/// <summary>EtherNet/IP 驱动 (scheme="eip", 一期面向 AB ControlLogix/CompactLogix)。</summary>
public sealed class EthernetIpDriver : IConnectionDriver
{
    public string Scheme => "eip";
    public Type ConfigType => typeof(EthernetIpConfig);
    public IAddressParser AddressParser { get; }

    public EthernetIpDriver()
    {
        AddressParser = new EthernetIpAddressParser(Scheme);
    }

    public ConnectionConfigBase CreateDefaultConfig() => new EthernetIpConfig();

    public IConnection CreateConnection(string name, ConnectionConfigBase config, ILoggerFactory? loggerFactory = null)
    {
        if (config is not EthernetIpConfig eip)
            throw new ArgumentException($"期待 EthernetIpConfig, 实际 {config?.GetType().Name}。", nameof(config));
        return new EthernetIpConnection(name, eip, loggerFactory);
    }
}
