using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace XZCommunication.WinForms;

/// <summary>
/// 简易 Tag 监控网格。绑定一组 <see cref="Tag"/>, 展示 Name/Address/Value/Quality/Timestamp。
/// 任意 Tag 的 PropertyChanged 会引发对应行刷新 (Tag 内部已派发到 UI 线程, 这里无需 InvokeRequired)。
/// </summary>
[ToolboxItem(true)]
[DesignerCategory("Code")]
public class TagGrid : UserControl
{
    private readonly DataGridView _grid;
    private readonly List<Tag> _tags = new();

    public TagGrid()
    {
        _grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            ReadOnly = true,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        };
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Name",      HeaderText = "Name" });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Address",   HeaderText = "Address" });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Value",     HeaderText = "Value" });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Quality",   HeaderText = "Quality", Width = 80 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Timestamp", HeaderText = "Timestamp" });
        Controls.Add(_grid);
    }

    /// <summary>添加一个 Tag 并开始展示。</summary>
    public void Add(Tag tag)
    {
        if (tag is null) throw new ArgumentNullException(nameof(tag));
        _tags.Add(tag);
        var row = new DataGridViewRow();
        row.CreateCells(_grid, tag.Name ?? "(anon)", tag.Address.Raw, tag.Value, tag.Quality, tag.Timestamp);
        _grid.Rows.Add(row);
        tag.PropertyChanged += OnTagChanged;
    }

    /// <summary>批量添加。</summary>
    public void AddRange(IEnumerable<Tag> tags)
    {
        foreach (var t in tags) Add(t);
    }

    /// <summary>移除所有 Tag。</summary>
    public void Clear()
    {
        foreach (var t in _tags) t.PropertyChanged -= OnTagChanged;
        _tags.Clear();
        _grid.Rows.Clear();
    }

    private void OnTagChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not Tag tag) return;
        var idx = _tags.IndexOf(tag);
        if (idx < 0 || idx >= _grid.Rows.Count) return;
        var row = _grid.Rows[idx];
        row.Cells["Value"].Value = tag.Value;
        row.Cells["Quality"].Value = tag.Quality;
        row.Cells["Timestamp"].Value = tag.Timestamp;
        row.Cells["Value"].Style.ForeColor = tag.Quality switch
        {
            TagQuality.Good      => Color.Black,
            TagQuality.Uncertain => Color.DarkOrange,
            TagQuality.Bad       => Color.Red,
            _                    => Color.Gray,
        };
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) Clear();
        base.Dispose(disposing);
    }
}
