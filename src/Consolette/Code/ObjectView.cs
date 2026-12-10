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
    public ObjectView Items(int most)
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
            ? [RowKit.Of(root.Type, CodePaint.For(theme)[CodePart.Type]).Put(root.IsList ? "  no items" : "  no values", theme.MutedStyle)]
            : data.Of(root, _style.Shape);
        if (frame is null) return title.Count == 0 ? rows : [title, .. rows];
        int needed = Math.Max(RowKit.Widest(rows), title.Count == 0 ? 0 : title.Columns() + 2) + 4;
        return RowKit.Frame(rows, Math.Min(width, needed), frame, null, theme, title);
    }
}

/// <summary>Reads any object into the common form of data. A property that throws is shown with its error.</summary>
[RequiresUnreferencedCode(Why)]
internal sealed class ObjectReader(int depth, int items, HashSet<string> hidden)
{
    public const string Why = "The properties are found while the program runs. In a trimmed program some can be missing. Use JsonView.From(value, jsonTypeInfo) there.";

    private readonly HashSet<object> _open = new(ReferenceEqualityComparer.Instance);

    public DataNode Read(object? value, string name, int level, bool isItem = false)
    {
        DataNode node;
        try
        {
            node = !isItem && hidden.Contains(name) ? DataNode.Value(name, "••••••", CodePart.Sign) : Simple(value, name, level) ?? Group(value!, level);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            node = Failed(name, error);
        }

        (node.Name, node.IsItem) = (name, isItem);
        return node;
    }

    private static DataNode Failed(string name, Exception error)
    {
        error = error is TargetInvocationException { InnerException: { } inner } ? inner : error;
        return DataNode.Value(name, $"✗ {error.Message.ReplaceLineEndings(" ")}", CodePart.Removed);
    }

    // ------------------------------------------------------------------ values

    /// <summary>A value that stands in one row, or null for something with parts.</summary>
    private static DataNode? Simple(object? value, string name, int level)
    {
        CultureInfo same = CultureInfo.InvariantCulture;
        (string text, CodePart part) = value switch
        {
            null => ("null", CodePart.Literal),
            string s => (DataNode.Quoted(s.Length > 1000 ? s[..1000] : s) + (s.Length > 1000 ? $" … {s.Length - 1000} more" : ""), CodePart.String),
            char c => ($"'{DataNode.Quoted(c.ToString())[1..^1]}'", CodePart.String),
            bool yes => (yes ? "true" : "false", CodePart.Literal),
            Enum => (value.ToString()!, CodePart.Literal),
            DateTime { TimeOfDay.Ticks: 0 } day => (day.ToString("yyyy-MM-dd", same), CodePart.Number),
            DateTime time => (time.ToString("yyyy-MM-dd HH:mm:ss", same), CodePart.Number),
            DateTimeOffset time => (time.ToString("yyyy-MM-dd HH:mm:ss zzz", same), CodePart.Number),
            DateOnly day => (day.ToString("yyyy-MM-dd", same), CodePart.Number),
            TimeOnly time => (time.ToString("HH:mm:ss", same), CodePart.Number),
            TimeSpan time => (time.ToString("c", same), CodePart.Number),
            Type type => (TypeNames.Of(type), CodePart.Type),
            Delegate => (TypeNames.Of(value.GetType()), CodePart.Type),
            byte[] bytes => (Bytes(bytes), CodePart.Number),
            Task task => ($"Task {task.Status}", CodePart.Type), // its result would wait until the task ends
            Uri or Guid or Version => (value.ToString()!, CodePart.String),
            JsonNode or JsonElement or ITuple or DictionaryEntry or IEnumerable or Exception => (string.Empty, CodePart.Text),
            IFormattable number when value.GetType() is { IsPrimitive: true } or { Namespace: "System" or "System.Numerics" } => (number.ToString(null, same), CodePart.Number),
            _ => (string.Empty, CodePart.Text),
        };
        if (text.Length > 0) return DataNode.Value(name, text, part);

        // Parts of .NET inside of an object, such as a stream or a culture, would fill the whole screen.
        Type own = value!.GetType();
        if (level == 0 || value is IEnumerable or ITuple or Exception or JsonElement || own.Namespace?.StartsWith("System", StringComparison.Ordinal) != true) return null;
        if (own is { IsGenericType: true, IsValueType: true } && own.Name.StartsWith("KeyValuePair", StringComparison.Ordinal)) return null;
        string shown = value.ToString() ?? string.Empty;
        return shown.Length == 0 || shown == own.ToString()
            ? DataNode.Value(name, TypeNames.Of(own), CodePart.Type)
            : DataNode.Value(name, shown.ReplaceLineEndings(" "), CodePart.String);
    }

