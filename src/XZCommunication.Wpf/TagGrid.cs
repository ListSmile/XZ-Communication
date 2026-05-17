using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace XZCommunication.Wpf;

/// <summary>
/// WPF 简易 Tag 监控网格。包装 DataGrid + 行集合, 展示 Name/Address/Value/Quality/Timestamp。
/// 任意 Tag 的 PropertyChanged 会更新对应行 (Tag 已在 UI 线程派发)。
/// </summary>
public class TagGrid : UserControl
{
    private readonly DataGrid _grid;
    private readonly System.Collections.ObjectModel.ObservableCollection<TagRow> _rows = new();
    private readonly Dictionary<Tag, TagRow> _index = new();

    public TagGrid()
    {
        _grid = new DataGrid
        {
            AutoGenerateColumns = false,
            CanUserAddRows = false,
            CanUserDeleteRows = false,
            IsReadOnly = true,
            HeadersVisibility = DataGridHeadersVisibility.Column,
            SelectionUnit = DataGridSelectionUnit.FullRow,
            ItemsSource = _rows,
        };
        _grid.Columns.Add(new DataGridTextColumn { Header = "Name",      Binding = new Binding(nameof(TagRow.Name)) });
        _grid.Columns.Add(new DataGridTextColumn { Header = "Address",   Binding = new Binding(nameof(TagRow.Address)) });
        var valueCol = new DataGridTextColumn { Header = "Value", Binding = new Binding(nameof(TagRow.Value)) };
        var valStyle = new System.Windows.Style(typeof(TextBlock));
        valStyle.Setters.Add(new System.Windows.Setter(TextBlock.ForegroundProperty, new Binding(nameof(TagRow.ValueBrush))));
        valueCol.ElementStyle = valStyle;
        _grid.Columns.Add(valueCol);
        _grid.Columns.Add(new DataGridTextColumn { Header = "Quality",   Binding = new Binding(nameof(TagRow.Quality)), Width = 80 });
        _grid.Columns.Add(new DataGridTextColumn { Header = "Timestamp", Binding = new Binding(nameof(TagRow.Timestamp)) });
        Content = _grid;
    }

    public void Add(Tag tag)
    {
        if (tag is null) throw new ArgumentNullException(nameof(tag));
        var row = new TagRow(tag);
        _rows.Add(row);
        _index[tag] = row;
        tag.PropertyChanged += OnTagChanged;
        row.Refresh();
    }

    public void AddRange(IEnumerable<Tag> tags) { foreach (var t in tags) Add(t); }

    public void Clear()
    {
        foreach (var t in _index.Keys) t.PropertyChanged -= OnTagChanged;
        _index.Clear();
        _rows.Clear();
    }

    private void OnTagChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not Tag tag) return;
        if (_index.TryGetValue(tag, out var row)) row.Refresh();
    }

    private sealed class TagRow : INotifyPropertyChanged
    {
        private readonly Tag _tag;
        public TagRow(Tag tag) { _tag = tag; Name = tag.Name ?? "(anon)"; Address = tag.Address.Raw; }

        public string Name { get; }
        public string Address { get; }
        public object? Value => _tag.Value;
        public TagQuality Quality => _tag.Quality;
        public DateTime Timestamp => _tag.Timestamp;
        public Brush ValueBrush => _tag.Quality switch
        {
            TagQuality.Good      => Brushes.Black,
            TagQuality.Uncertain => Brushes.DarkOrange,
            TagQuality.Bad       => Brushes.Red,
            _                    => Brushes.Gray,
        };

        public event PropertyChangedEventHandler? PropertyChanged;
        public void Refresh()
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Value)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Quality)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Timestamp)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ValueBrush)));
        }
    }
}
