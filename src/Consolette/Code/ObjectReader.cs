using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Consolette;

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
            bool hides = !isItem && hidden.Contains(name), waits = false;
            // A Lazy is its value. One that nobody has asked for yet stays so, because reading it would do its work now.
            if (value?.GetType() is { IsGenericType: true, Name: "Lazy`1", Namespace: "System" } late && late.GetProperty("IsValueCreated")?.GetValue(value) is bool made)
            {
                waits = !made;
                value = made ? late.GetProperty("Value")?.GetValue(value) : null;
            }

            node = hides ? DataNode.Secret(name) : waits ? DataNode.Value(name, "not created", CodePart.Comment) : Simple(value, name, level) ?? Group(value!, level);
            node.Source = hides ? null : value;
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            node = Failed(name, error);
        }

        (node.Name, node.IsItem) = (name, isItem);
        return node;
    }

    /// <summary>Reads a node once more, with other limits. What it stands in is known, so a loop still ends.</summary>
    public DataNode Again(DataNode node, int level)
    {
        for (DataNode? up = node.Above; up is not null; up = up.Above)
        {
            if (up.Source is { } outer and not ValueType) _open.Add(outer);
        }

        return Read(node.Source, node.Name, level, node.IsItem);
    }

    private static DataNode Failed(string name, Exception error)
    {
        error = error is TargetInvocationException { InnerException: { } inner } ? inner : error;
        return DataNode.Value(name, $"✗ {ErrorText.Of(error).ReplaceLineEndings(" ")}", CodePart.Removed);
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
            return JsonView.Read(document.RootElement.Clone(), string.Empty, false, level, depth, items, hidden); // what is left out is read later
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
        for (int i = 0; i < tuple.Length; i++) node.Put(Read(tuple[i], RowKit.Text(i), level + 1, isItem: true));
    }

    private void Dictionary(DataNode node, IDictionary entries, int level)
    {
        node.Count = entries.Count;
        if (Fold(node, level)) return;
        foreach (DictionaryEntry entry in entries)
        {
            if (node.Children!.Count >= items) break;
            node.Put(Read(entry.Value, Key(entry.Key), level + 1));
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
                node.Put(Read(value, Key(key), level + 1));
            }
            else node.Put(Read(item, RowKit.Text(index), level + 1, isItem: true));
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
            node.Put(Read(ErrorText.Of(error), "Message", level + 1));
            if (error.InnerException is not null) node.Put(Read(error.InnerException, "InnerException", level + 1));
            return;
        }

        PropertyInfo[] properties = [.. type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.GetMethod is { IsPublic: true } && p.GetIndexParameters().Length == 0 && !p.PropertyType.IsByRefLike && !p.PropertyType.IsPointer)
            .DistinctBy(p => p.Name)]; // a property that hides another one comes first
        FieldInfo[] fields = [.. type.GetFields(BindingFlags.Public | BindingFlags.Instance).Where(f => !f.FieldType.IsPointer)];
        node.Count = properties.Length + fields.Length;
        if (Fold(node, level)) return;

        foreach (PropertyInfo property in properties)
        {
            DataNode child;
            try
            {
                child = Read(hidden.Contains(property.Name) ? null : property.GetValue(value), property.Name, level + 1);
            }
            catch (Exception failure) when (failure is not OutOfMemoryException)
            {
                child = Failed(property.Name, failure);
            }

            node.Put(child);
        }

        foreach (FieldInfo field in fields) node.Put(Read(field.GetValue(value), field.Name, level + 1));
    }

    private bool Fold(DataNode node, int level)
    {
        if (level >= depth && node.Count > 0) node.LeaveOut();
        return node.Folded;
    }

    private static string Key(object? key) => key is string text ? DataNode.Quoted(text)[1..^1] : RowKit.Text(key);
}
