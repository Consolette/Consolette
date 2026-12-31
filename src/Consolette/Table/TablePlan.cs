using System.Text;
using Consolette.Rendering;

namespace Consolette;

public sealed partial class Table
{
    /// <summary>
    /// The one place that knows where everything stands. Measuring and drawing use the same plan, so they can
    /// never disagree.
    /// </summary>
    private sealed class Plan
    {
        private readonly Table _table;
        private readonly UiTheme _theme = ThemeManager.Current;
        private readonly TableStyle _style;
        private readonly List<ColumnSpec> _columns;
        private readonly List<Entry> _rows;
        private readonly TableCell[]? _footer;
        private readonly int[]? _natural; // from the picture before, when nothing has changed
        private readonly int _changes;
        private readonly TextAlignment[] _align;
        private readonly List<Row> _caption = [];
        private readonly Row _title; // in the line of the frame
        private readonly List<Row> _above = []; // or above the table, when it has no such line or is too narrow

        // From left to right: lead, then for every column pad + width + pad, sep between columns, tail.
        private readonly int _lead, _pad, _sep, _tail, _widest, _room; // _room: the columns that the table may use
        private readonly bool _framed, _document;
        private int[] _widths = [];
        private int[] _x = [], _edge = []; // where the text of a column starts, where the line behind it stands

        private readonly List<Line> _lines = []; // what stands in the rows, from top to bottom
        private readonly List<Row>? _list; // the narrow form

        public int Width { get; private set; }
        public int Height { get; private set; }

        /// <summary>True for the narrow form, where every row is a list.</summary>
        public bool IsList => _list is not null;

        private enum Part { Title, Header, Data, Section, Footer, Rule, Gap }

        private struct Line
        {
            public Part Part;
            public int Height;
            public Entry? Entry;
            public TableCell[]? Cells;
            public List<Row>?[]? Wrapped; // only for cells that do not fit into one row as they are
            public bool Zebra;
            public LineKind Kind;
            public bool First, Last; // of a frame; a gap that is First separates parts and shows no lines
        }

        /// <param name="table">The table.</param>
        /// <param name="available">The columns that there are.</param>
        /// <param name="document">Every row must stay one line, also when it is wider than that.</param>
        public Plan(Table table, int available, bool document = false)
        {
            _table = table;
            _document = document;
            _style = UI.Plain ? PlainLooks.Table : table._style;
            // In a file or a pipe nobody looks at the width, and a text that is broken cannot be found any more.
            _widest = UI.Output.IsInteractive && !PlainText.IsActive ? WidestColumn : short.MaxValue;
            _title = table._title?.Row(_theme, _theme.HeadingStyle) ?? [];
            (_columns, _rows, _footer, int hidden, _natural, _changes) = table.View(_widest);
            _align = new TextAlignment[_columns.Count];
            if (_columns.Count == 0) return;

            available = Math.Min(available, table._maxWidth);
            _framed = (_style.Outer != LineKind.None && _style.Sides) || _style.Markdown || _style.Cards;
            bool filled = _style.Zebra || _style.HeaderBand || _style.HeaderFill;
            (_lead, _pad, _sep, _tail) =
                _framed ? (1, 1, 1, 1)
                : _style.ColumnLines ? (0, 1, 1, 0)
                : _style.AccentBar ? (1, 1, 0, 0)
                : filled ? (0, 1, 0, 0)
                : (0, 0, _style.Compact ? 1 : 2, 0);

            var notes = new List<StyledLine>(2);
            if (hidden > 0) notes.Add(hidden == 1 ? Said("and 1 more row") : Said($"and {hidden} more rows"));
            if (table._caption is { } caption) notes.Add(caption);
            _room = available;
            int budget = available - _lead - _tail - 2 * _pad * _columns.Count - _sep * (_columns.Count - 1);
            if (!FindWidths(budget))
            {
                _list = List(available, notes);
                (Width, Height) = (RowKit.Widest(_list), _list.Count);
                return;
            }

            Place();
            foreach (Entry row in _rows)
                if (row.Kind == RowKind.Section) Width = Math.Max(Width, _x[0] + HeadingWidth(row.Cells[0])); // it can stick out to the right
            bool line = _style.Outer != LineKind.None && !_style.Cards && !_style.Markdown;
            if (_title.Count > 0 && (!line || _title.Columns() + 6 > Width))
            {
                _above = TextLayout.Wrap(_title, available);
                Width = Math.Max(Width, RowKit.Widest(_above));
            }

            if (Width > available && !document) Width = available; // drawn to the edge and cut there
            BuildLines();
            foreach (StyledLine note in notes) _caption.AddRange(note.Layout(Math.Max(1, available - 1), _theme.MutedStyle));
            if (_caption.Count > 0 && _style.Markdown) _lines.Add(new Line { Part = Part.Gap, Height = 1, First = true }); // else it would be a row
            Height = _caption.Count;
            foreach (Line one in _lines) Height += one.Height;
            if (_caption.Count > 0) Width = Math.Max(Width, Math.Min(available, 1 + RowKit.Widest(_caption)));
        }

