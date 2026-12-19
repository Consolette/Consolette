using System.Text;
using Consolette.Rendering;

namespace Consolette;

/// <summary>Draws the plan of a <see cref="FlowChart"/>: first the lines, then the boxes over them.</summary>
internal sealed class FlowPainter(FlowChartStyle style, UiTheme theme)
{
    /// <summary>A cell with lines: how each of the four sides is connected.</summary>
    private struct Joint
    {
        public LineKind Up, Right, Down, Left;
        public UiStyle Style;
    }

    private FlowPlan _plan = null!;
    private Joint[] _lines = [];
    private ScreenBuffer _buffer = null!;

    public List<Row> Draw(FlowPlan plan)
    {
        _plan = plan;
        _lines = new Joint[plan.Width * plan.Height];
        _buffer = ScreenBuffer.Create(plan.Width, plan.Height);
        foreach (FlowPlan.Gap gap in plan.Gaps) Lines(gap);
        DrawJoints();
        foreach (FlowPlan.Gap gap in plan.Gaps) Signs(gap);
        foreach (FlowPlan.Spot[] layer in plan.Layers)
            foreach (FlowPlan.Spot spot in layer) Box(spot);
        return RowKit.FromBuffer(_buffer);
    }

    // ------------------------------------------------------------------ colors

    /// <summary>The color of a box: its own tone, else what the shape means, else what the look says.</summary>
    public static UiStyle BoxStyle(FlowBox box, FlowChartStyle style, UiTheme theme, UiStyle normal, double place = 0) =>
        (box.Tone != Tone.Default ? box.Tone.Style(theme) : style.Paint switch
        {
            ChartPaint.Colorful => normal.Color(theme.SeriesColor(box.Index)),
            ChartPaint.Gradient => normal.Color(theme.Gradient.At(place)),
            _ => box.Shape switch
            {
                FlowShape.Decision => theme.WarningStyle,
                FlowShape.End => theme.SuccessStyle,
                FlowShape.Data => theme.InfoStyle,
                _ => normal,
            },
        }).WithBold(false);

    public static UiStyle LabelStyle(FlowLink link, UiTheme theme) => (link.Tone == Tone.Default ? theme.InfoStyle : link.Tone.Style(theme)).WithBold(false);

    private UiStyle LineStyle(FlowLink link) => (link.Tone != Tone.Default ? link.Tone.Style(theme)
        : style.Paint == ChartPaint.Colorful ? BoxStyle(link.From, style, theme, theme.TextStyle) : theme.MutedStyle).WithBold(false);

    private UiStyle ArrowStyle(FlowLink link) => link.Tone == Tone.Default && style.Paint != ChartPaint.Colorful ? theme.AccentStyle.WithBold(false) : LineStyle(link);

    private double PlaceOf(FlowPlan.Spot spot) => _plan.Layers.Count < 2 ? 0 : (double)spot.Node.Layer / (_plan.Layers.Count - 1);

    // ------------------------------------------------------------------ lines

    private (int X, int Y) At(int along, int over)
    {
        if (_plan.Backwards) along = (_plan.Across ? _plan.Width : _plan.Height) - 1 - along;
        return _plan.Across ? (along, over) : (over, along);
    }

    private ref Joint Cell(int along, int over)
    {
        (int x, int y) = At(along, over);
        return ref _lines[y * _plan.Width + x];
    }

    private LineKind Kind(FlowLink link) => link.Line == LineKind.Light ? style.Line : link.Line;

    private void Lines(FlowPlan.Gap gap)
    {
        foreach (FlowPlan.Net net in gap.Nets)
            if (net.Track >= 0) Track(gap, net);
        foreach (FlowPlan.Net net in gap.Nets)
        {
            FlowPlan.Way first = net.Ways[0];
            (UiStyle color, LineKind kind) = (LineStyle(first.Leg.Link), Kind(first.Leg.Link));
            foreach (FlowPlan.Way way in net.Ways)
                if (LineStyle(way.Leg.Link) != color) color = theme.MutedStyle; // the part that all of them share
            int turn = net.Track < 0 ? -1 : gap.Start + gap.FirstTrack + net.Track * _plan.TrackStep;
            int from = net.Top.Along + (net.Top.Node.Box is null ? 0 : net.Top.AlongSize);
            if (net.Track < 0) Along(gap, net, from, gap.Start + gap.Size, first.To, color, kind, false, false);
            else
            {
                Along(gap, net, from, turn, net.From, color, kind, false, true);
                foreach (FlowPlan.Way way in net.Ways) Along(gap, net, turn, gap.Start + gap.Size, way.To, LineStyle(way.Leg.Link), Kind(way.Leg.Link), true, false);
            }
        }
    }