    private static string Bytes(byte[] bytes)
    {
        string first = string.Join(' ', bytes.Take(12).Select(b => b.ToString("X2", CultureInfo.InvariantCulture)));
        return $"{bytes.Length} {(bytes.Length == 1 ? "byte" : "bytes")}{(bytes.Length > 0 ? ": " + first : "")}{(bytes.Length > 12 ? " …" : "")}";
    }

    // ------------------------------------------------------------------ groups

    private DataNode Group(object value, int level)
    {
        if (value is JsonElement json) return JsonView.Read(json, string.Empty, false, level, depth, items, hidden);
        if (value is JsonNode data)
        {
            using JsonDocument document = JsonDocument.Parse(data.ToJsonString());
            return JsonView.Read(document.RootElement, string.Empty, false, level, depth, items, hidden);
        }

        Type type = value.GetType();
        if (!type.IsValueType && !_open.Add(value)) return DataNode.Value(string.Empty, $"↺ {TypeNames.Of(type)}", CodePart.Meta);
        try
        {
            var node = new DataNode { Type = TypeNames.Of(type), Children = [] };
            switch (value)
            {
                case ITuple tuple: Tuple(node, tuple, level); break;
                case IDictionary entries: Dictionary(node, entries, level); break;
                case IEnumerable list: List(node, list, level); break;
                default: Members(node, value, type, level); break;
            }

            return node;
        }
        finally
        {
            if (!type.IsValueType) _open.Remove(value);
        }
    }

    private void Tuple(DataNode node, ITuple tuple, int level)
    {
        (node.IsList, node.Count) = (true, tuple.Length);
        if (Fold(node, level)) return;
        for (int i = 0; i < tuple.Length; i++) node.Children!.Add(Read(tuple[i], RowKit.Text(i), level + 1, isItem: true));
    }

    private void Dictionary(DataNode node, IDictionary entries, int level)
    {
        node.Count = entries.Count;
        if (Fold(node, level)) return;
        foreach (DictionaryEntry entry in entries)
        {
            if (node.Children!.Count >= items) break;
            node.Children.Add(Read(entry.Value, Key(entry.Key), level + 1));
        }
    }

    private void List(DataNode node, IEnumerable list, int level)
    {
        node.IsList = true;
        node.Count = list is ICollection known ? known.Count : -1;
        if (node.Count > 0 && Fold(node, level)) return;
        int index = 0;
        foreach (object? item in list)
        {
            if (index >= items || (node.Count < 0 && level >= depth))
            {
                node.Endless = node.Count < 0;
                if (node.Endless) node.Count = index + 1;
                return;
            }

            // Dictionaries that are only IReadOnlyDictionary come as pairs.
            if (item?.GetType() is { IsGenericType: true, Name: "KeyValuePair`2" } pair)
            {
                node.IsList = false;
                object? key = pair.GetProperty("Key")!.GetValue(item), value = pair.GetProperty("Value")!.GetValue(item);
                node.Children!.Add(Read(value, Key(key), level + 1));
            }
            else node.Children!.Add(Read(item, RowKit.Text(index), level + 1, isItem: true));
            index++;
        }

        if (node.Count < index) node.Count = index;
    }