        // -------------------------------------------------------------- widths

        /// <summary>Finds the width of every column. False: the window is too narrow for a table.</summary>
        private bool FindWidths(int budget)
        {
            int n = _columns.Count;
            int[] natural = Natural();
            _widths = new int[n];
            for (int i = 0; i < n; i++)
            {
                ColumnSpec c = _columns[i];
                if (_document && c.Overflow == Overflow.Wrap) _widths[i] = natural[i];
                else _widths[i] = c.Width > 0 ? c.Width : Math.Clamp(natural[i], Math.Min(c.Least, c.Most), Math.Min(c.Most, Math.Max(c.Least, _widest)));
                if (_style.Markdown) _widths[i] = Math.Max(3, _widths[i]);
            }

            int free = budget - Total(_widths);
            if (free < 0 && _document) return true;
            if (free < 0)
            {
                (int[] words, int[] least) = Words();
                int readable = 0;
                foreach (int word in words) readable += Math.Min(word, 8);
                bool narrow = budget < readable;
                if (narrow && n > 1 && !_table._keepColumns && !_style.Markdown) return false;
                Shrink(_widths, words, least, Math.Max(n, budget));
                return true;
            }

            if (_framed) free = MakeRoomForHeadings(free);
            var shares = new double[_columns.Count];
            for (int i = 0; i < shares.Length; i++) shares[i] = _columns[i].Share;
            free = Give(free, shares);
            if (!_table._expand) return true;
            for (int i = 0; i < shares.Length; i++) shares[i] = _columns[i].Width > 0 ? 0 : _widths[i];
            Give(free, shares);
            return true;
        }

        private static int Total(int[] widths)
        {
            int sum = 0;
            foreach (int width in widths) sum += width;
            return sum;
        }

        /// <summary>
        /// Gives free width to the columns, to each one by its part. A column takes no more than it may, and the others get
        /// what it leaves. Returns what nobody takes.
        /// </summary>
        private int Give(int free, double[] parts)
        {
            while (free > 0)
            {
                double total = 0, sum = 0;
                for (int i = 0; i < parts.Length; i++)
                {
                    if (_widths[i] >= _columns[i].Most) parts[i] = 0;
                    total += parts[i];
                }

                if (total <= 0) break;
                int given = 0, left = free;
                for (int i = 0; i < parts.Length; i++)
                {
                    if (parts[i] <= 0) continue;
                    sum += parts[i];
                    int until = Math.Min(free, (int)Math.Round(free * sum / total)), more = Math.Min(until - given, _columns[i].Most - _widths[i]);
                    _widths[i] += more;
                    left -= more;
                    given = until;
                }

                if (left == free) break; // a share that is no real number gets nothing
                free = left;
            }

            return free;
        }

