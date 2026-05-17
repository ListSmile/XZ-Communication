using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace XZCommunication.Wpf;

/// <summary>
/// WPF 连接控制面板: 显示一条 IConnection 的状态指示灯/名称/最近延时/成功+错误计数,
/// 提供 Connect/Disconnect 按钮。StateChanged 自动 Marshal 到 UI 线程刷新。
/// </summary>
public class ConnectionPanel : UserControl
{
    private readonly Ellipse _indicator;
    private readonly TextBlock _name;
    private readonly TextBlock _state;
    private readonly TextBlock _diag;
    private readonly Button _connect;
    private readonly Button _disconnect;
    private readonly DispatcherTimer _refreshDiagTimer;
    private IConnection? _connection;

    public ConnectionPanel()
    {
        _indicator = new Ellipse { Width = 14, Height = 14, Fill = Brushes.DarkGray, Stroke = Brushes.Black, StrokeThickness = 0.5, Margin = new Thickness(2) };
        _name = new TextBlock { Margin = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
        _state = new TextBlock { Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
        _diag = new TextBlock { Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center, Foreground = Brushes.DimGray };
        _connect = new Button { Content = "Connect", Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(2) };
        _disconnect = new Button { Content = "Disconnect", Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(2) };
        _connect.Click += async (_, _) => await DoConnectAsync();
        _disconnect.Click += async (_, _) => await DoDisconnectAsync();

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        Grid.SetColumn(_indicator, 0); grid.Children.Add(_indicator);
        Grid.SetColumn(_name, 1);      grid.Children.Add(_name);
        var midPanel = new StackPanel { Orientation = Orientation.Horizontal };
        midPanel.Children.Add(_state);
        midPanel.Children.Add(_diag);
        Grid.SetColumn(midPanel, 2);   grid.Children.Add(midPanel);
        Grid.SetColumn(_connect, 4);   grid.Children.Add(_connect);
        Grid.SetColumn(_disconnect, 5);grid.Children.Add(_disconnect);
        Content = grid;
        Height = 32;

        _refreshDiagTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _refreshDiagTimer.Tick += (_, _) => RefreshDiag();
        _refreshDiagTimer.Start();
        Unloaded += (_, _) =>
        {
            _refreshDiagTimer.Stop();
            if (_connection is not null) _connection.StateChanged -= OnStateChanged;
        };
    }

    public IConnection? Connection
    {
        get => _connection;
        set
        {
            if (ReferenceEquals(_connection, value)) return;
            if (_connection is not null) _connection.StateChanged -= OnStateChanged;
            _connection = value;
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
        if (Dispatcher.CheckAccess()) ApplyState(e.NewState);
        else Dispatcher.BeginInvoke(new Action(() => ApplyState(e.NewState)));
    }

    private void ApplyState(ConnectionState s)
    {
        _state.Text = s.ToString();
        _indicator.Fill = s switch
        {
            ConnectionState.Connected    => Brushes.LimeGreen,
            ConnectionState.Connecting   => Brushes.Gold,
            ConnectionState.Reconnecting => Brushes.Orange,
            ConnectionState.Faulted      => Brushes.Red,
            _                            => Brushes.DarkGray,
        };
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
        _connect.IsEnabled = false;
        try { await _connection.ConnectAsync().ConfigureAwait(true); }
        catch (Exception ex)
        {
            MessageBox.Show($"连接失败: {ex.Message}", "XZCommunication",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally { _connect.IsEnabled = true; }
    }

    private async System.Threading.Tasks.Task DoDisconnectAsync()
    {
        if (_connection is null) return;
        _disconnect.IsEnabled = false;
        try { await _connection.DisconnectAsync().ConfigureAwait(true); }
        catch (Exception ex)
        {
            MessageBox.Show($"断开失败: {ex.Message}", "XZCommunication",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally { _disconnect.IsEnabled = true; }
    }
}
