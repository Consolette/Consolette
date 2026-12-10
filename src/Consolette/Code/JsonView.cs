using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Consolette;

/// <summary>
/// JSON that people can read: <c>JsonView.From(text).Print()</c>. A text that is not correct JSON is shown with a mark
/// at the place of the mistake. It never throws.
/// </summary>
public sealed class JsonView : UiBlock<JsonView>
{
    private readonly JsonElement? _json;
    private readonly string _text;
    private readonly JsonException? _mistake;
    private readonly HashSet<string> _hidden = new(StringComparer.OrdinalIgnoreCase);
    private JsonStyle _style = JsonStyles.Colored;
    private (DataNode Root, int Depth, int Items, int Hidden)? _read;
    private int _depth = int.MaxValue, _items = int.MaxValue;
    private bool? _numbers, _compact;

    private JsonView(JsonElement? json, string text = "", JsonException? mistake = null) => (_json, _text, _mistake) = (json, text, mistake);

    /// <summary>JSON from a text. Comments and commas at the end of a list are fine.</summary>
    public static JsonView From(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new JsonView(null);
        try
        {
            using JsonDocument document = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip, MaxDepth = 256 });
            return new JsonView(document.RootElement.Clone());
        }
        catch (JsonException mistake)
        {
            return new JsonView(null, json, mistake);
        }
        catch (ArgumentException)
        {
            return new JsonView(null, json, HalfCharacter(json));
        }
    }

    /// <summary>The place of a character that is only half there. Such a text cannot even be read.</summary>
    private static JsonException HalfCharacter(string json)
    {
        int at = 0;
        while (at < json.Length && (!char.IsSurrogate(json[at]) || (at + 1 < json.Length && char.IsSurrogatePair(json[at], json[at + 1])))) at += char.IsSurrogate(json[at]) ? 2 : 1;
        ReadOnlySpan<char> before = json.AsSpan(0, Math.Min(at, json.Length));
        int start = before.LastIndexOf('\n') + 1;
        return new JsonException("Only a half of this character is here.", null, before.Count('\n'), Encoding.UTF8.GetByteCount(before[start..]));
    }

    /// <summary>JSON that was read before.</summary>
    public static JsonView From(JsonElement json) => new(json.ValueKind == JsonValueKind.Undefined ? null : json);

    /// <summary>An object as JSON, written by the source generator: <c>JsonView.From(order, MyJson.Default.Order)</c>.</summary>
    public static JsonView From<T>(T value, JsonTypeInfo<T> type) => new(JsonSerializer.SerializeToElement(value, type));

    /// <summary>Shows only the first levels. Deeper ones are folded: <c>[ … 12 ]</c>.</summary>
    public JsonView Depth(int levels)
    {
        _depth = Math.Max(1, levels);
        return this;
    }

    /// <summary>Shows only the first items of every list, and how many more there are.</summary>
    public JsonView Items(int most)
    {
        _items = Math.Max(1, most);
        return this;
    }

    /// <summary>Everything that fits into one row stays in one row.</summary>
    public JsonView Compact(bool compact = true)
    {
        _compact = compact;
        return this;
    }

    /// <summary>Shows or hides the number of every row. Without this the look decides.</summary>
    public JsonView LineNumbers(bool show = true)
    {
        _numbers = show;
        return this;
    }

    /// <summary>Shows dots instead of the values with these names, on every level: <c>.Hide("password", "token")</c>.</summary>
    public JsonView Hide(params string[] names)
    {
        foreach (string name in names ?? []) _hidden.Add(name);
        return this;
    }

    /// <summary>Applies a preset from <see cref="JsonStyles"/>.</summary>
    public JsonView Style(JsonStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    private protected override bool DrawsTitle => _style.Frame is not null;

    private protected override bool IsAscii => _style.Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme) => CodeText.Fit(width, room => Arrange(room, theme));

    private List<Row> Arrange(int width, UiTheme theme)
    {
        PaneStyle? frame = width < 14 ? null : _style.Frame;
        int inner = frame is null ? width : width - 4;
        List<Row> rows = _mistake is not null ? Mistake(inner, theme) : _json is { } json ? Rows(json, inner, theme) : RowKit.NoData(theme);
        Row title = _style.Frame is null ? [] : TitleRow(theme, theme.HeadingStyle);
        if (frame is null) return title.Count == 0 ? rows : [title, .. rows];
        int needed = Math.Max(RowKit.Widest(rows), title.Count == 0 ? 0 : title.Columns() + 2) + 4;
        return RowKit.Frame(rows, Math.Min(width, needed), frame, null, theme, title);
    }

    private List<Row> Rows(JsonElement json, int width, UiTheme theme)
    {
        // The tree is read once. It is read again only when a setting was changed.
        if (_read is not { } read || (read.Depth, read.Items, read.Hidden) != (_depth, _items, _hidden.Count))
            _read = read = (Read(json, string.Empty, isItem: false, 0, _depth, _items, _hidden), _depth, _items, _hidden.Count);

        bool numbers = (_numbers ?? _style.Numbers) && width >= 24;
        for (int digits = numbers ? 2 : 0; ; digits++)
        {
            int gutter = numbers ? digits + 3 : 0;
            var data = new DataRows(theme, width - gutter, json: true) { Dots = CodeText.Dots(theme, _style.Ascii), Guides = _style.Guides, Compact = _compact ?? _style.Compact };
            List<Row> rows = data.Of(read.Root, _style.Shape);
            if (!numbers) return rows;
            int last = rows.Count - data.Followers.Count;
            if (last.ToString(System.Globalization.CultureInfo.InvariantCulture).Length > digits) continue;

            int number = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                string shown = data.Followers.Contains(i) ? string.Empty : (++number).ToString(System.Globalization.CultureInfo.InvariantCulture);
                rows[i] = RowKit.Of(shown.PadLeft(digits), theme.MutedStyle).Put(" │ ", theme.BorderStyle).Put(rows[i]);
            }

            return rows;
        }
    }

    /// <summary>Reads JSON into the common form of data.</summary>
    internal static DataNode Read(JsonElement json, string name, bool isItem, int level, int depth, int items, HashSet<string> hidden)
    {
        DataNode node = json.ValueKind switch
        {
            JsonValueKind.Object => new DataNode { Children = [], Count = json.GetPropertyCount() },
            JsonValueKind.Array => new DataNode { Children = [], Count = json.GetArrayLength(), IsList = true },
            JsonValueKind.String => DataNode.Value(name, DataNode.Quoted(Text(json)), CodePart.String),
            JsonValueKind.Number => DataNode.Value(name, json.GetRawText(), CodePart.Number),
            JsonValueKind.True => DataNode.Value(name, "true", CodePart.Literal),
            JsonValueKind.False => DataNode.Value(name, "false", CodePart.Literal),
            _ => DataNode.Value(name, "null", CodePart.Literal),
        };
        (node.Name, node.IsItem) = (name, isItem);
        if (!isItem && name.Length > 0 && hidden.Contains(name)) return DataNode.Value(name, "••••••", CodePart.Sign);
        if (node.Children is null || node.Count == 0) return node;
        if (level >= depth)
        {
            node.Folded = true;
            return node;
        }

        if (node.IsList)
        {
            foreach (JsonElement item in json.EnumerateArray())
            {
                if (node.Children.Count >= items) break;
                node.Children.Add(Read(item, RowKit.Text(node.Children.Count), isItem: true, level + 1, depth, items, hidden));
            }
        }
        else
        {
            foreach (JsonProperty property in json.EnumerateObject())
                node.Children.Add(Read(property.Value, property.Name, isItem: false, level + 1, depth, items, hidden));
        }

        return node;
    }

    private static string Text(JsonElement json)
    {
        try
        {
            return json.GetString() ?? string.Empty;
        }
        catch (InvalidOperationException)
        {
            return json.GetRawText().Trim('"'); // half of an emoji
        }
    }

    /// <summary>The lines around the mistake, with a mark and a message below it.</summary>
    private List<Row> Mistake(int width, UiTheme theme)
    {
        string text = CodeText.Clean(_text);
        string[] lines = CodeText.Lines(text);
        string message = _mistake!.Message;
        int end = message.IndexOf(" LineNumber:", StringComparison.Ordinal);
        if (end > 0) message = message[..end];
        end = message.IndexOf(" Change the reader options", StringComparison.Ordinal);
        if (end > 0) message = message[..end];

        if (lines.Length == 0) return RowKit.Wrap("✗ " + message, theme.ErrorStyle, width); // only control characters
        int line = Math.Clamp((int)(_mistake.LineNumber ?? 0), 0, lines.Length - 1);

        // The position counts bytes of the original line, a reader counts characters.
        string[] original = _text.Split('\n');
        string before = line < original.Length ? original[line] : string.Empty;
        byte[] bytes = Encoding.UTF8.GetBytes(before);
        string start = Encoding.UTF8.GetString(bytes, 0, (int)Math.Clamp(_mistake.BytePositionInLine ?? 0, 0, bytes.Length));
        int column = CharacterWidth.Width(CodeText.Clean(start));

        return new CodeBlock(text, "json").Style(CodeStyles.Numbered).Only(line - 3, line + 4).Highlight(line + 1).Note(line + 1, column + 1, message).RowsFor(width);
    }
}