        /// <summary>The widest cell of every column. It also decides which columns hold only numbers.</summary>
        private int[] Natural()
        {
            int n = _columns.Count;
            var numbers = new bool[n];
            var others = new bool[n];
            bool keeps = !_table._numbered && !_style.Markdown && !UI.Plain; // the cells of the table itself: no numbers before them, nothing escaped or in words
            bool cached = _natural is not null && keeps;
            int[] widths = cached ? _natural! : new int[n];
            bool components = false;
            foreach (Entry row in _rows)
            {
                if (row.Kind != RowKind.Data) continue;
                for (int i = 0, c = 0; c < row.Cells.Length && i < n; c++)
                {
                    TableCell cell = row.Cells[c];
                    if (cell.IsNumber) numbers[i] = true;
                    else if (cell.Block is not null || cell.Meaning != Tone.Muted) others[i] = true;
                    if (cell.Block is not null and not StyledLine) components = true;
                    if (!cached && cell.Columns == 1) widths[i] = Math.Max(widths[i], cell.Natural(_widest));
                    i += cell.Columns;
                }
            }

            for (int i = 0; i < n; i++)
                _align[i] = _columns[i].Alignment ?? (numbers[i] && !others[i] ? TextAlignment.Right : TextAlignment.Left);
            if (cached) return widths;

            if (_table.HasHeader)
                for (int i = 0; i < n; i++) widths[i] = Math.Max(widths[i], _columns[i].Header.Measure(_widest).Width);
            Widen(_footer, widths);
            foreach (Entry row in _rows)
                if (row.Kind == RowKind.Data && Array.Exists(row.Cells, cell => cell.Columns > 1)) Widen(row.Cells, widths);
            if (!components && keeps) _table.Keep(widths, _widest, _changes); // a component can change without telling the table
            return widths;
        }

        /// <summary>Makes the columns wide enough for these cells. A cell over several columns widens the last one.</summary>
        private void Widen(TableCell[]? cells, int[] widths)
        {
            if (cells is null) return;
            for (int i = 0, c = 0; c < cells.Length && i < widths.Length; c++)
            {
                int last = Math.Min(widths.Length, i + cells[c].Columns) - 1;
                int have = (last - i) * (2 * _pad + _sep);
                for (int k = i; k <= last; k++) have += widths[k];
                widths[last] += Math.Max(0, Math.Min(_widest, cells[c].Natural(_widest)) - have);
                i = last + 1;
            }
        }

        /// <summary>In a frame the last column that has no fixed width gets the columns that the longest heading of a section needs. Returns what is still free.</summary>
        private int MakeRoomForHeadings(int free)
        {
            int widest = 0;
            foreach (Entry row in _rows)
                if (row.Kind == RowKind.Section) widest = Math.Max(widest, row.Cells[0].Natural(_widest));
            int missing = Math.Min(free, widest - Total(_widths) - (_widths.Length - 1) * (2 * _pad + _sep));
            for (int i = _widths.Length - 1; i >= 0 && missing > 0; i--)
            {
                int more = _columns[i].Width > 0 ? 0 : Math.Min(missing, _columns[i].Most - _widths[i]);
                (_widths[i], missing, free) = (_widths[i] + more, missing - more, free - more);
            }

            return free;
        }

        /// <summary>The columns for the heading of a section: all of the table, and without a frame as many as it needs.</summary>
        private int HeadingWidth(TableCell heading)
        {
            int width = _edge[^1] - _pad - _x[0];
            return _framed ? width : Math.Max(width, Math.Min(heading.Natural(_widest), _room - _x[0]));
        }

        /// <summary>The longest word of every column, and how narrow it may become before words break in all columns.</summary>
        private (int[] Words, int[] Narrow) Words()
        {
            var words = new int[_columns.Count];
            var narrow = new int[words.Length];
            for (int i = 0; i < words.Length; i++)
                narrow[i] = Math.Min(words[i] = _table.HasHeader ? new TableCell(_columns[i].Header).LongestWord() : 1, 6);
            foreach (Entry row in _rows)
            {
                if (row.Kind != RowKind.Data) continue;
                for (int i = 0, c = 0; c < row.Cells.Length && i < words.Length; i += row.Cells[c++].Columns)
                {
                    if (row.Cells[c].Columns > 1) continue;
                    int word = row.Cells[c].LongestWord();
                    words[i] = Math.Max(words[i], word);
                    // Half a file name can be read, half a number is another number.
                    narrow[i] = Math.Max(narrow[i], row.Cells[c].IsNumber ? word : Math.Min(word, 6));
                }
            }

            for (int i = 0; i < words.Length; i++)
            {
                words[i] = Math.Clamp(words[i], 1, _widths[i]);
                narrow[i] = Math.Clamp(narrow[i], 1, words[i]);
            }

            return (words, narrow);
        }