    /// <summary>A line in the direction of the arrows. Where it only passes another line, that one is interrupted.</summary>
    private void Along(FlowPlan.Gap gap, FlowPlan.Net net, int from, int to, int over, UiStyle color, LineKind kind, bool startsInside, bool endsInside)
    {
        for (int at = from; at < to || (endsInside && at == to); at++)
        {
            ref Joint cell = ref Cell(at, over);
            bool turn = (startsInside && at == from) || (endsInside && at == to);
            if (!turn && IsForeign(gap, net, at, over)) cell = default;
            bool back = !(startsInside && at == from), forth = !(endsInside && at == to);
            if (_plan.Backwards) (back, forth) = (forth, back);
            if (_plan.Across)
            {
                if (back) cell.Left = kind;
                if (forth) cell.Right = kind;
            }
            else
            {
                if (back) cell.Up = kind;
                if (forth) cell.Down = kind;
            }

            cell.Style = color;
        }
    }

    /// <summary>True when another net that has nothing to do with this one turns in this cell.</summary>
    private bool IsForeign(FlowPlan.Gap gap, FlowPlan.Net net, int along, int over)
    {
        int track = along - gap.Start - gap.FirstTrack;
        if (track < 0 || track % _plan.TrackStep != 0) return false;
        track /= _plan.TrackStep;
        foreach (FlowPlan.Net other in gap.Nets)
        {
            if (other == net || other.Track != track) continue;
            (int low, int high) = other.Span();
            if (over < low || over > high) continue;
            return !other.Ways.Exists(way => way.To == over);
        }

        return false;
    }

    private void Track(FlowPlan.Gap gap, FlowPlan.Net net)
    {
        int along = gap.Start + gap.FirstTrack + net.Track * _plan.TrackStep, from = net.From;
        // The farthest line first, so that every part has the color of the last line that uses it alone.
        foreach (FlowPlan.Way way in net.Ways.OrderByDescending(way => Math.Abs(way.To - from)))
        {
            int step = Math.Sign(way.To - from);
            UiStyle color = net.Ways.Exists(other => other != way && Math.Sign(other.To - from) == step && LineStyle(other.Leg.Link) != LineStyle(way.Leg.Link) && Math.Abs(other.To - from) > Math.Abs(way.To - from))
                ? theme.MutedStyle : LineStyle(way.Leg.Link);
            LineKind kind = Kind(way.Leg.Link);
            for (int over = from; over != way.To; over += step)
            {
                Connect(ref Cell(along, over), step, kind, color);
                Connect(ref Cell(along, over + step), -step, kind, color);
            }
        }
    }

    private void Connect(ref Joint cell, int step, LineKind kind, UiStyle color)
    {
        if (_plan.Across && step > 0) cell.Down = kind;
        else if (_plan.Across) cell.Up = kind;
        else if (step > 0) cell.Right = kind;
        else cell.Left = kind;
        cell.Style = color;
    }

    private void DrawJoints()
    {
        for (int i = 0; i < _lines.Length; i++)
        {
            Joint cell = _lines[i];
            if ((cell.Up | cell.Right | cell.Down | cell.Left) == LineKind.None) continue;
            char glyph = cell.Up == LineKind.None && cell.Down == LineKind.None ? BoxLines.Horizontal(cell.Left == LineKind.None ? cell.Right : cell.Left)
                : cell.Left == LineKind.None && cell.Right == LineKind.None ? BoxLines.Vertical(cell.Up == LineKind.None ? cell.Down : cell.Up)
                : BoxLines.Joint(cell.Up, cell.Right, cell.Down, cell.Left, style.Round);
            _buffer.WriteCell(i % _plan.Width, i / _plan.Width, glyph, cell.Style);
        }
    }

    // ------------------------------------------------------------------ arrows and texts on the lines

    private void Signs(FlowPlan.Gap gap)
    {
        int last = gap.Start + gap.Size - 1;
        foreach (FlowPlan.Net net in gap.Nets)
        {
            if (net.Arrow) Arrow(net.Top.Along + net.Top.AlongSize, net.From, forward: false, net.Ways[0].Leg.Link);
            foreach (FlowPlan.Way way in net.Ways)
            {
                FlowLeg leg = way.Leg;
                if (leg.ArrowAtEnd) Arrow(last, way.To, forward: true, leg.Link);
                if (leg.Label.Length == 0) continue;
                int width = CharacterWidth.Width(leg.Label);
                (int x, int y) = At(gap.Start + gap.Text, way.To);
                if (!_plan.Across) x -= width / 2;
                else if (_plan.Backwards) x -= width + 1;
                _buffer.WriteText(Math.Max(0, x), y, _plan.Across ? $" {leg.Label} " : leg.Label, LabelStyle(leg.Link, theme));
            }
        }
    }

