using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace XZCommunication.WinForms;

/// <summary>
/// 圆形/方形指示灯。绑定 bool Tag 时按值切色; 绑定数值 Tag 时按 <see cref="Threshold"/> 阈值。
/// </summary>
[ToolboxItem(true)]
[DesignerCategory("Code")]
public class TagIndicator : Control
{
    private readonly TagBinder _binder;

    public TagIndicator()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint
               | ControlStyles.OptimizedDoubleBuffer
               | ControlStyles.ResizeRedraw
               | ControlStyles.UserPaint, true);
        Size = new Size(24, 24);
        _binder = new TagBinder(this);
        _binder.ValueChanged += (_, _) => Invalidate();
        _binder.QualityChanged += (_, _) => Invalidate();
    }

    [Category("XZCommunication"), DefaultValue(null)]
    public IConnectionManager? Manager { get => _binder.Manager; set => _binder.Manager = value; }

    [Category("XZCommunication"), DefaultValue(null)]
    public string? TagPath { get => _binder.TagPath; set => _binder.TagPath = value; }

    [Category("XZCommunication"), DefaultValue(typeof(Color), "Lime")]
    public Color OnColor { get; set; } = Color.Lime;

    [Category("XZCommunication"), DefaultValue(typeof(Color), "DarkGray")]
    public Color OffColor { get; set; } = Color.DarkGray;

    /// <summary>数值 Tag 的判定阈值; Value &gt; Threshold 视为 "On"。</summary>
    [Category("XZCommunication"), DefaultValue(0.0)]
    public double Threshold { get; set; }

    [Category("XZCommunication"), DefaultValue(IndicatorShape.Circle)]
    public IndicatorShape Shape { get; set; } = IndicatorShape.Circle;

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

        var color = EvaluateOnOff() ? OnColor : OffColor;
        var quality = _binder.Tag?.Quality ?? TagQuality.Unknown;
        if (quality == TagQuality.Bad) color = Color.FromArgb(180, color.R, color.G, color.B);

        var rect = ClientRectangle;
        rect.Inflate(-2, -2);
        using var brush = new SolidBrush(color);
        using var pen = new Pen(Color.Black, 1f);
        if (Shape == IndicatorShape.Circle)
        {
            g.FillEllipse(brush, rect);
            g.DrawEllipse(pen, rect);
        }
        else
        {
            g.FillRectangle(brush, rect);
            g.DrawRectangle(pen, rect);
        }

        if (quality == TagQuality.Uncertain)
        {
            using var dashed = new Pen(Color.DarkOrange, 2f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash };
            if (Shape == IndicatorShape.Circle) g.DrawEllipse(dashed, rect);
            else g.DrawRectangle(dashed, rect);
        }
    }

    private bool EvaluateOnOff()
    {
        var v = _binder.Tag?.Value;
        if (v is null) return false;
        if (v is bool b) return b;
        try
        {
            var d = Convert.ToDouble(v);
            return d > Threshold;
        }
        catch { return false; }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _binder.Dispose();
        base.Dispose(disposing);
    }
}

public enum IndicatorShape { Circle, Rectangle }
