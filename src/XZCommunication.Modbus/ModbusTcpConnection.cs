using System;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using NModbus;

namespace XZCommunication.Modbus;

/// <summary>
/// Modbus TCP 连接。仅负责打开/关闭 TcpClient 并把它交给 NModbus 的 IModbusMaster;
/// 协议层 (状态机/串行化 IO/批读/编解码) 全部由 <see cref="ModbusConnectionBase"/> 提供。
/// </summary>
internal sealed class ModbusTcpConnection : ModbusConnectionBase
{
    private readonly ModbusTcpConfig _cfg;
    private TcpClient? _tcp;

    /// <summary>协议方案名。</summary>
    public override string Scheme => "modbus-tcp";

    /// <summary>
    /// 初始化 Modbus TCP 连接。
    /// </summary>
    public ModbusTcpConnection(string name, ModbusTcpConfig config, ILoggerFactory? loggerFactory)
        : base(name, config, loggerFactory)
    {
        _cfg = config;
    }

    /// <summary>
    /// 打开 TCP 传输并构建 NModbus 主站。
    /// </summary>
    protected override async Task<IModbusMaster> OpenMasterAsync(CancellationToken cancellationToken)
    {
        var tcp = new TcpClient();
        try
        {
            // TcpClient.ConnectAsync 在 netstandard2.0 没有 CancellationToken 重载:
            // 通过取消回调关闭 socket, 促使等待任务尽快返回。
            var connectTask = tcp.ConnectAsync(_cfg.Host, _cfg.Port);
            using var reg = cancellationToken.Register(() => { try { tcp.Close(); } catch { } });
            await connectTask.ConfigureAwait(false);
        }
        catch
        {
            try { tcp.Dispose(); } catch { }
            throw;
        }
        if (_cfg.TimeoutMilliseconds > 0)
        {
            tcp.ReceiveTimeout = _cfg.TimeoutMilliseconds;
            tcp.SendTimeout = _cfg.TimeoutMilliseconds;
        }
        _tcp = tcp;
        var factory = new ModbusFactory();
        return factory.CreateMaster(tcp);
    }

    /// <summary>
    /// 释放 TCP 传输资源。
    /// </summary>
    protected override void DisposeTransport()
    {
        try { _tcp?.Dispose(); } catch { }
        _tcp = null;
    }
}
