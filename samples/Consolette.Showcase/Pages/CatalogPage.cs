using Consolette.Rendering;
using Consolette.Showcase.Catalog;
using Consolette.Style;
using Consolette.Theming;

namespace Consolette.Showcase;

/// <summary>
/// Catalog-driven showcase page. One instance per component. Renders the
/// example list on the left and the live preview of the selected example on
/// the right. Interactive keys: ←/→ (example), ↑/↓ (example), t (theme),
/// c (code — full width, replacing the preview), Esc (back to the menu).
/// Static batch mode (--page &lt;component&gt;) prints the first example.
/// </summary>
public sealed class CatalogPage : ShowcasePage
{
    private const int FrameMs = 250; // one animation frame every 250 ms

    private readonly string _component;
    private readonly IReadOnlyList<Example> _examples;
    private int _exampleIndex;
    private int _themeIndex;
    private bool _showCode;
    private int _listScroll;
    private int _codeScroll;
    private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();

    public CatalogPage(string component)
    {
        _component = component;
        _examples = Consolette.Showcase.Catalog.Catalog.ForComponent(component);
        int found = -1;
        for (int i = 0; i < ThemeNames.All.Count; i++)
        {
            if (ReferenceEquals(ThemeNames.All[i].Theme, ThemeManager.Current)) { found = i; break; }
        }
        _themeIndex = Math.Max(0, found);
    }

    public override string Name => _component.ToLowerInvariant();
    public override string Title => _component;
    public override string Description => $"{_examples.Count} examples — {string.Join(", ", _examples.Take(4).Select(e => e.Name))}{(_examples.Count > 4 ? ", …" : string.Empty)}";

    /// <summary>The theme currently selected for this page (not global).</summary>
    private UiTheme CurrentTheme => ThemeNames.All[_themeIndex].Theme;

    /// <summary>Advances to the next example (wraps).</summary>
    public void NextExample() => SelectExample((_exampleIndex + 1) % _examples.Count);

    /// <summary>Goes to the previous example (wraps).</summary>
    public void PrevExample() => SelectExample((_exampleIndex - 1 + _examples.Count) % _examples.Count);

    private void SelectExample(int index)
    {
        _exampleIndex = index;
        _codeScroll = 0;
    }

    /// <summary>Cycles to the next theme.</summary>
    public void NextTheme() => _themeIndex = (_themeIndex + 1) % ThemeNames.All.Count;

    /// <summary>Toggles the code pane.</summary>
    public void ToggleCode() => _showCode = !_showCode;

    /// <summary>
    /// True while the selected example is an animation (it has Frames): the app
    /// redraws such pages without a key press so the frames play.
    /// </summary>
    public override bool IsAnimated => _examples[_exampleIndex].Frames is not null;

    /// <summary>
    /// Interactive keys. Esc (back to the menu) is handled by the app.
    /// </summary>
    public override void HandleKey(ConsoleKeyInfo key)
    {
        switch (key.Key)
        {
            case ConsoleKey.LeftArrow:
            case ConsoleKey.UpArrow:
                if (_showCode) { ScrollCode(-1); break; }
                PrevExample();
                break;
            case ConsoleKey.RightArrow:
            case ConsoleKey.DownArrow:
                if (_showCode) { ScrollCode(1); break; }
                NextExample();
                break;
            case ConsoleKey.T:
                NextTheme();
                break;
            case ConsoleKey.C:
                ToggleCode();
                break;
        }
    }

    /// <summary>Scrolls the code view by <paramref name="delta"/> lines.</summary>
    private void ScrollCode(int delta)
    {
        _codeScroll = Math.Max(0, _codeScroll + delta);
    }