        /// <summary>
        /// Takes the missing width from the widest columns, first only as far as their longest word allows,
        /// then from columns with text, then from all.
        /// </summary>
        private static void Shrink(int[] widths, int[] words, int[] narrow, int budget)
        {
            int missing = Total(widths) - budget;
            for (int round = 0; round < 3 && missing > 0; round++)
            {
                while (missing > 0)
                {
                    // The widest columns that can still give, down to the next narrower one.
                    int top = 0, next = 0, count = 0;
                    for (int i = 0; i < widths.Length; i++)
                    {
                        int least = round switch { 0 => words[i], 1 => narrow[i], _ => 1 };
                        if (widths[i] <= least) continue;
                        if (widths[i] > top) (next, top, count) = (Math.Max(next, top), widths[i], 1);
                        else if (widths[i] == top) count++;
                        else next = Math.Max(next, widths[i]);
                    }

                    if (count == 0) break;
                    int step = Math.Max(1, Math.Min(top - next, (missing + count - 1) / count));
                    for (int i = 0; i < widths.Length && missing > 0; i++)
                    {
                        int least = round switch { 0 => words[i], 1 => narrow[i], _ => 1 };
                        if (widths[i] != top || widths[i] <= least) continue;
                        int give = Math.Min(Math.Min(step, widths[i] - least), missing);
                        widths[i] -= give;
                        missing -= give;
                    }
                }
            }
        }

        private void Place()
        {
            int n = _columns.Count, x = _lead;
            _x = new int[n];
            _edge = new int[n];
            for (int i = 0; i < n; i++)
            {
                _x[i] = x + _pad;
                x += 2 * _pad + _widths[i];
                _edge[i] = x;
                if (i < n - 1) x += _sep;
            }

            Width = x + _tail;
        }

        // -------------------------------------------------------------- rows

        private void BuildLines()
        {
            bool cards = _style.Cards, markdown = _style.Markdown;
            bool frame = _style.Outer != LineKind.None && !cards && !markdown;
            if (_above.Count > 0)
            {
                _lines.Add(new Line { Part = Part.Title, Height = _above.Count });
                if (!frame) _lines.Add(new Line { Part = Part.Gap, Height = 1, First = true });
            }

            if (frame) _lines.Add(new Line { Part = Part.Rule, Height = 1, Kind = _style.Outer, First = true });
            if (_table.HasHeader || markdown) // without a header it is no table in Markdown
            {
                _lines.Add(Cells(Part.Header, _columns.ConvertAll(c => new TableCell(_table.HasHeader ? c.Header : string.Empty)).ToArray()));
                if (_style.Head != LineKind.None && !cards) _lines.Add(new Line { Part = Part.Rule, Height = 1, Kind = _style.Head });
            }

            int data = _table._zebraStart;
            for (int r = 0; r < _rows.Count; r++)
            {
                Entry row = _rows[r];
                bool first = r == 0 || _rows[r - 1].Kind != RowKind.Data;
                if (row.Kind == RowKind.Line)
                {
                    if (r == _rows.Count - 1 || markdown) continue; // the footer or the frame has a line of its own
                    _lines.Add(new Line { Part = Part.Rule, Height = 1, Kind = _style.Inner });
                    continue;
                }

                if (row.Kind == RowKind.Section)
                {
                    if (r > 0 && frame) _lines.Add(new Line { Part = Part.Rule, Height = 1, Kind = _style.Inner });
                    else if (r > 0 && !_style.Compact) _lines.Add(new Line { Part = Part.Gap, Height = 1, First = true });
                    _lines.Add(Cells(Part.Section, row.Cells, row));
                    data = 0;
                    continue;
                }

                bool apart = !first && !markdown; // Markdown has nothing between two rows
                if (apart && _style.RowLines) _lines.Add(new Line { Part = Part.Rule, Height = 1, Kind = _style.Inner });
                else if (apart && _style.Spacious) _lines.Add(new Line { Part = Part.Gap, Height = 1 });
                if (cards) _lines.Add(new Line { Part = Part.Rule, Height = 1, Kind = LineKind.Light, First = true });
                Line line = Cells(Part.Data, row.Cells, row);
                line.Zebra = _style.Zebra && data++ % 2 == 1;
                _lines.Add(line);
                if (cards) _lines.Add(new Line { Part = Part.Rule, Height = 1, Kind = LineKind.Light, Last = true });
            }

            if (_footer is not null)
            {
                LineKind kind = _style.ReportTotals ? LineKind.Heavy : _style.Head == LineKind.None ? _style.Inner : _style.Head;
                if (!markdown) _lines.Add(new Line { Part = Part.Rule, Height = 1, Kind = kind });
                _lines.Add(Cells(Part.Footer, _footer));
            }

            if (frame) _lines.Add(new Line { Part = Part.Rule, Height = 1, Kind = _style.Outer, Last = true });
        }

