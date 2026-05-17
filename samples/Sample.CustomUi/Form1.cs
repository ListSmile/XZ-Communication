using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using Autofac;
using XZCommunication;
using XZCommunication.Extensions.Autofac;
using XZCommunication.Modbus;

namespace Sample.CustomUi;

/// <summary>
/// "零 UI 依赖"示例: 整个 Form 只引用 XZCommunication.Core / .Modbus / .Extensions.Autofac,
/// 不引用 XZCommunication.WinForms。客户用自己的原生 TextBox + Panel 绑定 Tag.PropertyChanged。
/// </summary>
public partial class Form1 : Form
{
    private const string ConfigJson = """
    {
      "Connections": [
        { "Name": "PLC1",
          "Config": { "Scheme": "modbus-tcp", "Host": "127.0.0.1", "Port": 502, "UnitId": 1, "ByteOrder": "ABCD" } }
      ]
    }
    """;

    private readonly Autofac.IContainer _container;
    private readonly IConnectionManager _manager;

    private readonly TextBox _txtSpeed = new() { ReadOnly = true, Width = 120 };
    private readonly TextBox _txtFlow  = new() { ReadOnly = true, Width = 120 };
    private readonly Panel _lamp = new() { Width = 24, Height = 24, BackColor = Color.DarkGray };
    private readonly Label _connState = new() { AutoSize = true, Text = "—" };

    public Form1()
    {
        InitializeComponent();
        Text = "XZCommunication CustomUi Sample (no UI lib)";
        ClientSize = new Size(540, 220);

        var b = new ContainerBuilder();
        b.RegisterModule<XZCommunicationModule>();
        b.RegisterType<ModbusTcpDriver>().As<IConnectionDriver>().SingleInstance();
        _container = b.Build();
        _manager = _container.Resolve<IConnectionManager>();

        var file = _container.Resolve<ConnectionConfigSerializer>().Deserialize(ConfigJson);
        foreach (var d in file.Connections)
            _manager.AddConnection(d.Name, d.Config);

        BuildLayout();
        BindTags();

        var conn = _manager.GetConnection("PLC1");
        conn.StateChanged += (_, e) => BeginInvoke(() => _connState.Text = e.NewState.ToString());
        _connState.Text = conn.State.ToString();
        _ = conn.ConnectAsync();

        FormClosed += async (_, _) => await _container.DisposeAsync();
    }

    private void BuildLayout()
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4, Padding = new Padding(12) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var i = 0; i < 4; i++) layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        layout.Controls.Add(new Label { Text = "Connection state:", AutoSize = true, Margin = new Padding(4, 6, 4, 4) }, 0, 0);
        layout.Controls.Add(_connState, 1, 0);
        layout.Controls.Add(new Label { Text = "Speed (40001):",    AutoSize = true, Margin = new Padding(4, 6, 4, 4) }, 0, 1);
        layout.Controls.Add(_txtSpeed, 1, 1);
        layout.Controls.Add(new Label { Text = "Flow (40003):",     AutoSize = true, Margin = new Padding(4, 6, 4, 4) }, 0, 2);
        layout.Controls.Add(_txtFlow, 1, 2);
        layout.Controls.Add(new Label { Text = "Running (00001):",  AutoSize = true, Margin = new Padding(4, 6, 4, 4) }, 0, 3);
        layout.Controls.Add(_lamp, 1, 3);
        Controls.Add(layout);
    }

    private void BindTags()
    {
        var speed = _manager.CreateTag("PLC1.40001:int16",   "Speed");
        var flow  = _manager.CreateTag("PLC1.40003:float32", "Flow");
        var run   = _manager.CreateTag("PLC1.00001:bool",    "Running");
        speed.ScanRate = flow.ScanRate = run.ScanRate = TimeSpan.FromMilliseconds(500);

        speed.PropertyChanged += (_, e) => Bind(e, () => _txtSpeed.Text = speed.Value?.ToString() ?? "");
        flow.PropertyChanged  += (_, e) => Bind(e, () => _txtFlow.Text  = flow.Value?.ToString() ?? "");
        run.PropertyChanged   += (_, e) => Bind(e, () =>
        {
            var on = run.Value is bool b && b;
            _lamp.BackColor = run.Quality switch
            {
                TagQuality.Good      => on ? Color.LimeGreen : Color.DarkGray,
                TagQuality.Uncertain => Color.DarkOrange,
                TagQuality.Bad       => Color.Red,
                _                    => Color.DarkGray,
            };
        });
    }

    private void Bind(PropertyChangedEventArgs e, Action apply)
    {
        if (e.PropertyName is not (nameof(XZCommunication.Tag.Value) or nameof(XZCommunication.Tag.Quality))) return;
        if (InvokeRequired) BeginInvoke(apply); else apply();
    }
}
