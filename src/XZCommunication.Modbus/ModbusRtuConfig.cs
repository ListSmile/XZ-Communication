using System.IO.Ports;

namespace XZCommunication.Modbus;

/// <summary>Modbus RTU 串口连接配置。</summary>
public sealed class ModbusRtuConfig : ModbusConfigBase
{
    public override string Scheme => "modbus-rtu";

    /// <summary>串口名, 如 "COM1" 或 "/dev/ttyUSB0"。</summary>
    public string PortName { get; set; } = "COM1";

    /// <summary>波特率, 常见 9600/19200/115200。</summary>
    public int BaudRate { get; set; } = 9600;

    /// <summary>校验。</summary>
    public Parity Parity { get; set; } = Parity.None;

    /// <summary>数据位 (常见 8)。</summary>
    public int DataBits { get; set; } = 8;

    /// <summary>停止位。</summary>
    public StopBits StopBits { get; set; } = StopBits.One;

    /// <summary>串口读超时 (ms)。默认 1000。</summary>
    public int ReadTimeoutMs { get; set; } = 1000;

    /// <summary>串口写超时 (ms)。默认 1000。</summary>
    public int WriteTimeoutMs { get; set; } = 1000;
}