        /// <summary>A line of cells. Cells that fit into one row as they are cost nothing here.</summary>
        private Line Cells(Part part, TableCell[] cells, Entry? entry = null)
        {
            var line = new Line { Part = part, Height = 1, Cells = cells, Entry = entry };
            for (int i = 0, c = 0; c < cells.Length && i < _columns.Count; c++)
            {
                TableCell cell = cells[c];
                int last = part == Part.Section ? _columns.Count - 1 : Math.Min(_columns.Count, i + cell.Columns) - 1;
                int width = part == Part.Section ? HeadingWidth(cell) : _edge[last] - _pad - _x[i];
                Overflow overflow = part == Part.Data && !UI.Plain ? _columns[i].Overflow : Overflow.Wrap;
                if (!cell.FitsPlain(width) && !(overflow == Overflow.Crop && cell.Block is null))
                {
                    line.Wrapped ??= new List<Row>?[cells.Length];
                    List<Row> rows = Content(cell, width, CellStyle(part, entry, i, cell), overflow);
                    line.Wrapped[c] = rows;
                    line.Height = Math.Max(line.Height, rows.Count);
                }

                i = last + 1;
            }

            return line;
        }

        private static List<Row> Content(TableCell cell, int width, UiStyle style, Overflow overflow)
        {
            width = Math.Max(1, width);
            return cell.Block switch
            {
                null when overflow == Overflow.Shorten => [RowKit.Of(RowKit.Shorten(cell.Text, width), style)],
                null => RowKit.Wrap(cell.Text, style, width),
                StyledLine line when overflow == Overflow.Shorten => [line.Row(ThemeManager.Current, style).Cut(width)],
                StyledLine line when overflow == Overflow.Crop => [line.Row(ThemeManager.Current, style).Take(0, width)],
                StyledLine line => line.Layout(width, style),
                _ => cell.Block.RowsFor(width),
            };
        }

        private UiStyle CellStyle(Part part, Entry? entry, int column, TableCell cell)
        {
            UiStyle style = part switch
            {
                Part.Header => HeaderStyle(),
                Part.Section => _theme.HeadingStyle,
                Part.Footer => _style.ReportTotals ? _theme.AccentStyle.Bold() : _theme.TextStyle.Bold(),
                _ => _theme.TextStyle,
            };
            if (part == Part.Data)
            {
                ColumnSpec spec = _columns[column];
                if (spec.Tone != Tone.Default) style = spec.Tone.Style(_theme);
                if (spec.Style is { } look) style = look.Over(style);
                if (entry is { Tone: not Tone.Default }) style = entry.Tone.Style(_theme);
            }

            if (cell.Meaning != Tone.Default) style = cell.Meaning.Style(_theme);
            return cell.Own is { } own ? own.Over(style) : style;
        }

        private UiStyle HeaderStyle()
        {
            UiColor color = _style.HeaderColor ?? _style.HeaderTone.Color(_theme);
            if (_style.HeaderFill) return RowKit.Filled(color).Bold();
            UiStyle style = UiStyle.Plain.Color(color).Bold();
            return _style.HeaderBand ? style.On(_theme.Surface) : style;
        }

        // -------------------------------------------------------------- painting

        /// <summary>Where the parts stand in the picture, for a grid that marks some of them.</summary>
        public Places Places()
        {
            var rows = new List<int>();
            int y = 0, head = -1;
            foreach (Line line in _lines)
            {
                if (line.Part == Part.Data) rows.Add(y);
                if (line.Part == Part.Header) head = y;
                y += line.Height;
            }

            return new Places(head, rows, _x, _widths, _framed ? 1 : 0);
        }

