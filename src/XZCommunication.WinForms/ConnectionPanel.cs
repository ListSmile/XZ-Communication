using System;
using System.ComponentModel;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace XZCommunication.WinForms;

/// <summary>
/// 连接控制面板: 显示一条 IConnection 的状态指示灯、最近延时、成功/错误计数,
/// 提供 Connect/Disconnect 按钮。状态变更通过 IConnection.StateChanged 自动刷新到 UI 线程。
/// </summary>
[ToolboxItem(true)]
[DesignerCategory("Code")]
public class ConnectionPanel : UserControl
{
    private readonly Panel _indicator;
    private readonly Label _name;
    private readonly Label _state;
    private readonly Label _diag;
    private readonly Button _connect;
    private readonly Button _disconnect;
    private readonly System.Windows.Forms.Timer _refreshDiagTimer;
    private SynchronizationContext? _syncCtx;
    private IConnection? _connection;

    public ConnectionPanel()
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 5,
            RowCount = 1,
            ColumnStyles =
            {
                new ColumnStyle(SizeType.Absolute, 18f),
                new ColumnStyle(SizeType.AutoSize),
                new ColumnStyle(SizeType.Percent, 100f),
                new ColumnStyle(SizeType.AutoSize),
                new ColumnStyle(SizeType.AutoSize),
            },
        };
        _indicator = new Panel { Width = 14, Height = 14, Margin = new Padding(2), BackColor = Color.DarkGray };
        _indicator.Paint += (s, e) =>
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var b = new SolidBrush(_indicator.BackColor);
            e.Graphics.FillEllipse(b, 0, 0, _indicator.Width - 1, _indicator.Height - 1);
        };
        _name = new Label { AutoSize = true, Margin = new Padding(3) };
        _state = new Label { AutoSize = true, Margin = new Padding(3), TextAlign = ContentAlignment.MiddleLeft };
        _diag = new Label { AutoSize = true, Margin = new Padding(3), TextAlign = ContentAlignment.MiddleLeft };
        _connect = new Button { Text = "Connect", AutoSize = true };
        _disconnect = new Button { Text = "Disconnect", AutoSize = true };
        _connect.Click += async (_, _) => await DoConnectAsync();
        _disconnect.Click += async (_, _) => await DoDisconnectAsync();

        var midPanel = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true, Dock = DockStyle.Fill };
        midPanel.Controls.Add(_state);
        midPanel.Controls.Add(_diag);

        layout.Controls.Add(_indicator, 0, 0);
        layout.Controls.Add(_name, 1, 0);
        layout.Controls.Add(midPanel, 2, 0);
        layout.Controls.Add(_connect, 3, 0);
        layout.Controls.Add(_disconnect, 4, 0);
        Controls.Add(layout);
        Height = 28;

        _refreshDiagTimer = new System.Windows.Forms.Timer { Interval = 1000 };
        _refreshDiagTimer.Tick += (_, _) => RefreshDiag();
        _refreshDiagTimer.Start();
    }

    [Browsable(false)]
    public IConnection? Connection
    {
        get => _connection;
        set
        {
            if (_connection == value) return;
            if (_connection is not null) _connection.StateChanged -= OnStateChanged;
            _connection = value;
            _syncCtx = SynchronizationContext.Current;
            if (_connection is not null)
            {
                _connection.StateChanged += OnStateChanged;
                _name.Text = _connection.Name;
                ApplyState(_connection.State);
            }
            else
            {
                _name.Text = string.Empty;
                ApplyState(ConnectionState.Disconnected);
            }
            RefreshDiag();
        }
    }

    private void OnStateChanged(object? sender, ConnectionStateChangedEventArgs e)
    {
        var ctx = _syncCtx;
        if (ctx is not null && ctx != SynchronizationContext.Current)
            ctx.Post(_ => ApplyState(e.NewState), null);
        else
            ApplyState(e.NewState);
    }

    private void ApplyState(ConnectionState s)
    {
        _state.Text = s.ToString();
        _indicator.BackColor = s switch
        {
            ConnectionState.Connected    => Color.LimeGreen,
            ConnectionState.Connecting   => Color.Gold,
            ConnectionState.Reconnecting => Color.Orange,
            ConnectionState.Faulted      => Color.Red,
            _                            => Color.DarkGray,
        };
        _indicator.Invalidate();
    }

    private void RefreshDiag()
    {
        if (_connection is null) { _diag.Text = string.Empty; return; }
        var d = _connection.Diagnostics;
        var lat = d.LastLatency is { } l ? $"{l.TotalMilliseconds:F0}ms" : "-";
        _diag.Text = $"  lat={lat}  ok={d.SuccessCount}  err={d.ErrorCount}";
    }

    private async System.Threading.Tasks.Task DoConnectAsync()
    {
        if (_connection is null) return;
        _connect.Enabled = false;
        try { await _connection.ConnectAsync().ConfigureAwait(true); }
        catch (Exception ex)
        {
            MessageBox.Show($"连接失败: {ex.Message}", "XZCommunication",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally { _connect.Enabled = true; }
    }

    private async System.Threading.Tasks.Task DoDisconnectAsync()
    {
        if (_connection is null) return;
        _disconnect.Enabled = false;
        try { await _connection.DisconnectAsync().ConfigureAwait(true); }
        catch (Exception ex)
        {
            MessageBox.Show($"断开失败: {ex.Message}", "XZCommunication",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally { _disconnect.Enabled = true; }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _refreshDiagTimer.Stop();
            _refreshDiagTimer.Dispose();
            if (_connection is not null) _connection.StateChanged -= OnStateChanged;
        }
        base.Dispose(disposing);
    }
}
