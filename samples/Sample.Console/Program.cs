using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Autofac;
using Microsoft.Extensions.Logging;
using XZCommunication;
using XZCommunication.Extensions.Autofac;
using XZCommunication.Modbus;

// XZCommunication 控制台演示:
//   1) 用 Autofac 组装 IConnectionManager 与驱动;
//   2) 从内联 JSON 加载一条 Modbus TCP 配置;
//   3) 创建 4 个 Tag, 启动调度器周期扫描;
//   4) 每秒打印一次最新值; Ctrl+C 退出。
//
// 期望: 本机有 Modbus TCP slave 在 127.0.0.1:502。无 slave 时连接会反复重试 — 同样可观察日志。

var builder = new ContainerBuilder();
builder.RegisterModule<XZCommunicationModule>();
builder.RegisterType<ModbusTcpDriver>().As<IConnectionDriver>().SingleInstance();
builder.RegisterType<ModbusRtuDriver>().As<IConnectionDriver>().SingleInstance();
builder.Register(_ => Microsoft.Extensions.Logging.LoggerFactory.Create(b =>
        b.AddSimpleConsole(o => o.SingleLine = true).SetMinimumLevel(LogLevel.Information)))
       .As<ILoggerFactory>().SingleInstance();

await using var scope = builder.Build();
var manager = scope.Resolve<IConnectionManager>();
var serializer = scope.Resolve<ConnectionConfigSerializer>();

const string configJson = """
{
  "Connections": [
    {
      "Name": "PLC1",
      "Config": {
        "Scheme": "modbus-tcp",
        "Host": "127.0.0.1",
        "Port": 502,
        "UnitId": 1,
        "ByteOrder": "ABCD"
      }
    }
  ]
}
""";

var file = serializer.Deserialize(configJson);
foreach (var d in file.Connections)
    manager.AddConnection(d.Name, d.Config);

var tags = new[]
{
    manager.CreateTag("PLC1.40001:int16",   "Speed"),
    manager.CreateTag("PLC1.40002:int16",   "Pressure"),
    manager.CreateTag("PLC1.40003:float32", "Flow"),
    manager.CreateTag("PLC1.00001:bool",    "Running"),
};
foreach (var t in tags) t.ScanRate = TimeSpan.FromMilliseconds(500);

foreach (var c in manager.Connections)
    _ = c.ConnectAsync();

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };

Console.WriteLine("Scanning... Ctrl+C to quit");
while (!cts.IsCancellationRequested)
{
    foreach (var c in manager.Connections)
        Console.WriteLine($"[{c.Name}] {c.State}  ok={c.Diagnostics.SuccessCount} err={c.Diagnostics.ErrorCount}");
    foreach (var t in tags)
        Console.WriteLine($"  {t.Name,-10} {t.Address.Raw,-14} = {t.Value,-12} [{t.Quality}] {t.Timestamp:HH:mm:ss.fff}");
    Console.WriteLine(new string('-', 60));
    try { await Task.Delay(1000, cts.Token); } catch (OperationCanceledException) { }
}

foreach (var c in manager.Connections)
    try { await c.DisconnectAsync(); } catch { }
Console.WriteLine("bye.");