    private void Members(DataNode node, object value, Type type, int level)
    {
        if (value is Exception error)
        {
            node.Count = error.InnerException is null ? 1 : 2;
            if (Fold(node, level)) return;
            node.Children!.Add(Read(error.Message, "Message", level + 1));
            if (error.InnerException is not null) node.Children.Add(Read(error.InnerException, "InnerException", level + 1));
            return;
        }

        PropertyInfo[] properties = [.. type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.GetMethod is { IsPublic: true } && p.GetIndexParameters().Length == 0 && !p.PropertyType.IsByRefLike && !p.PropertyType.IsPointer)
            .DistinctBy(p => p.Name)]; // a property that hides another one comes first
        FieldInfo[] fields = [.. type.GetFields(BindingFlags.Public | BindingFlags.Instance).Where(f => !f.FieldType.IsPointer)];
        node.Count = properties.Length + fields.Length;
        if (Fold(node, level)) return;

        // Reading the value of a Lazy would do its work now.
        bool waits = type.Name == "Lazy`1" && type.GetProperty("IsValueCreated")?.GetValue(value) is false;
        foreach (PropertyInfo property in properties)
        {
            DataNode child;
            try
            {
                child = waits && property.Name == "Value"
                    ? DataNode.Value(property.Name, "not created", CodePart.Comment)
                    : hidden.Contains(property.Name) ? Read(null, property.Name, level + 1) : Read(property.GetValue(value), property.Name, level + 1);
            }
            catch (Exception failure) when (failure is not OutOfMemoryException)
            {
                child = Failed(property.Name, failure);
            }

            node.Children!.Add(child);
        }

        foreach (FieldInfo field in fields) node.Children!.Add(Read(field.GetValue(value), field.Name, level + 1));
    }

    private bool Fold(DataNode node, int level)
    {
        node.Folded = level >= depth && node.Count > 0;
        return node.Folded;
    }

    private static string Key(object? key) => key is string text ? DataNode.Quoted(text)[1..^1] : RowKit.Text(key);
}

/// <summary>The look of an <see cref="ObjectView"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record ObjectStyle
{
    /// <summary>How the object is written down.</summary>
    public DataShape Shape { get; init; } = DataShape.Tree;

    /// <summary>Thin lines show which rows belong together.</summary>
    public bool Guides { get; init; }

    /// <summary>What fits into one row stays in one row.</summary>
    public bool Compact { get; init; }

    /// <summary>A frame around the object, or null.</summary>
    public PaneStyle? Frame { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for an <see cref="ObjectView"/>.</summary>
public static class ObjectStyles
{
    /// <summary>A tree with the values in one column. The default.</summary>
    public static ObjectStyle Tree { get; } = new();

    /// <summary>A tree where small objects stay in one row.</summary>
    public static ObjectStyle Compact { get; } = new() { Compact = true };

    /// <summary>With braces, like C#.</summary>
    public static ObjectStyle Braces { get; } = new() { Shape = DataShape.Braces };

    /// <summary>With braces and thin lines between them.</summary>
    public static ObjectStyle Guides { get; } = new() { Shape = DataShape.Braces, Guides = true };

    /// <summary>Only names and values, no lines.</summary>
    public static ObjectStyle Outline { get; } = new() { Shape = DataShape.Outline };

    /// <summary>The whole way to every value in one row, good for searching.</summary>
    public static ObjectStyle Paths { get; } = new() { Shape = DataShape.Paths };

    /// <summary>A frame with the type as its title.</summary>
    public static ObjectStyle Pane { get; } = new() { Shape = DataShape.Outline, Frame = PaneStyles.Rounded };

    /// <summary>A tree of ASCII characters only.</summary>
    public static ObjectStyle Ascii { get; } = new() { Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<ObjectStyle> All { get; } = [Tree, Compact, Braces, Guides, Outline, Paths, Pane, Ascii];
}
