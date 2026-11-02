using Consolette.Rendering;
using Consolette.Style;
using Consolette.Text;
using Consolette.Theming;

namespace Consolette;

/// <summary>How a table column sizes itself.</summary>
public enum TableColumnWidth
{
    /// <summary>Automatic: fits the widest cell content, capped by the available width.</summary>
    Auto,

    /// <summary>Fixed number of terminal columns; content wraps or is cut to fit.</summary>
    Fixed,

    /// <summary>Flexible: automatic width, but can grow to fill leftover space.</summary>
    Flexible,
}

/// <summary>One column of a <see cref="Table"/>: header, alignment and width policy.</summary>
public sealed class TableColumn
{
    /// <summary>Header text shown in the header row (may be empty).</summary>
    public string Header { get; init; } = string.Empty;

    /// <summary>Horizontal alignment of cell content within the column.</summary>
    public TextAlignment Alignment { get; init; } = TextAlignment.Left;

    /// <summary>Width policy. Defaults to <see cref="TableColumnWidth.Auto"/>.</summary>
    public TableColumnWidth WidthMode { get; init; } = TableColumnWidth.Auto;

    /// <summary>Exact column width in terminal columns; only used when <see cref="WidthMode"/> is <see cref="TableColumnWidth.Fixed"/>.</summary>
    public int Width { get; init; }

    internal TableColumn Clone() => new()
    {
        Header = Header,
        Alignment = Alignment,
        WidthMode = WidthMode,
        Width = Width,
    };
}