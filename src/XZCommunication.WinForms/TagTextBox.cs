using System;
using System.ComponentModel;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace XZCommunication.WinForms;

/// <summary>
/// 与单个 Tag 双向绑定的文本框。
/// - 只读模式: 显示 <see cref="Tag.Value"/>;
/// - 可写模式 (<see cref="ReadOnlyBinding"/>=false): 用户键入 + 回车提交, 调用 IConnection.WriteAsync;
/// - 失去焦点恢复实际值;
/// - 按 <see cref="Tag.Quality"/> 自动改字色 (Good=黑, Uncertain=橙, Bad=红)。
/// </summary>
[ToolboxItem(true)]
[DesignerCategory("Code")]
public class TagTextBox : TextBox
{
    private readonly TagBinder _binder;
    private bool _editing;

    public TagTextBox()
    {
        _binder = new TagBinder(this);
        _binder.ValueChanged += (_, _) => RefreshDisplay();
        _binder.QualityChanged += (_, _) => RefreshDisplay();
        KeyDown += OnKeyDown;
        LostFocus += (_, _) => { _editing = false; RefreshDisplay(); };
        Enter += (_, _) => _editing = true;
    }

    [Category("XZCommunication"), DefaultValue(null)]
    public IConnectionManager? Manager
    {
        get => _binder.Manager;
        set => _binder.Manager = value;
    }

    [Category("XZCommunication"), DefaultValue(null)]
    public string? TagPath
    {
        get => _binder.TagPath;
        set => _binder.TagPath = value;
    }

    [Category("XZCommunication"), DefaultValue(true)]
    public bool ReadOnlyBinding { get; set; } = true;

    [Browsable(false)]
    public Tag? BoundTag => _binder.Tag;

    private void RefreshDisplay()
    {
        if (_editing) return;
        var tag = _binder.Tag;
        if (tag is null) { Text = string.Empty; return; }
        Text = tag.Value?.ToString() ?? string.Empty;
        ForeColor = tag.Quality switch
        {
            TagQuality.Good      => Color.Black,
            TagQuality.Uncertain => Color.DarkOrange,
            TagQuality.Bad       => Color.Red,
            _                    => Color.Gray,
        };
    }

    private async void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Enter || ReadOnlyBinding) return;
        e.SuppressKeyPress = true;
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
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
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

    protected override void Dispose(bool disposing)
    {
        if (disposing) _binder.Dispose();
        base.Dispose(disposing);
    }
}
