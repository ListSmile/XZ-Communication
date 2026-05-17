using System;
using System.Windows;
using Autofac;
using XZCommunication;
using XZCommunication.Extensions.Autofac;
using XZCommunication.Modbus;

namespace Sample.Wpf;

public partial class MainWindow : Window
{
    private const string ConfigJson = """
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

    private readonly IContainer _container;
    private readonly IConnectionManager _manager;

    public MainWindow()
    {
        var b = new ContainerBuilder();
        b.RegisterModule<XZCommunicationModule>();
        b.RegisterType<ModbusTcpDriver>().As<IConnectionDriver>().SingleInstance();
        b.RegisterType<ModbusRtuDriver>().As<IConnectionDriver>().SingleInstance();
        _container = b.Build();
        _manager = _container.Resolve<IConnectionManager>();

        var file = _container.Resolve<ConnectionConfigSerializer>().Deserialize(ConfigJson);
        foreach (var d in file.Connections)
            _manager.AddConnection(d.Name, d.Config);

        InitializeComponent();

        SpeedBox.Manager = _manager;       SpeedBox.TagPath = "PLC1.40001:int16";
        SetpointBox.Manager = _manager;    SetpointBox.TagPath = "PLC1.40002:int16";
        RunningLamp.Manager = _manager;    RunningLamp.TagPath = "PLC1.00001:bool";
        ConnPanel.Connection = _manager.GetConnection("PLC1");

        foreach (var t in new[]
        {
            SpeedBox.BoundTag,
            SetpointBox.BoundTag,
            _manager.CreateTag("PLC1.40003:float32", "Flow"),
            _manager.CreateTag("PLC1.00001:bool",    "Running"),
        })
        {
            if (t is null) continue;
            t.ScanRate = TimeSpan.FromMilliseconds(500);
            Grid1.Add(t);
        }

        Closed += async (_, _) => await _container.DisposeAsync();
    }
}
