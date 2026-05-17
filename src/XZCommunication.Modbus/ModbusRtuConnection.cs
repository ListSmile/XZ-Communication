using System.IO.Ports;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using NModbus;
using NModbus.Serial;

namespace XZCommunication.Modbus;

/// <summary>
/// Modbus RTU 连接 (串口)。仅负责打开/关闭 SerialPort 并桥接到 NModbus 的 IModbusMaster;
/// 协议层 (状态机/串行化 IO/批读/编解码) 全部由 <see cref="ModbusConnectionBase"/> 提供。
/// </summary>
internal sealed class ModbusRtuConnection : ModbusConnectionBase
{
    private readonly ModbusRtuConfig _cfg;
    private SerialPort? _port;

    /// <summary>协议方案名。</summary>
    public override string Scheme => "modbus-rtu";

    /// <summary>
    /// 初始化 Modbus RTU 连接。
    /// </summary>
    public ModbusRtuConnection(string name, ModbusRtuConfig config, ILoggerFactory? loggerFactory)
        : base(name, config, loggerFactory)
    {
        _cfg = config;
    }

    /// <summary>
    /// 打开串口并创建 RTU 主站对象。
    /// </summary>
    protected override Task<IModbusMaster> OpenMasterAsync(CancellationToken cancellationToken)
    {
        var port = new SerialPort(_cfg.PortName, _cfg.BaudRate, _cfg.Parity, _cfg.DataBits, _cfg.StopBits)
        {
            ReadTimeout = _cfg.ReadTimeoutMs,
            WriteTimeout = _cfg.WriteTimeoutMs,
        };
        port.Open();
        _port = port;
        var factory = new ModbusFactory();
        var adapter = new SerialPortAdapter(port);
        IModbusMaster master = factory.CreateRtuMaster(adapter);
        return Task.FromResult(master);
    }

    /// <summary>
    /// 释放串口资源。
    /// </summary>
    protected override void DisposeTransport()
    {
        try { _port?.Dispose(); } catch { }
        _port = null;
    }
}
