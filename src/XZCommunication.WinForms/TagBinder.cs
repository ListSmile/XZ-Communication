using System;
using System.ComponentModel;
using XZCommunication;

namespace XZCommunication.WinForms;

/// <summary>
/// WinForms 控件公共绑定逻辑: Manager + TagPath → Tag, 自动订阅 Tag.PropertyChanged,
/// 设计时不绑定。控件通过 <see cref="ValueChanged"/>/<see cref="QualityChanged"/> 钩子刷新显示。
/// </summary>
public sealed class TagBinder
{
    private IConnectionManager? _manager;
    private string? _tagPath;
    private Tag? _tag;
    private readonly Component _owner;

    public TagBinder(Component owner) => _owner = owner;

    [Category("XZCommunication"), Browsable(true), DefaultValue(null)]
    public IConnectionManager? Manager
    {
        get => _manager;
        set { if (_manager != value) { _manager = value; Rebind(); } }
    }

    [Category("XZCommunication"), Browsable(true), DefaultValue(null)]
    public string? TagPath
    {
        get => _tagPath;
        set { if (_tagPath != value) { _tagPath = value; Rebind(); } }
    }

    /// <summary>当前绑定的 Tag, 未绑定时为 null。</summary>
    [Browsable(false)]
    public Tag? Tag => _tag;

    /// <summary>Tag.Value 变化或绑定切换时触发。</summary>
    public event EventHandler? ValueChanged;

    /// <summary>Tag.Quality 变化时触发。</summary>
    public event EventHandler? QualityChanged;

    private bool IsDesignMode =>
        LicenseManager.UsageMode == LicenseUsageMode.Designtime
        || _owner is System.ComponentModel.ISite s && s.DesignMode;

    private void Rebind()
    {
        Detach();
        if (IsDesignMode) return;
        if (_manager is null || string.IsNullOrWhiteSpace(_tagPath)) return;
        try
        {
            _tag = _manager.CreateTag(_tagPath!);
            _tag.PropertyChanged += OnPropertyChanged;
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
        catch
        {
            // 设计时/配置错误下静默 — 由调用方根据 Tag==null 决定提示策略
            _tag = null;
        }
    }

    private void Detach()
    {
        if (_tag is not null)
        {
            _tag.PropertyChanged -= OnPropertyChanged;
            _tag = null;
        }
    }

    private void OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(Tag.Value))   ValueChanged?.Invoke(this, EventArgs.Empty);
        if (e.PropertyName == nameof(Tag.Quality)) QualityChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose() => Detach();
}
