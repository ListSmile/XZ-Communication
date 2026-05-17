using System;
using System.Drawing;
using System.Windows.Forms;
using Autofac;
using XZCommunication;
using XZCommunication.Extensions.Autofac;
using XZCommunication.Modbus;
using XZCommunication.WinForms;

namespace Sample.WinForms;

/// <summary>
/// 展示 WinForms 控件: ConnectionPanel + TagTextBox * 2 + TagIndicator + TagGrid。
/// </summary>
public partial class Form1 : Form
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

    public Form1()
    {
        InitializeComponent();

        var b = new ContainerBuilder();
        b.RegisterModule<XZCommunicationModule>();
        b.RegisterType<ModbusTcpDriver>().As<IConnectionDriver>().SingleInstance();
        b.RegisterType<ModbusRtuDriver>().As<IConnectionDriver>().SingleInstance();
        _container = b.Build();
        _manager = _container.Resolve<IConnectionManager>();

        var file = _container.Resolve<ConnectionConfigSerializer>().Deserialize(ConfigJson);
        foreach (var d in file.Connections)
            _manager.AddConnection(d.Name, d.Config);

        BuildLayout();
        FormClosed += async (_, _) => await _container.DisposeAsync();
    }

    private void BuildLayout()
    {
        ClientSize = new Size(820, 560);
        Text = "XZCommunication WinForms Sample";

        var connectionPanel = new ConnectionPanel
        {
            Dock = DockStyle.Top,
            Height = 32,
            Connection = _manager.GetConnection("PLC1"),
        };

        var speedBox    = new TagTextBox { Width = 120, ReadOnlyBinding = true,  Manager = _manager, TagPath = "PLC1.40001:int16" };
        var setpointBox = new TagTextBox { Width = 120, ReadOnlyBinding = false, Manager = _manager, TagPath = "PLC1.40002:int16" };
        var runningLamp = new TagIndicator { Width = 28, Height = 28, Margin = new Padding(4, 12, 4, 4), Manager = _manager, TagPath = "PLC1.00001:bool" };

        var row1 = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, FlowDirection = FlowDirection.LeftToRight, Padding = new Padding(4) };
        row1.Controls.Add(new Label { Text = "Speed (40001):",   AutoSize = true, Margin = new Padding(4, 8, 4, 0) });
        row1.Controls.Add(speedBox);
        row1.Controls.Add(new Label { Text = "Setpoint (40002, 回车写入):", AutoSize = true, Margin = new Padding(20, 8, 4, 0) });
        row1.Controls.Add(setpointBox);
        row1.Controls.Add(new Label { Text = "Running:", AutoSize = true, Margin = new Padding(20, 12, 4, 0) });
        row1.Controls.Add(runningLamp);

        var grid = new TagGrid { Dock = DockStyle.Fill };
        foreach (var t in new[]
        {
            speedBox.BoundTag,
            setpointBox.BoundTag,
            _manager.CreateTag("PLC1.40003:float32", "Flow"),
            _manager.CreateTag("PLC1.00001:bool",    "Running"),
        })
        {
            if (t is null) continue;
            t.ScanRate = TimeSpan.FromMilliseconds(500);
            grid.Add(t);
        }

        Controls.Add(grid);
        Controls.Add(row1);
        Controls.Add(connectionPanel);
    }
}
