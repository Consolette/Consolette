using Consolette.Rendering;
using Consolette.Showcase.Catalog;
using Consolette.Style;
using Consolette.Theming;

namespace Consolette.Showcase;

/// <summary>
/// Catalog-driven showcase page. One instance per component. Renders the
/// example list on the left and the live preview of the selected example on
/// the right. Interactive keys: ←/→ (example), ↑/↓ (example), t (theme),
/// c (code), Esc (back to the menu). Static batch mode (--page &lt;component&gt;)
/// prints the first example.
/// </summary>
public sealed class CatalogPage : ShowcasePage
{
    private readonly string _component;
    private readonly IReadOnlyList<Example> _examples;
    private int _exampleIndex;
    private int _themeIndex;
    private bool _showCode;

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
    public void NextExample() => _exampleIndex = (_exampleIndex + 1) % _examples.Count;

    /// <summary>Goes to the previous example (wraps).</summary>
    public void PrevExample() => _exampleIndex = (_exampleIndex - 1 + _examples.Count) % _examples.Count;

    /// <summary>Cycles to the next theme.</summary>
    public void NextTheme() => _themeIndex = (_themeIndex + 1) % ThemeNames.All.Count;

    /// <summary>Toggles the code pane.</summary>
    public void ToggleCode() => _showCode = !_showCode;

    /// <summary>
    /// Interactive keys. Esc (back to the menu) is handled by the app.
    /// </summary>
    public override void HandleKey(ConsoleKeyInfo key)
    {
        switch (key.Key)
        {
            case ConsoleKey.LeftArrow:
            case ConsoleKey.UpArrow:
                PrevExample();
                break;
            case ConsoleKey.RightArrow:
            case ConsoleKey.DownArrow:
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

        // Left: example list.
        int row = 3;
        buffer.WriteText(1, row++, "examples", t.MutedStyle);
        for (int i = 0; i < _examples.Count; i++)
        {
            if (row >= height - 1) break;
            bool selected = i == _exampleIndex;
            string marker = selected ? "▸ " : "  ";
            string text = marker + _examples[i].Name;
            if (text.Length > listWidth - 1) text = text[..(listWidth - 1)];
            buffer.WriteText(1, row, text, selected ? t.AccentStyle.WithBold(true) : t.TextStyle);
            row++;
        }

        // Right: live preview of the selected example.
        Example example = _examples[_exampleIndex];
        ScreenBuffer exampleBuffer = example.Render(t);

        if (_showCode)
        {
            RenderCodePane(buffer, example, 1, 2, listWidth - 1, height - 3, t);
        }

        // Draw the example buffer into the preview area, clipped to it.
        for (int y = 0; y < exampleBuffer.Height; y++)
        {
            int targetY = 2 + y;
            if (targetY >= height - 1) break;
            for (int x = 0; x < exampleBuffer.Width; x++)
            {
                int targetX = previewX + x;
                if (targetX >= width - 1) break;
                Cell cell = exampleBuffer.ReadCell(x, y);
                buffer.WriteCell(targetX, targetY, cell.Rune, cell.Style);
            }
        }

        // Description under the preview.
        int descRow = 2 + exampleBuffer.Height + 1;
        if (descRow < height - 1 && previewWidth > 4)
        {
            string desc = example.Description;
            if (desc.Length > previewWidth) desc = desc[..previewWidth];
            buffer.WriteText(previewX, descRow, desc, t.MutedStyle);
        }

        // Footer: key hints.
        if (height > 3)
        {
            string hints = "←/→ example  t theme  c code  Esc back";
            if (hints.Length > width - 2) hints = hints[..(width - 2)];
            buffer.WriteText(1, height - 1, hints, t.MutedStyle.WithDim());
        }
    }

    private static void RenderCodePane(ScreenBuffer buffer, Example example, int x, int y, int width, int height, UiTheme t)
    {
        buffer.WriteText(x, y, "source", t.MutedStyle);
        string? code = ExampleSource.Get(example);
        if (code is null)
        {
            buffer.WriteText(x, y + 1, "(no source marker)", t.MutedStyle.WithDim());
            return;
        }

        int row = y + 1;
        foreach (string line in code.Split('\n'))
        {
            if (row >= y + height) break;
            string text = line.TrimEnd();
            if (text.Length > width) text = text[..width];
            buffer.WriteText(x, row, text, t.TextStyle);
            row++;
        }
    }
}