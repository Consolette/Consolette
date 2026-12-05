using System.Diagnostics;
using Consolette.Rendering;
using Consolette.Showcase.Catalog;
using Consolette.Text;
using Consolette.Theming;

namespace Consolette.Showcase;

/// <summary>
/// The page of one component: its examples on the left, the chosen one on the right, as a picture
/// or as code. The picture is drawn by the same call as on the website.
/// </summary>
public sealed class CatalogPage : ShowcasePage
{
    private const int FrameMs = 120;
    private const int Top = 3;

    private readonly string _component;
    private readonly string _name;
    private readonly IReadOnlyList<Example> _examples;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private int _selected;
    private int _theme;
    private bool _showCode;
    private int _firstInList;
    private int _scroll;

    public CatalogPage(string component, int selected = 0, string? name = null)
    {
        _component = component;
        _name = name ?? component.ToLowerInvariant();
        _examples = Catalog.Catalog.ForComponent(component);
        _selected = selected;
        _theme = Math.Max(0, ThemeNames.All.ToList().FindIndex(t => ReferenceEquals(t.Theme, ThemeManager.Current)));
    }

    public override string Name => _name;
    public override string Title => _component;
    public override string Description => $"{_examples.Count} examples: {string.Join(", ", _examples.Take(3).Select(e => e.Name))}…";

    private Example Selected => _examples[_selected];

    /// <summary>The app draws the page again without a key while an animation is shown.</summary>
    public override bool IsAnimated => Selected.Steps is not null && !_showCode;

    public override void HandleKey(ConsoleKeyInfo key)
    {
        switch (key.Key)
        {
            case ConsoleKey.UpArrow when _showCode: _scroll--; break;
            case ConsoleKey.DownArrow when _showCode: _scroll++; break;
            case ConsoleKey.PageUp: _scroll -= 10; break;
            case ConsoleKey.PageDown: _scroll += 10; break;
            case ConsoleKey.LeftArrow or ConsoleKey.UpArrow: Select(_selected - 1); break;
            case ConsoleKey.RightArrow or ConsoleKey.DownArrow: Select(_selected + 1); break;
            case ConsoleKey.Home: Select(0); break;
            case ConsoleKey.End: Select(_examples.Count - 1); break;
            case ConsoleKey.T: _theme = (_theme + 1) % ThemeNames.All.Count; break;
            case ConsoleKey.C: _showCode = !_showCode; _scroll = 0; break;
        }
    }

    private void Select(int index)
    {
        _selected = (index + _examples.Count) % _examples.Count;
        _scroll = 0;
    }

    public override void Render(ScreenBuffer buffer, PageInput input)
    {
        (string themeName, UiTheme theme) = ThemeNames.All[_theme];
        using var scope = ThemeManager.Use(theme);
        int width = buffer.Width, height = buffer.Height;

        // A narrow window has no room for the list: the example gets all of it, the arrows still work.
        int listWidth = width < 60 ? 0 : Math.Clamp(_examples.Max(e => CharacterWidth.Width(e.Name)) + 4, 18, width / 3);
        int x = listWidth == 0 ? 1 : listWidth + 2;
        int room = width - x - 1;

        string themeLabel = "theme: " + themeName;
        UI.Line().Accent(_component).Muted($"  {_selected + 1} of {_examples.Count}").RenderComponent(buffer, 1, 0, width - 2, 1);
        if (width > themeLabel.Length + 40) buffer.WriteText(width - themeLabel.Length - 1, 0, themeLabel, theme.MutedStyle);
        if (listWidth > 0) DrawList(buffer, listWidth, height, theme);

        UI.Line().Bold(Selected.Name).Muted("  " + Selected.Description).RenderComponent(buffer, x, 1, room, 1);
        DrawScrolled(buffer, _showCode ? DrawCode(theme, room) : Picture(theme, room), x, height);

        WriteHints(buffer, _showCode ? "Esc back  ←/→ example  ↑/↓ scroll  c picture  t theme  q quit" : "Esc back  ←/→ example  c code  t theme  q quit");
    }

    private void DrawList(ScreenBuffer buffer, int listWidth, int height, UiTheme theme)
    {
        int rows = Math.Max(1, height - Top - 1);
        _firstInList = Math.Clamp(_firstInList, _selected - rows + 1, _selected);
        for (int i = 0; i < rows && _firstInList + i < _examples.Count; i++)
        {
            bool selected = _firstInList + i == _selected;
            string mark = selected ? "▸ " : "  ";
            var line = selected ? UI.Line().Accent(mark + _examples[_firstInList + i].Name) : UI.Line(mark + _examples[_firstInList + i].Name);
            line.RenderComponent(buffer, 1, Top + i, listWidth - 1, 1);
        }
    }

    /// <summary>The picture of now: an animation shows one frame after the other.</summary>
    private ScreenBuffer Picture(UiTheme theme, int width)
    {
        IReadOnlyList<ScreenBuffer> frames = Selected.DrawFrames(theme, width);
        return frames[(int)(_clock.ElapsedMilliseconds / FrameMs % frames.Count)];
    }

    /// <summary>Draws the part that fits and says how much more there is.</summary>
    private void DrawScrolled(ScreenBuffer buffer, ScreenBuffer content, int x, int height)
    {
        int rows = Math.Max(1, height - Top - 1);
        bool more = content.Height > rows;
        if (more) rows = Math.Max(1, rows - 1);
        _scroll = Math.Clamp(_scroll, 0, Math.Max(0, content.Height - rows));
        for (int y = 0; y < rows && _scroll + y < content.Height; y++)
        {
            for (int column = 0; column < content.Width; column++)
            {
                Cell cell = content.ReadCell(column, _scroll + y);
                if (!cell.IsEmpty) buffer.WriteCell(x + column, Top + y, cell.Rune, cell.Style, cell.IsContinuation);
            }
        }

        if (more)
        {
            string place = $"rows {_scroll + 1} to {_scroll + rows} of {content.Height}, PgUp and PgDn";
            UI.Line().Muted(place).RenderComponent(buffer, x, Top + rows, buffer.Width - x - 1, 1);
        }
    }

    private ScreenBuffer DrawCode(UiTheme theme, int width)
    {
        string[] lines = Selected.Code.Split('\n');
        var code = ScreenBuffer.Create(width, lines.Length);
        for (int y = 0; y < lines.Length; y++) DrawCodeLine(code, y, lines[y], theme);
        return code;
    }

    private static void DrawCodeLine(ScreenBuffer buffer, int y, string line, UiTheme theme)
    {
        int column = 0;
        foreach (System.Text.RegularExpressions.Match part in CodeParts.Matches(line))
        {
            string text = part.Value;
            var style = text.StartsWith("//", StringComparison.Ordinal) ? theme.MutedStyle
                : text[0] is '"' or '$' ? theme.SuccessStyle
                : Keywords.Contains(text) ? theme.AccentStyle
                : theme.TextStyle;
            buffer.WriteText(column, y, text, style);
            column += CharacterWidth.Width(text);
        }
    }

    private static readonly System.Text.RegularExpressions.Regex CodeParts = new("""//.*|\$?"(\\.|[^"\\])*"|\w+|\s+|.""");

    private static readonly HashSet<string> Keywords =
    [
        "var", "new", "return", "using", "if", "else", "for", "foreach", "in", "while", "null", "true", "false",
        "await", "string", "int", "bool", "double", "void",
    ];
}