/// <summary>The look of a <see cref="JsonView"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record JsonStyle
{
    /// <summary>How the data is written down.</summary>
    public DataShape Shape { get; init; }

    /// <summary>Thin lines show which rows belong together.</summary>
    public bool Guides { get; init; }

    /// <summary>What fits into one row stays in one row.</summary>
    public bool Compact { get; init; }

    /// <summary>A number in front of every row.</summary>
    public bool Numbers { get; init; }

    /// <summary>A frame around the data, or null.</summary>
    public PaneStyle? Frame { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="JsonView"/>.</summary>
public static class JsonStyles
{
    /// <summary>JSON in colors. The default.</summary>
    public static JsonStyle Colored { get; } = new();

    /// <summary>A tree without braces and quotes around names.</summary>
    public static JsonStyle Tree { get; } = new() { Shape = DataShape.Tree };

    /// <summary>Thin lines show where a group starts and ends.</summary>
    public static JsonStyle Guides { get; } = new() { Guides = true };

    /// <summary>What fits into one row stays in one row.</summary>
    public static JsonStyle Compact { get; } = new() { Compact = true };

    /// <summary>Only names and values, no signs.</summary>
    public static JsonStyle Outline { get; } = new() { Shape = DataShape.Outline };

    /// <summary>The whole way to every value in one row, good for searching.</summary>
    public static JsonStyle Paths { get; } = new() { Shape = DataShape.Paths };

    /// <summary>A rounded frame, with the title in it.</summary>
    public static JsonStyle Pane { get; } = new() { Frame = PaneStyles.Rounded, Compact = true };

    /// <summary>A number in front of every row.</summary>
    public static JsonStyle Numbered { get; } = new() { Numbers = true };

    /// <summary>A tree of ASCII characters only.</summary>
    public static JsonStyle Ascii { get; } = new() { Shape = DataShape.Tree, Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<JsonStyle> All { get; } = [Colored, Tree, Guides, Compact, Outline, Paths, Pane, Numbered, Ascii];
}
