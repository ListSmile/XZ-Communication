using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace XZCommunication.Wpf;

public enum IndicatorShape { Circle, Rectangle }

/// <summary>
/// WPF 指示灯: bool Tag 按值切色; 数值 Tag 按 Threshold 阈值判定。
/// Quality=Bad 时颜色半透明; Quality=Uncertain 时绘制橙色虚线边框。
/// </summary>
public class TagIndicator : ContentControl
{
    private readonly TagBinder _binder;
    private Shape? _shape;
    private Shape? _overlay;
    private Grid? _root;

    public TagIndicator()
    {
        Width = 24;
        Height = 24;
        _binder = new TagBinder(this);
        _binder.ValueChanged += (_, _) => Refresh();
        _binder.QualityChanged += (_, _) => Refresh();
        Loaded += (_, _) => { Rebuild(); Refresh(); };
        Unloaded += (_, _) => _binder.Dispose();
    }

    public static readonly DependencyProperty ManagerProperty = DependencyProperty.Register(
        nameof(Manager), typeof(IConnectionManager), typeof(TagIndicator),
        new PropertyMetadata(null, (d, e) => ((TagIndicator)d)._binder.Manager = (IConnectionManager?)e.NewValue));

    public IConnectionManager? Manager
    {
        get => (IConnectionManager?)GetValue(ManagerProperty);
        set => SetValue(ManagerProperty, value);
    }

    public static readonly DependencyProperty TagPathProperty = DependencyProperty.Register(
        nameof(TagPath), typeof(string), typeof(TagIndicator),
        new PropertyMetadata(null, (d, e) => ((TagIndicator)d)._binder.TagPath = (string?)e.NewValue));

    public string? TagPath
    {
        get => (string?)GetValue(TagPathProperty);
        set => SetValue(TagPathProperty, value);
    }

    public static readonly DependencyProperty OnColorProperty = DependencyProperty.Register(
        nameof(OnColor), typeof(Color), typeof(TagIndicator),
        new PropertyMetadata(Colors.Lime, (d, _) => ((TagIndicator)d).Refresh()));

    public Color OnColor
    {
        get => (Color)GetValue(OnColorProperty);
        set => SetValue(OnColorProperty, value);
    }

    public static readonly DependencyProperty OffColorProperty = DependencyProperty.Register(
        nameof(OffColor), typeof(Color), typeof(TagIndicator),
        new PropertyMetadata(Colors.DarkGray, (d, _) => ((TagIndicator)d).Refresh()));

    public Color OffColor
    {
        get => (Color)GetValue(OffColorProperty);
        set => SetValue(OffColorProperty, value);
    }

    public static readonly DependencyProperty ThresholdProperty = DependencyProperty.Register(
        nameof(Threshold), typeof(double), typeof(TagIndicator),
        new PropertyMetadata(0.0, (d, _) => ((TagIndicator)d).Refresh()));

    public double Threshold
    {
        get => (double)GetValue(ThresholdProperty);
        set => SetValue(ThresholdProperty, value);
    }

    public static readonly DependencyProperty IndicatorShapeProperty = DependencyProperty.Register(
        nameof(IndicatorShape), typeof(IndicatorShape), typeof(TagIndicator),
        new PropertyMetadata(XZCommunication.Wpf.IndicatorShape.Circle, (d, _) => { var t = (TagIndicator)d; t.Rebuild(); t.Refresh(); }));

    public IndicatorShape IndicatorShape
    {
        get => (IndicatorShape)GetValue(IndicatorShapeProperty);
        set => SetValue(IndicatorShapeProperty, value);
    }

    private void Rebuild()
    {
        _root = new Grid();
        _shape = IndicatorShape == IndicatorShape.Circle ? (Shape)new Ellipse() : new Rectangle();
        _shape.Stroke = Brushes.Black;
        _shape.StrokeThickness = 1;
        _root.Children.Add(_shape);

        _overlay = IndicatorShape == IndicatorShape.Circle ? (Shape)new Ellipse() : new Rectangle();
        _overlay.Stroke = Brushes.DarkOrange;
        _overlay.StrokeThickness = 2;
        _overlay.StrokeDashArray = new DoubleCollection { 2, 2 };
        _overlay.Fill = Brushes.Transparent;
        _overlay.Visibility = Visibility.Collapsed;
        _root.Children.Add(_overlay);

        Content = _root;
    }

    private void Refresh()
    {
        if (_shape is null) return;
        var on = EvaluateOnOff();
        var c = on ? OnColor : OffColor;
        var quality = _binder.Tag?.Quality ?? TagQuality.Unknown;
        if (quality == TagQuality.Bad) c = Color.FromArgb(180, c.R, c.G, c.B);
        _shape.Fill = new SolidColorBrush(c);
        if (_overlay is not null)
            _overlay.Visibility = quality == TagQuality.Uncertain ? Visibility.Visible : Visibility.Collapsed;
    }

    private bool EvaluateOnOff()
    {
        var v = _binder.Tag?.Value;
        if (v is null) return false;
        if (v is bool b) return b;
        try { return Convert.ToDouble(v) > Threshold; }
        catch { return false; }
    }
}
