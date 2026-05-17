using libplctag;

namespace XZCommunication.EthernetIP;

/// <summary>EtherNet/IP (CIP) 连接配置。一期主要支持 ControlLogix/CompactLogix。</summary>
public sealed class EthernetIpConfig : ConnectionConfigBase
{
    public override string Scheme => "eip";

    /// <summary>PLC IP 地址或主机名。</summary>
    public string Gateway { get; set; } = "127.0.0.1";

    /// <summary>CPU 路径; ControlLogix 通常为 "1,0" (backplane,slot)。Micro800 等无背板可空字符串。</summary>
    public string Path { get; set; } = "1,0";

    /// <summary>PLC 型号。</summary>
    public PlcType PlcType { get; set; } = PlcType.ControlLogix;

    /// <summary>libplctag 协议; 默认 ab_eip。</summary>
    public Protocol Protocol { get; set; } = Protocol.ab_eip;
}