    private void Arrow(int along, int over, bool forward, FlowLink link)
    {
        (int x, int y) = At(along, over);
        forward ^= _plan.Backwards;
        _buffer.WriteCell(x, y, style.Arrows[_plan.Across ? forward ? 0 : 2 : forward ? 1 : 3], ArrowStyle(link));
    }

    // ------------------------------------------------------------------ boxes

    private void Box(FlowPlan.Spot spot)
    {
        if (spot.Node.Box is not { } box) return;
        (int x, int y) = At(spot.Along, spot.Over);
        (int width, int height) = _plan.Across ? (spot.AlongSize, spot.OverSize) : (spot.OverSize, spot.AlongSize);
        if (_plan.Backwards && _plan.Across) x -= width - 1;
        else if (_plan.Backwards) y -= height - 1;

        UiStyle edge = BoxStyle(box, style, theme, theme.AccentStyle, PlaceOf(spot));
        UiStyle text = theme.TextStyle.Bold();
        FlowSpace space = style.Space;
        if (style.Filled)
        {
            text = RowKit.Filled(edge.Foreground).Bold();
            for (int row = 0; row < height; row++)
            {
                bool top = row < space.Rows, end = row >= height - space.Rows;
                _buffer.FillRun(x, y + row, width, new Rune(top ? '▄' : end ? '▀' : ' '), top || end ? edge : text);
            }
        }
        else if (style.Frame != LineKind.None) Frame(x, y, width, height, edge);
        else
        {
            text = edge.Bold();
            for (int row = 0; row < height; row++)
            {
                _buffer.FillRun(x, y + row, width, new Rune(' '), default);
                _buffer.WriteCell(x, y + row, '▌', edge); // it holds the rows of a box together that has several lines
            }
        }

        int first = y + (height - spot.Lines.Length) / 2;
        for (int i = 0; i < spot.Lines.Length; i++)
        {
            int free = width - 2 * (space.Side + space.Pad) - CharacterWidth.Width(spot.Lines[i]);
            _buffer.WriteText(x + space.Side + space.Pad + free / 2, first + i, spot.Lines[i], text);
        }
    }

    private void Frame(int x, int y, int width, int height, UiStyle color)
    {
        LineKind kind = style.Frame;
        (int right, int bottom) = (x + width - 1, y + height - 1);
        for (int row = y + 1; row < bottom; row++)
        {
            _buffer.FillRun(x + 1, row, width - 2, new Rune(' '), default);
            Side(x, row);
            Side(right, row);
        }

        for (int column = x + 1; column < right; column++)
        {
            Edge(column, y);
            Edge(column, bottom);
        }

        bool round = style.Round;
        Corner(x, y, BoxLines.Joint(LineKind.None, kind, kind, LineKind.None, round));
        Corner(right, y, BoxLines.Joint(LineKind.None, LineKind.None, kind, kind, round));
        Corner(x, bottom, BoxLines.Joint(kind, kind, LineKind.None, LineKind.None, round));
        Corner(right, bottom, BoxLines.Joint(kind, LineKind.None, LineKind.None, kind, round));

        // Where a line leaves the box it is part of the frame. An arrow that points to the box is not.
        void Side(int column, int row)
        {
            LineKind left = column == x && !Is(column - 1, row, 0) ? Line(column - 1, row).Right : LineKind.None;
            LineKind other = column == right && !Is(column + 1, row, 2) ? Line(column + 1, row).Left : LineKind.None;
            Corner(column, row, left == LineKind.None && other == LineKind.None ? BoxLines.Vertical(kind) : BoxLines.Joint(kind, other, kind, left));
        }

        void Edge(int column, int row)
        {
            LineKind up = row == y && !Is(column, row - 1, 1) ? Line(column, row - 1).Down : LineKind.None;
            LineKind down = row == bottom && !Is(column, row + 1, 3) ? Line(column, row + 1).Up : LineKind.None;
            Corner(column, row, up == LineKind.None && down == LineKind.None ? BoxLines.Horizontal(kind) : BoxLines.Joint(up, kind, down, kind));
        }

        void Corner(int column, int row, char glyph) => _buffer.WriteCell(column, row, glyph, color);
    }

    private Joint Line(int x, int y) => x < 0 || y < 0 || x >= _plan.Width || y >= _plan.Height ? default : _lines[y * _plan.Width + x];

    /// <summary>True when the cell is the arrow that points in this direction.</summary>
    private bool Is(int x, int y, int arrow) => x >= 0 && y >= 0 && x < _plan.Width && y < _plan.Height && _buffer.ReadCell(x, y).Rune.Value == style.Arrows[arrow];
}
