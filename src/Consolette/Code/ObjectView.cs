using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Consolette;

/// <summary>
/// Any object with everything in it: <c>new ObjectView(order).Hide("Password").Print()</c>. Lists, dictionaries, dates and
/// objects in objects are shown; an object that contains itself is marked with ↺. It is read when it is drawn.
/// </summary>
public sealed class ObjectView : UiBlock<ObjectView>
{
    private readonly Func<int, int, HashSet<string>, DataNode> _read;
    private readonly HashSet<string> _hidden = new(StringComparer.OrdinalIgnoreCase);
    private ObjectStyle _style = ObjectStyles.Tree;
    private int _depth = 6, _items = 50;

    /// <summary>Shows the public properties and fields of an object.</summary>
    [RequiresUnreferencedCode(ObjectReader.Why)]
    public ObjectView(object? value) => _read = (depth, items, hidden) => new ObjectReader(depth, items, hidden).Read(value, string.Empty, 0);

    /// <summary>Shows only the first levels. The default is 6.</summary>
    public ObjectView Depth(int levels)
    {
        _depth = Math.Max(1, levels);
        return this;
    }

    /// <summary>Shows only the first items of every list, and how many more there are. The default is 50.</summary>
    public ObjectView MaxItems(int most)
    {
        _items = Math.Max(1, most);
        return this;
    }

    /// <summary>Shows dots instead of the values with these names, on every level: <c>.Hide("Password", "Token")</c>.</summary>
    public ObjectView Hide(params string[] names)
    {
        foreach (string name in names ?? []) _hidden.Add(name);
        return this;
    }

    /// <summary>Applies a preset from <see cref="ObjectStyles"/>.</summary>
    public ObjectView Style(ObjectStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    private protected override bool DrawsTitle => _style.Frame is not null;

    private protected override bool IsAscii => _style.Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme) => CodeText.Fit(width, room => Arrange(room, theme));

    private List<Row> Arrange(int width, UiTheme theme)
    {
        DataNode root = _read(_depth, _items, _hidden);
        PaneStyle? frame = width < 14 ? null : _style.Frame;
        Row title = _style.Frame is null ? [] : TitleRow(theme, theme.HeadingStyle);
        if (frame is not null && title.Count == 0 && root.Children is not null)
        {
            title = RowKit.Of(root.Type, CodePaint.For(theme)[CodePart.Type].Bold()); // the type is the title
            root.Type = string.Empty;
        }

        var data = new DataRows(theme, frame is null ? width : width - 4, json: false) { Dots = CodeText.Dots(theme, _style.Ascii), Guides = _style.Guides, Compact = _style.Compact };
        List<Row> rows = root.Children is { Count: 0 } && !root.Folded
            ? [RowKit.Of(root.Type, CodePaint.For(theme)[CodePart.Type]).Put("  " + (root.IsList ? Said("no items") : Said("no values")), theme.MutedStyle)]
            : data.Of(root, _style.Shape);
        if (frame is null) return title.Count == 0 ? rows : [title, .. rows];
        int needed = Math.Max(RowKit.Widest(rows), title.Count == 0 ? 0 : title.Columns() + 2) + 4;
        return RowKit.Frame(rows, Math.Min(width, needed), frame, null, theme, title);
    }
}
