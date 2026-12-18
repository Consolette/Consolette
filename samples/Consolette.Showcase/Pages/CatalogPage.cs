using System.Diagnostics;
using Consolette.Rendering;
using Consolette.Showcase.Catalog;

namespace Consolette.Showcase;

/// <summary>
/// The page of one component: its examples on the left, the chosen one on the right with its code.
/// The picture is drawn by the same call as on the website.
/// </summary>
public sealed class CatalogPage(Entry entry, string? name = null, int selected = 0) : ShowcasePage
{
    private const int FrameMs = 120;

    private readonly IReadOnlyList<Example> _examples = entry.Examples;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private int _selected = selected;
    private bool _onlyCode;
    private int _scroll;

    public override string Name { get; } = name ?? entry.Name.ToLowerInvariant().Replace(' ', '-'); // one word, for --page
    public override string Title => entry.Name;
    public override string Description => entry.Blurb;
    public override string Group => entry.Group;

    private Example Selected => _examples[_selected];

    public override bool IsAnimated => Selected.Steps is not null && !_onlyCode;

    public override void HandleKey(ConsoleKeyInfo key)
    {
        switch (key.Key)
        {
            case ConsoleKey.UpArrow when _onlyCode: _scroll--; break;
            case ConsoleKey.DownArrow when _onlyCode: _scroll++; break;
            case ConsoleKey.PageUp: _scroll -= 10; break;
            case ConsoleKey.PageDown: _scroll += 10; break;
            case ConsoleKey.LeftArrow or ConsoleKey.UpArrow: Select(_selected - 1); break;
            case ConsoleKey.RightArrow or ConsoleKey.DownArrow: Select(_selected + 1); break;
            case ConsoleKey.Home: Select(0); break;
            case ConsoleKey.End: Select(_examples.Count - 1); break;
            case ConsoleKey.C: (_onlyCode, _scroll) = (!_onlyCode, 0); break;
        }
    }

    private void Select(int index) => (_selected, _scroll) = ((index + _examples.Count) % _examples.Count, 0);

    public override UiComponent Draw(int width, int height)
    {
        // A narrow window has no room for the list: the example gets all of it, the arrows still work.
        int list = width < 60 ? 0 : Math.Clamp(_examples.Max(e => e.Name.Length) + 4, 18, width / 3);
        int room = width - 2 - (list == 0 ? 0 : list + 1), rows = Math.Max(1, height - 2);

        return new Split("head", "main", "foot").Style(SplitStyles.None)
            .Area("head", head => head.Size(1))
            .Area("main", main => main.Columns("list", "example"))
            .Area("list", area => area.Size(list + 1).Show(list > 0))
            .Area("foot", foot => foot.Size(1))
            .Show("head", new Grid().Columns("*", GridColumn.Auto.Right())
                .Row(UI.Line().Accent(entry.Name).Muted($"  {_selected + 1} of {_examples.Count}").Pad(1), UI.Line().Muted(Look.Name).Pad(1)))
            .Show("list", new Place(List(list, rows - 1)).Pad(1, 1, 0, 0))
            .Show("example", Content(room, rows).Pad(1, 0))
            .Show("foot", _onlyCode
                ? Keys(width, ("Esc", "back"), ("←/→", "example"), ("↑/↓", "scroll"), ("c", "picture"), ("t", "theme"), (":", "go to"), ("q", "quit"))
                : Keys(width, ("Esc", "back"), ("←/→", "example"), ("c", "code"), ("t", "theme"), (":", "go to"), ("q", "quit")))
            .Height(height);
    }

    private Stack List(int width, int rows)
    {
        var list = new Stack();
        int first = Math.Clamp(_selected - rows / 2, 0, Math.Max(0, _examples.Count - rows));
        for (int i = first; i < Math.Min(_examples.Count, first + rows); i++)
            list.Add(ListLine.Of(_examples[i].Name, i == _selected, width));
        return list;
    }

    private Stack Content(int width, int rows)
    {
        var head = UI.Line().Bold(Selected.Name).Muted("  " + Selected.Description);
        rows -= head.Measure(width).Height + 1;
        ScreenBuffer code = Code(Selected, width);
        if (_onlyCode) return new Stack(head, "", Scrolled(code, rows));

        ScreenBuffer picture = Picture(Selected, width);
        // The code stands below the picture when there is room for both.
        return picture.Height + code.Height + 1 <= rows
            ? new Stack(head, "", new BufferView(picture), "", new BufferView(code))
            : new Stack(head, "", Scrolled(picture, rows));
    }

    /// <summary>The part that fits, and how much more there is.</summary>
    private UiComponent Scrolled(ScreenBuffer content, int rows)
    {
        if (content.Height <= rows) return new BufferView(content);
        rows = Math.Max(1, rows - 1);
        _scroll = Math.Clamp(_scroll, 0, content.Height - rows);
        return new BufferView(content, _scroll, rows)
            .Above(UI.Line().Muted($"rows {_scroll + 1} to {_scroll + rows} of {content.Height}, PgUp and PgDn"));
    }

    /// <summary>The first examples that fit, for the menu.</summary>
    public override UiComponent Preview(int width, int height)
    {
        var all = new Stack();
        int free = height;
        foreach (Example example in _examples)
        {
            ScreenBuffer picture = Picture(example, width);
            free -= picture.Height + 2;
            if (free < -1 && free + picture.Height + 2 < height) break; // the first one is always shown
            all.Add(UI.Line().Muted(example.Name)).Add(new BufferView(picture)).Add("");
        }

        return all;
    }

    /// <summary>One example with its code, for the menu.</summary>
    internal UiComponent PreviewOf(Example example, int width, int height) =>
        new Stack(new BufferView(Picture(example, width)), "", new BufferView(Code(example, width)));

    /// <summary>The picture of now: an animation shows one frame after the other.</summary>
    private ScreenBuffer Picture(Example example, int width)
    {
        IReadOnlyList<ScreenBuffer> frames = example.DrawFrames(UI.Theme, width);
        return frames[(int)(_clock.ElapsedMilliseconds / FrameMs % frames.Count)];
    }

    private static ScreenBuffer Code(Example example, int width) => BufferView.Draw(new CodeBlock(example.Code, "csharp").Style(CodeStyles.Plain), width);
}