    public override void Render(ScreenBuffer buffer, PageInput input)
    {
        UiTheme t = CurrentTheme;
        int width = buffer.Width;
        int height = buffer.Height;

        // Header: component + example name + theme.
        buffer.WriteText(1, 0, _component, t.HeadingStyle);
        string exampleLabel = $"{_exampleIndex + 1}/{_examples.Count}  {_examples[_exampleIndex].Name}";
        buffer.WriteText(1, 1, exampleLabel, t.AccentStyle);
        string themeLabel = $"theme: {ThemeNames.NameOf(t)} (t)";
        if (width > themeLabel.Length + 40)
            buffer.WriteText(width - themeLabel.Length - 1, 0, themeLabel, t.MutedStyle);

        int listWidth = Math.Min(42, Math.Max(24, width / 3));
        int previewX = listWidth + 1;
        int previewWidth = width - previewX - 1;

        // Left: example list, scrolled so the selected example is always
        // visible (the list is longer than one screen for most components).
        RenderExampleList(buffer, listWidth, t, height);

        Example example = _examples[_exampleIndex];
        if (_showCode)
        {
            // Code view replaces the preview (full right-side width).
            RenderCode(buffer, example, previewX, 2, previewWidth, height - 3, t);
        }
        else
        {
            RenderExamplePreview(buffer, example, previewX, t, height);
            // Description under the preview.
            int descRow = 2 + CurrentExampleBuffer(t, previewWidth).Height + 1;
            if (descRow < height - 1 && previewWidth > 4)
            {
                UI.Line("").Muted(example.Description).RenderComponent(buffer, previewX, descRow, previewWidth, height - 1 - descRow);
            }
        }

        // Footer: key hints.
        if (height > 3)
        {
            string hints = IsAnimated
                ? "←/→ example  t theme  c code  (playing)"
                : "←/→ example  t theme  c code  Esc back";
            if (hints.Length > width - 2) hints = hints[..(width - 2)];
            buffer.WriteText(1, height - 1, hints, t.MutedStyle.WithDim());
        }
    }

    private void RenderExampleList(ScreenBuffer buffer, int listWidth, UiTheme t, int height)
    {
        buffer.WriteText(1, 2, "examples", t.MutedStyle);
        int firstRow = 3;
        int lastRow = Math.Max(firstRow + 1, height - 2); // keep the hint line clear
        int rows = lastRow - firstRow;
        if (rows <= 0) rows = 1;

        // Keep the selection inside the visible window (24 examples do not fit
        // in 21 rows — the list scrolls).
        if (_exampleIndex < _listScroll) _listScroll = _exampleIndex;
        if (_exampleIndex >= _listScroll + rows) _listScroll = _exampleIndex - rows + 1;

        for (int i = _listScroll; i < _examples.Count && i < _listScroll + rows; i++)
        {
            bool selected = i == _exampleIndex;
            string marker = selected ? "▸ " : "  ";
            string text = marker + _examples[i].Name;
            if (text.Length > listWidth - 1) text = text[..(listWidth - 1)];
            buffer.WriteText(1, firstRow + (i - _listScroll), text, selected ? t.AccentStyle.WithBold(true) : t.TextStyle);
        }
    }

    private void RenderExamplePreview(ScreenBuffer buffer, Example example, int previewX, UiTheme t, int height)
    {
        ScreenBuffer exampleBuffer = CurrentExampleBuffer(t, buffer.Width - previewX - 1);

        // Clear the preview area first so an old, larger example never leaves
        // cells behind (nothing clears the area otherwise).
        int clearH = Math.Min(exampleBuffer.Height, height - 3);
        for (int y = 0; y < clearH; y++)
        {
            int row = 2 + y;
            if (row >= height - 1) break;
            for (int x = 0; x < exampleBuffer.Width; x++)
            {
                int col = previewX + x;
                if (col >= buffer.Width) break;
                buffer.WriteCell(col, row, ' ', t.TextStyle);
            }
        }

        // Draw the example buffer into the preview area, clipped to it.
        for (int y = 0; y < exampleBuffer.Height; y++)
        {
            int targetY = 2 + y;
            if (targetY >= height - 1) break;
            for (int x = 0; x < exampleBuffer.Width; x++)
            {
                int targetX = previewX + x;
                if (targetX >= buffer.Width) break;
                Cell cell = exampleBuffer.ReadCell(x, y);
                buffer.WriteCell(targetX, targetY, cell.Rune, cell.Style);
            }
        }
    }

    /// <summary>
    /// The buffer to draw now: the selected example, advanced to the current
    /// animation frame when the example has Frames. The frame index advances
    /// on a wall-clock schedule so it plays at a steady rate.
    /// </summary>
    private ScreenBuffer CurrentExampleBuffer(UiTheme t, int width)
    {
        Example example = _examples[_exampleIndex];
        if (example.Frames is null)
            return example.Draw(t, width);

        IReadOnlyList<ScreenBuffer> frames = example.Frames(t);
        if (frames.Count == 0)
            return example.Draw(t, width);

        long now = _clock.ElapsedMilliseconds;
        return frames[(int)((now / FrameMs) % frames.Count)];
    }