        public void Paint(ScreenBuffer buffer, int x, int y)
        {
            if (_columns.Count == 0) return;
            if (_list is not null)
            {
                TextLayout.Draw(buffer, x, y, _list, _list.Count);
                return;
            }

            int top = y;
            for (int i = 0; i < _lines.Count; i++)
            {
                Line line = _lines[i];
                if (y >= buffer.Height) break;
                switch (line.Part)
                {
                    case Part.Title:
                        for (int k = 0; k < _above.Count; k++)
                            TextLayout.Draw(buffer, x + Space(_table._titleAlignment, Math.Min(Width, buffer.Width - x) - _above[k].Columns()), y + k, [_above[k]], 1);
                        break;
                    case Part.Rule:
                        PaintRule(buffer, x, y, top, i);
                        break;
                    case Part.Gap:
                        if (!line.First && (_framed && !_style.Cards || _style.ColumnLines)) PaintSides(buffer, x, y, 1, top, line, default);
                        break;
                    default:
                        PaintCells(buffer, x, y, top, line);
                        break;
                }

                y += line.Height;
            }

            TextLayout.Draw(buffer, x + (Width > 1 && !UI.Plain ? 1 : 0), y, _caption, buffer.Height - y);
            if (!UI.Plain && (_style.Ascii || _theme.Glyphs == ThemeGlyphs.Ascii)) Region.ToAscii(buffer, x, top, y - top + _caption.Count);
        }

        /// <summary>The color of a line at this place.</summary>
        private UiStyle Border(int column, int row)
        {
            if (_style.Gradient) return _theme.Gradient.At((column + 2.0 * row) / Math.Max(1, Width - 1 + 2.0 * (Height - 1)));
            return _style.FrameColor is { } color ? color : _theme.BorderStyle;
        }

        /// <summary>True when the row has a line behind this column.</summary>
        private bool HasEdge(int line, int column)
        {
            if (line < 0 || line >= _lines.Count || !_style.ColumnLines) return false;
            Line row = _lines[line];
            if (row.Part == Part.Gap) return !row.First;
            if (row.Cells is null || row.Part == Part.Section) return false;
            int at = 0;
            foreach (TableCell cell in row.Cells)
            {
                at += cell.Columns;
                if (at > column + 1) return at - cell.Columns == column + 1; // inside this cell, or before it
                if (at == column + 1) return true;
            }

            return true; // columns without a cell
        }

        private void PaintRule(ScreenBuffer buffer, int x, int y, int top, int index)
        {
            Line line = _lines[index];
            int right = _edge[^1] + _tail;
            if (_style.Markdown)
            {
                PaintSides(buffer, x, y, 1, top, line, default);
                for (int i = 0; i < _columns.Count; i++)
                {
                    int dashes = _widths[i];
                    string mark = _align[i] switch
                    {
                        TextAlignment.Right => RowKit.Repeat('-', dashes - 1) + ":",
                        TextAlignment.Center => ":" + RowKit.Repeat('-', dashes - 2) + ":",
                        _ => RowKit.Repeat('-', dashes),
                    };
                    buffer.WriteText(x + _x[i], y, mark, _theme.MutedStyle);
                }

                return;
            }

            LineKind outer = _style.Cards ? LineKind.Light : _style.Outer;
            var glyph = new Rune(BoxLines.Horizontal(line.Kind));
            if (_style.Gradient) for (int c = 0; c < right; c++) buffer.WriteCell(x + c, y, glyph, Border(c, y - top));
            else buffer.FillRun(x, y, right, glyph, Border(0, y - top));

            for (int i = 0; i < _columns.Count - 1 && _sep == 1 && _style.ColumnLines; i++)
            {
                LineKind up = HasEdge(index - 1, i) ? _style.Inner : LineKind.None, down = HasEdge(index + 1, i) ? _style.Inner : LineKind.None;
                if (up == LineKind.None && down == LineKind.None) continue;
                buffer.WriteCell(x + _edge[i], y, BoxLines.Joint(up, line.Kind, down, line.Kind), Border(_edge[i], y - top));
            }

            if (_framed && (!_style.Cards || line.First || line.Last))
            {
                LineKind up = line.First ? LineKind.None : outer, down = line.Last ? LineKind.None : outer;
                buffer.WriteCell(x, y, BoxLines.Joint(up, line.Kind, down, LineKind.None, _style.Round), Border(0, y - top));
                buffer.WriteCell(x + right - 1, y, BoxLines.Joint(up, LineKind.None, down, line.Kind, _style.Round), Border(right - 1, y - top));
            }

            if (line.First && !_style.Cards && _title.Count > 0 && _above.Count == 0)
            {
                int start = 2 + Space(_table._titleAlignment, right - 6 - _title.Columns());
                TextLayout.Draw(buffer, x + start, y, [new Row().Put(" ", default).Put(_title).Put(" ", default)], 1);
            }
        }

