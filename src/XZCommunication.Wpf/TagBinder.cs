using System;
using System.ComponentModel;
using System.Windows;

namespace XZCommunication.Wpf;

/// <summary>
/// WPF 控件公共绑定逻辑: Manager + TagPath → Tag, 自动订阅 Tag.PropertyChanged。
/// 控件通过 ValueChanged / QualityChanged 事件刷新显示。
/// </summary>
public sealed class TagBinder : IDisposable
{
    private IConnectionManager? _manager;
    private string? _tagPath;
    private Tag? _tag;
    private readonly DependencyObject _owner;

    public TagBinder(DependencyObject owner) => _owner = owner;

    public IConnectionManager? Manager
    {
        get => _manager;
        set { if (!ReferenceEquals(_manager, value)) { _manager = value; Rebind(); } }
    }

    public string? TagPath
    {
        get => _tagPath;
        set { if (_tagPath != value) { _tagPath = value; Rebind(); } }
    }

    public Tag? Tag => _tag;

    public event EventHandler? ValueChanged;
    public event EventHandler? QualityChanged;

    private bool IsDesignMode => DesignerProperties.GetIsInDesignMode(_owner);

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
