using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace XZCommunication.Wpf;

/// <summary>
/// WPF 双向绑定文本框:
/// - 只读模式: 显示 Tag.Value;
/// - 可写模式 (ReadOnlyBinding=false): 用户输入 + 回车提交 Tag 写入;
/// - 失去焦点恢复实际值; 按 Quality 自动改字色。
/// </summary>
public class TagTextBox : TextBox
{
    private readonly TagBinder _binder;
    private bool _editing;

    public TagTextBox()
    {
        _binder = new TagBinder(this);
        _binder.ValueChanged += (_, _) => RefreshDisplay();
        _binder.QualityChanged += (_, _) => RefreshDisplay();
        GotKeyboardFocus += (_, _) => _editing = true;
        LostKeyboardFocus += (_, _) => { _editing = false; RefreshDisplay(); };
        PreviewKeyDown += OnKeyDown;
    }

    public static readonly DependencyProperty ManagerProperty = DependencyProperty.Register(
        nameof(Manager), typeof(IConnectionManager), typeof(TagTextBox),
        new PropertyMetadata(null, (d, e) => ((TagTextBox)d)._binder.Manager = (IConnectionManager?)e.NewValue));

    public IConnectionManager? Manager
    {
        get => (IConnectionManager?)GetValue(ManagerProperty);
        set => SetValue(ManagerProperty, value);
    }

    public static readonly DependencyProperty TagPathProperty = DependencyProperty.Register(
        nameof(TagPath), typeof(string), typeof(TagTextBox),
        new PropertyMetadata(null, (d, e) => ((TagTextBox)d)._binder.TagPath = (string?)e.NewValue));

    public string? TagPath
    {
        get => (string?)GetValue(TagPathProperty);
        set => SetValue(TagPathProperty, value);
    }

    public static readonly DependencyProperty ReadOnlyBindingProperty = DependencyProperty.Register(
        nameof(ReadOnlyBinding), typeof(bool), typeof(TagTextBox), new PropertyMetadata(true));

    public bool ReadOnlyBinding
    {
        get => (bool)GetValue(ReadOnlyBindingProperty);
        set => SetValue(ReadOnlyBindingProperty, value);
    }

    public Tag? BoundTag => _binder.Tag;

    private void RefreshDisplay()
    {
        if (_editing) return;
        var tag = _binder.Tag;
        if (tag is null) { Text = string.Empty; return; }
        Text = tag.Value?.ToString() ?? string.Empty;
        Foreground = tag.Quality switch
        {
            TagQuality.Good      => Brushes.Black,
            TagQuality.Uncertain => Brushes.DarkOrange,
            TagQuality.Bad       => Brushes.Red,
            _                    => Brushes.Gray,
        };
    }

    private async void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || ReadOnlyBinding) return;
        e.Handled = true;
        var tag = _binder.Tag;
        var mgr = _binder.Manager;
        if (tag is null || mgr is null) return;
        if (!mgr.TryGetConnection(tag.ConnectionName, out var conn) || conn is null) return;

        try
        {
            _editing = false;
            await conn.WriteAsync(tag.Address, ConvertText(Text, tag)).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"写入失败: {ex.Message}", "XZCommunication",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private static object ConvertText(string text, Tag tag) => tag.Address.DataType switch
    {
        TagDataType.Bool    => bool.Parse(text),
        TagDataType.Int16   => short.Parse(text),
        TagDataType.UInt16  => ushort.Parse(text),
        TagDataType.Int32   => int.Parse(text),
        TagDataType.UInt32  => uint.Parse(text),
        TagDataType.Int64   => long.Parse(text),
        TagDataType.UInt64  => ulong.Parse(text),
        TagDataType.Float32 => float.Parse(text),
        TagDataType.Float64 => double.Parse(text),
        TagDataType.String  => text,
        _                   => text,
    };
}
