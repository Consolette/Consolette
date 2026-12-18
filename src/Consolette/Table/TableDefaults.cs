using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Consolette;

/// <summary>The columns of a list when the program names none.</summary>
internal static class TableDefaults
{
    /// <summary>
    /// One column "Value" for simple values and small own types (structs) that <see cref="UI.Values"/> knows, one for every part of a tuple,
    /// one for every key of dictionaries, and else one for every public property.
    /// </summary>
    public static List<TableColumn<T>> Columns<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(IEnumerable<T> items)
    {
        if (IsOneValue(typeof(T))) return [new TableColumn<T>("Value", item => item)];
        if (typeof(ITuple).IsAssignableFrom(typeof(T))) return Parts(items);
        if (Keys(items) is { } keys) return keys;

        var columns = new List<TableColumn<T>>();
        foreach (PropertyInfo property in typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (property.GetMethod is { IsPublic: true } && property.GetIndexParameters().Length == 0 && !property.PropertyType.IsByRefLike && !property.PropertyType.IsPointer)
                columns.Add(new TableColumn<T>(property.Name, item => item is null ? null : Read(property, item)));
        }

        return columns.Count > 0 ? columns : [new TableColumn<T>("Value", item => item)];
    }

    /// <summary>A text or a number has no properties that somebody wants to see: it is the cell itself.</summary>
    private static bool IsOneValue(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        return type == typeof(string) || type == typeof(object) || type.IsPrimitive || type.IsEnum || type == typeof(Uri) || type == typeof(Version)
            || (type.Namespace == "System" && typeof(IFormattable).IsAssignableFrom(type))
            || typeof(UiComponent).IsAssignableFrom(type) || (type.IsValueType && UI.Values.Find(type) is not null);
    }

    /// <summary>The names of the parts are lost when the program is compiled, so these columns have no names.</summary>
    private static List<TableColumn<T>> Parts<T>(IEnumerable<T> items)
    {
        int count = 0;
        foreach (T item in items) count = Math.Max(count, (item as ITuple)?.Length ?? 0);
        var columns = new List<TableColumn<T>>(count);
        for (int i = 0; i < count; i++)
        {
            int at = i;
            columns.Add(new TableColumn<T>(string.Empty, item => item is ITuple parts && at < parts.Length ? parts[at] : null));
        }

        return columns;
    }

    /// <summary>The keys of all dictionaries in the order in which they come, or null when the items are no dictionaries.</summary>
    private static List<TableColumn<T>>? Keys<T>(IEnumerable<T> items)
    {
        if (!typeof(IDictionary).IsAssignableFrom(typeof(T)) && !typeof(IEnumerable<KeyValuePair<string, object?>>).IsAssignableFrom(typeof(T))) return null;
        var names = new List<string>();
        var known = new HashSet<string>();
        foreach (T item in items)
        {
            if (item is IDictionary entries)
            {
                foreach (object key in entries.Keys) Add(RowKit.Text(key));
            }
            else if (item is IEnumerable<KeyValuePair<string, object?>> pairs)
            {
                foreach (KeyValuePair<string, object?> pair in pairs) Add(pair.Key);
            }
        }

        return [.. names.Select(name => new TableColumn<T>(name, item => Find(item, name)))];

        void Add(string name)
        {
            if (known.Add(name)) names.Add(name);
        }
    }

    private static object? Find<T>(T item, string name)
    {
        if (item is IDictionary entries)
        {
            foreach (DictionaryEntry entry in entries)
                if (RowKit.Text(entry.Key) == name) return entry.Value;
        }
        else if (item is IEnumerable<KeyValuePair<string, object?>> pairs)
        {
            foreach (KeyValuePair<string, object?> pair in pairs)
                if (pair.Key == name) return pair.Value;
        }

        return null;
    }

    /// <summary>A property that throws says why in its cell. The other cells stay.</summary>
    public static object? Read(PropertyInfo property, object item)
    {
        try
        {
            return property.GetValue(item);
        }
        catch (TargetInvocationException error)
        {
            return new TableCell("✗ " + RowKit.OneRow((error.InnerException ?? error).Message)).Tone(Tone.Error);
        }
    }
}
