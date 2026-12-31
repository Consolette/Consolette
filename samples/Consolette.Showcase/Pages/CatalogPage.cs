using Consolette.Rendering;
using Consolette.Showcase.Catalog;

namespace Consolette.Showcase;

/// <summary>
/// The page of one component: its examples on the left, the chosen one on the right with its code.
/// The picture is drawn by the same call as on the website. Tab goes to the right side, where the component can be tried out.
/// </summary>
public sealed class CatalogPage(Entry entry, string? name = null, int selected = 0) : ShowcasePage
{
    private readonly IReadOnlyList<Example> _examples = entry.Examples;
    private readonly bool _canPlay = PlayPanel.Has(entry.Name);
    private readonly ScrolledView _scroll = new();
    private readonly Dictionary<(string Example, UiTheme Theme, string Language), IReadOnlyList<Step>> _films = [];
    private (TimeProvider Clock, long At)? _began; // when the films of the page began
    private int _selected = selected;
    private bool _onlyCode;
    private PlayPanel? _play; // it stays as it is when the user comes back
    private bool _isPlaying;

    public override string Name { get; } = name ?? entry.Name.ToLowerInvariant().Replace(' ', '-'); // one word, for --page
    public override string Title => entry.Name;
    public override string Description => entry.Blurb;
    public override string Group => entry.Group;

    private Example Selected => _examples[_selected];

    /// <summary>The right side while the user tries the component out, else null.</summary>
    private PlayPanel? Playing => _isPlaying ? _play : null;

    public override bool IsAnimated => Playing?.IsMoving ?? Selected.Steps is not null && !_onlyCode;

    public override bool IsTyping => Playing?.IsTyping ?? false;

    public override bool HasMark => Playing?.HasMark ?? false;

    public override bool HandlesEscape => _isPlaying;

    public override void HandleKey(ConsoleKeyInfo key)
    {
        if (Playing is { } play)
        {
            _isPlaying = play.HandleKey(key);
            return;
        }

        switch (key.Key)
        {
            case ConsoleKey.Tab or ConsoleKey.Enter when _canPlay: Play(); break;
            case ConsoleKey.UpArrow when _onlyCode: _scroll.Row--; break;
            case ConsoleKey.DownArrow when _onlyCode: _scroll.Row++; break;
            case ConsoleKey.PageUp: _scroll.Row -= 10; break;
            case ConsoleKey.PageDown: _scroll.Row += 10; break;
            case ConsoleKey.LeftArrow or ConsoleKey.UpArrow: Select(_selected - 1); break;
            case ConsoleKey.RightArrow or ConsoleKey.DownArrow: Select(_selected + 1); break;
            case ConsoleKey.Home: Select(0); break;
            case ConsoleKey.End: Select(_examples.Count - 1); break;
            case ConsoleKey.C: (_onlyCode, _scroll.Row) = (!_onlyCode, 0); break;
        }
    }

    private void Play()
    {
        _play ??= new PlayPanel(entry.Name, Selected.Name);
        _isPlaying = true;
    }

    private void Select(int index) => (_selected, _scroll.Row, _play, _began) = ((index + _examples.Count) % _examples.Count, 0, null, null);

    public override UiComponent Draw(int width, int height)
    {
        // A narrow window has no room for the list: the example gets all of it, the arrows still work.
        int list = width < 60 ? 0 : Math.Clamp(_examples.Max(e => e.Name.Length) + 4, 18, width / 3);
        if (_isPlaying && width - 3 - list < PlayPanel.WidthBesideList) list = 0;
        int room = width - 2 - (list == 0 ? 0 : list + 1), rows = Math.Max(1, height - 2);

        return new Split("head", "main", "foot").Style(SplitStyles.None)
            .Area("head", head => head.Size(1))
            .Area("main", main => main.Columns("list", "example"))
            .Area("list", area => area.Size(list + 1).Show(list > 0))
            .Area("foot", foot => foot.Size(1))
            .Show("head", new Grid().Columns("*", GridColumn.Auto.Right())
                .Row(UI.Line().Accent(entry.Name).Muted(_isPlaying ? "  try it out" : $"  {_selected + 1} of {_examples.Count}").Pad(1), UI.Line().Muted(Look.Name).Pad(1)))
            .Show("list", new Place(List(list, rows - 1)).Pad(1, 1, 0, 0))
            .Show("example", (Playing?.Draw(room, rows) ?? Content(room, rows)).Pad(1, 0))
            .Show("foot", Keys(width, Playing?.Keys() ?? ListKeys()))
            .Height(height);
    }

    private (string, string)[] ListKeys() =>
    [
        ("Esc", "back"), ("←/→", "example"),
        .. _canPlay ? [("Tab", "try it out")] : Array.Empty<(string, string)>(),
        .. _onlyCode ? [("↑/↓", "scroll"), ("c", "picture")] : new[] { ("c", "code") },
        ("t", "theme"), (":", "go to"), ("q", "quit"),
    ];

    private Stack List(int width, int rows)
    {
        var list = new Stack();
        int first = Math.Clamp(_selected - rows / 2, 0, Math.Max(0, _examples.Count - rows));
        for (int i = first; i < Math.Min(_examples.Count, first + rows); i++)
        {
            int row = i;
            list.Add(ListLine.Of(_examples[i].Name, i == _selected, width).OnClick(() =>
            {
                _isPlaying = false;
                Select(row);
            }));
        }

        return list;
    }

    private Stack Content(int width, int rows)
    {
        var head = UI.Line().Bold(Selected.Name).Muted("  " + Selected.Description);
        rows -= head.Measure(width).Height + 1;
        ScreenBuffer code = Code(Selected, width);
        if (_onlyCode) return new Stack(head, "", _scroll.Show(code, rows));

        ScreenBuffer picture = Picture(Selected, width);
        // The code stands below the picture when there is room for both.
        return picture.Height + code.Height + 1 <= rows
            ? new Stack(head, "", new BufferView(picture), "", new BufferView(code))
            : new Stack(head, "", _scroll.Show(picture, rows));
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

    /// <summary>The picture of now. A film begins with its first picture, and each one stays as long as the film says.</summary>
    private ScreenBuffer Picture(Example example, int width)
    {
        TimeProvider clock = UI.Output.Clock;
        if (_began?.Clock != clock) _began = (clock, clock.GetTimestamp());

        // The page is drawn many times in a second, and to make all pictures of a film is too much work for that.
        var key = (example.Name, UI.Theme, UI.Language);
        if (!_films.TryGetValue(key, out IReadOnlyList<Step>? film)) _films[key] = film = example.Film(UI.Theme);
        return example.Draw(Step.At(film, clock.GetElapsedTime(_began.Value.At)), UI.Theme, width);
    }

    private static ScreenBuffer Code(Example example, int width) => BufferView.Draw(new CodeBlock(example.Code, "csharp").Style(CodeStyles.Plain), width);
}