    /// <summary>
    /// The source of the example: the Code string when set, otherwise the old
    /// source marker. Lines are kept whole (no cut in the middle of a word) and
    /// the code scrolls with the arrow keys when it is taller than the area.
    /// </summary>
    private void RenderCode(ScreenBuffer buffer, Example example, int x, int y, int width, int height, UiTheme t)
    {
        string? code = example.Code.Length > 0 ? example.Code : ExampleSource.Get(example);
        if (string.IsNullOrEmpty(code))
        {
            buffer.WriteText(x, y, "(no source marker)", t.MutedStyle.WithDim());
            return;
        }

        string[] lines = code.Replace("\r\n", "\n").Split('\n');
        int visible = Math.Max(1, height - 1);
        if (_codeScroll > lines.Length - visible) _codeScroll = Math.Max(0, lines.Length - visible);

        for (int row = 0; row < visible; row++)
        {
            int lineIndex = _codeScroll + row;
            if (lineIndex >= lines.Length) break;
            DrawCodeLine(buffer, x, y + row, lines[lineIndex], width, t);
        }

        // Hint that the code scrolls when it is taller than the area.
        if (lines.Length > visible)
        {
            string hint = $"↑/↓ scroll {_codeScroll + 1}-{Math.Min(lines.Length, _codeScroll + visible)}/{lines.Length}";
            if (hint.Length <= width) buffer.WriteText(x, y + visible, hint, t.MutedStyle.WithDim());
        }
    }

    /// <summary>
    /// Writes one line of code with simple colors: strings in green, comments in
    /// gray, keywords in the accent color. A line longer than the area is
    /// shortened, never cut in the middle of a word.
    /// </summary>
    private static void DrawCodeLine(ScreenBuffer buffer, int x, int y, string line, int width, UiTheme t)
    {
        if (line.Length == 0) return;

        int col = x;
        int i = 0;
        while (i < line.Length && col < x + width)
        {
            // Comments: the rest of the line in gray.
            if (i + 1 < line.Length && line[i] == '/' && line[i + 1] == '/')
            {
                WriteClipped(buffer, ref col, y, line[i..], x + width, t.MutedStyle.WithDim());
                break;
            }

            // Strings: from a quote to the next quote, in green.
            if (line[i] == '"')
            {
                int end = line.IndexOf('"', i + 1);
                int length = end < 0 ? line.Length - i : end + 1 - i;
                WriteClipped(buffer, ref col, y, line.Substring(i, length), x + width, UiStyle.Plain.WithForeground(t.Success));
                i += length;
                continue;
            }

            // Keywords: identifiers that match a C# keyword, in the accent color.
            if (char.IsLetter(line[i]))
            {
                int start = i;
                while (i < line.Length && (char.IsLetterOrDigit(line[i]) || line[i] == '_')) i++;
                string word = line[start..i];
                UiStyle style = Keywords.Contains(word) ? t.AccentStyle.WithBold() : t.TextStyle;
                WriteClipped(buffer, ref col, y, word, x + width, style);
                continue;
            }

            WriteClipped(buffer, ref col, y, line[i].ToString(), x + width, t.TextStyle);
            i++;
        }
    }

    private static readonly HashSet<string> Keywords = new()
    {
        "var", "new", "return", "public", "private", "static", "class", "using", "namespace",
        "if", "else", "for", "foreach", "while", "do", "switch", "case", "break", "continue",
        "null", "true", "false", "this", "base", "async", "await", "task", "string", "int",
        "bool", "double", "float", "decimal", "void", "try", "catch", "finally", "throw",
    };

    /// <summary>Writes text at <paramref name="col"/>, never past <paramref name="limit"/>, and advances <paramref name="col"/>.</summary>
    private static void WriteClipped(ScreenBuffer buffer, ref int col, int y, string text, int limit, UiStyle style)
    {
        int space = limit - col;
        if (space <= 0) return;
        if (text.Length > space) text = text[..space];
        buffer.WriteText(col, y, text, style);
        col += text.Length;
    }
}