        /// <summary>The lines at the sides and between the columns, and the background.</summary>
        private void PaintSides(ScreenBuffer buffer, int x, int y, int height, int top, in Line line, UiStyle back)
        {
            int right = _edge[^1] + _tail;
            LineKind outer = _style.Cards ? LineKind.Light : _style.Markdown ? LineKind.Light : _style.Outer;
            for (int k = 0; k < height; k++)
            {
                int row = y + k;
                if (back.Background.Kind != ColorKind.None)
                    buffer.Fill(x + (_framed ? 1 : _lead), row, right - (_framed ? 2 : _lead), 1, new Rune(' '), UiStyle.Plain.On(back.Background));
                if (_style.Markdown)
                {
                    buffer.WriteCell(x, row, '|', _theme.MutedStyle);
                    for (int i = 0; i < _edge.Length; i++)
                        if (i == _edge.Length - 1 || line.Part == Part.Rule || EdgeIn(line, i)) buffer.WriteCell(x + _edge[i], row, '|', _theme.MutedStyle);
                    continue;
                }

                if (_framed && (!_style.Cards || line.Part == Part.Data))
                {
                    char side = BoxLines.Vertical(outer);
                    buffer.WriteCell(x, row, side, Border(0, row - top));
                    buffer.WriteCell(x + right - 1, row, side, Border(right - 1, row - top));
                }

                if (_style.AccentBar && line.Part == Part.Data)
                    buffer.WriteCell(x, row, '▌', UiStyle.Plain.Color(_style.AccentColor ?? (line.Entry is { Tone: not Tone.Default } e ? e.Tone.Color(_theme) : _theme.Accent)));
                if (!_style.ColumnLines || line.Part == Part.Section) continue;
                for (int i = 0; i < _edge.Length - 1; i++)
                    if (EdgeIn(line, i)) buffer.WriteCell(x + _edge[i], row, BoxLines.Vertical(_style.Inner), Border(_edge[i], row - top).On(back.Background));
            }
        }

        private static bool EdgeIn(in Line line, int column)
        {
            if (line.Cells is null) return true;
            int at = 0;
            foreach (TableCell cell in line.Cells)
            {
                at += cell.Columns;
                if (at >= column + 1) return at == column + 1;
            }

            return true;
        }

        private void PaintCells(ScreenBuffer buffer, int x, int y, int top, in Line line)
        {
            UiStyle back = line.Part switch
            {
                Part.Header when _style.HeaderFill || _style.HeaderBand => HeaderStyle(),
                Part.Data when line.Zebra => UiStyle.Plain.On(_style.ZebraColor ?? _theme.Surface),
                _ => default,
            };
            if (_framed || _style.ColumnLines || _style.AccentBar || back.Background.Kind != ColorKind.None)
                PaintSides(buffer, x, y, line.Height, top, line, back);

            TableCell[] cells = line.Cells!;
            for (int i = 0, c = 0; c < cells.Length && i < _columns.Count; c++)
            {
                TableCell cell = cells[c];
                int last = line.Part == Part.Section ? _columns.Count - 1 : Math.Min(_columns.Count, i + cell.Columns) - 1;
                int left = x + _x[i], width = line.Part == Part.Section ? HeadingWidth(cell) : _edge[last] - _pad - _x[i];
                UiStyle style = CellStyle(line.Part, line.Entry, i, cell);
                if (cell.Own is { Background.Kind: not ColorKind.None } own)
                    buffer.Fill(left - _pad, y, width + 2 * _pad, line.Height, new Rune(' '), UiStyle.Plain.On(own.Background));
                else if (style.Background.Kind == ColorKind.None && back.Background.Kind != ColorKind.None) style = style.On(back.Background);

                TextAlignment align = cell.Alignment ?? (line.Part == Part.Section ? TextAlignment.Left : _align[i]);
                VerticalPlace place = _columns[i].Place;
                if (line.Wrapped?[c] is { } rows)
                {
                    int start = place switch { VerticalPlace.Middle => (line.Height - rows.Count) / 2, VerticalPlace.Bottom => line.Height - rows.Count, _ => 0 };
                    for (int k = 0; k < rows.Count; k++)
                    {
                        Row row = back.Background.Kind != ColorKind.None ? rows[k].On(back.Background) : rows[k];
                        TextLayout.Draw(buffer, left + Space(align, width - row.Columns()), y + start + k, [row.Cut(width)], 1);
                    }
                }
                else
                {
                    string text = cell.Text;
                    int columns = cell.Natural(_widest);
                    if (columns > width) (text, columns) = (Crop(text, width), width);
                    int start = place switch { VerticalPlace.Middle => (line.Height - 1) / 2, VerticalPlace.Bottom => line.Height - 1, _ => 0 };
                    if (_style.Gradient && line.Part == Part.Header)
                        TextLayout.Draw(buffer, left + Space(align, width - columns), y + start, [RowKit.Paint(text, _theme.Gradient, style, _x[i], Width)], 1);
                    else buffer.WriteText(left + Space(align, width - columns), y + start, text, style);
                }

                i = last + 1;
            }
        }

