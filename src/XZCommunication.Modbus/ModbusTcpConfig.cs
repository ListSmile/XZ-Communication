namespace XZCommunication.Modbus;

/// <summary>Modbus TCP 连接配置。</summary>
public sealed class ModbusTcpConfig : ModbusConfigBase
{
    public override string Scheme => "modbus-tcp";

    /// <summary>目标主机 (IP 或主机名)。</summary>
    public string Host { get; set; } = "127.0.0.1";

    /// <summary>TCP 端口。Modbus 标准为 502。</summary>
    public int Port { get; set; } = 502;
}