        private static int Space(TextAlignment align, int free) =>
            free <= 0 ? 0 : align switch { TextAlignment.Right => free, TextAlignment.Center => free / 2, _ => 0 };

        private static string Crop(string text, int width)
        {
            int used = 0, end = 0;
            while (end < text.Length)
            {
                int length = CharacterWidth.NextCluster(text.AsSpan(end), out int columns);
                if (used + columns > width) break;
                used += columns;
                end += length;
            }

            return text[..end];
        }

        // -------------------------------------------------------------- the narrow form

        /// <summary>Every row as a list "name value", for windows that are too narrow for columns.</summary>
        private List<Row> List(int width, List<StyledLine> notes)
        {
            var rows = new List<Row>();
            if (_table._title is { } title) rows.AddRange(title.Layout(width, _theme.HeadingStyle));
            int names = 0;
            if (_table.HasHeader && width >= 12) _columns.ForEach(c => names = Math.Min(width / 2, Math.Max(names, c.Header.Measure(width).Width)));
            Row rule = RowKit.Of(RowKit.Repeat('─', width), _theme.BorderStyle);

            void Add(Part part, TableCell[] cells, Entry? entry)
            {
                for (int i = 0, c = 0; c < cells.Length && i < _columns.Count; i += cells[c++].Columns)
                {
                    if (part == Part.Footer && cells[c].Block is null && cells[c].Text.Length == 0) continue;
                    int indent = names > 0 ? names + 2 : 0;
                    List<Row> value = Content(cells[c], width - indent, CellStyle(part, entry, i, cells[c]), Overflow.Wrap);
                    for (int k = 0; k < value.Count; k++)
                    {
                        Row line = k == 0 && names > 0 ? _columns[i].Header.Row(_theme, _theme.MutedStyle).Cut(names) : [];
                        rows.Add(line.Pad(indent).Put(value[k]));
                    }
                }
            }

            bool open = rows.Count > 0;
            foreach (Entry row in _rows)
            {
                if (row.Kind == RowKind.Line) continue;
                if (open) rows.Add(rule);
                open = row.Kind == RowKind.Data;
                if (row.Kind == RowKind.Section) rows.AddRange(Content(row.Cells[0], width, _theme.HeadingStyle, Overflow.Wrap));
                else Add(Part.Data, row.Cells, row);
            }

            if (_rows.Count == 0) rows.Add(RowKit.Of(string.Join(", ", _columns.ConvertAll(c => c.Header.PlainText)), _theme.MutedStyle).Cut(width));
            if (_footer is not null)
            {
                rows.Add(rule);
                Add(Part.Footer, _footer, null);
            }

            foreach (StyledLine note in notes) rows.AddRange(note.Layout(width, _theme.MutedStyle));
            bool ascii = _style.Ascii || _theme.Glyphs == ThemeGlyphs.Ascii;
            rows = rows.ConvertAll(row => ascii ? RowKit.ToAscii(row.Cut(width)) : row.Cut(width));
            return UI.Plain ? PlainRows.Within(rows, width) : rows;
        }
    }

    private Plan Arrange(int width) => new(this, width);
}
