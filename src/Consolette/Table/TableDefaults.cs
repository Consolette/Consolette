using System.Diagnostics.CodeAnalysis;

namespace Consolette;

/// <summary>The columns of a list when the program names none.</summary>
internal static class TableDefaults
{
    /// <summary>
    /// One column "Value" for simple values and small own types (structs) that <see cref="UI.Values"/> knows, one for every part of a tuple
    /// or a list, one for every key of dictionaries, and else one for every public property. Items that are only <c>object</c> or
    /// <c>dynamic</c> say themselves what they are.
    /// </summary>
    public static List<TableColumn<T>> Columns<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(IReadOnlyCollection<T> items)
    {
        List<TableColumn<T>> columns = (typeof(T) == typeof(object) ? KindOf(items) : ObjectParts.KindOf(typeof(T))) switch
        {
            ObjectKind.Tuple or ObjectKind.List => Parts(items),
            ObjectKind.Dictionary => Keys(items),
            ObjectKind.Object when typeof(T) == typeof(object) => Found(items),
            ObjectKind.Object => [.. ObjectParts.Properties(typeof(T)).Select(property => Column<T>(property, property.Of))],
            _ => [],
        };
        return columns.Count > 0 ? columns : [new TableColumn<T>("Value", item => item)];
    }

    /// <summary>True when only the rows say which columns there are: tuples, lists, dictionaries, and what is only an <c>object</c>.</summary>
    public static bool ComeWithRows<T>() => typeof(T) == typeof(object) || ObjectParts.KindOf(typeof(T)) is ObjectKind.Tuple or ObjectKind.List or ObjectKind.Dictionary;

    private static TableColumn<T> Column<T>(ObjectProperty property, Func<object, object?> value)
    {
        var column = new TableColumn<T>(property.Label, item => item is null ? null : value(item));
        column.Spec.Property = property.Info.Name;
        return column;
    }

    /// <summary>What all items are. When they are not the same kind of thing, every one is a value.</summary>
    private static ObjectKind KindOf<T>(IReadOnlyCollection<T> items)
    {
        ObjectKind? kind = null;
        Type? last = null;
        foreach (T item in items)
        {
            if (item?.GetType() is not { } type || type == last) continue;
            ObjectKind own = ObjectParts.KindOf(last = type);
            if (own == ObjectKind.Value || (kind ??= own) != own) return ObjectKind.Value;
        }

        return kind ?? ObjectKind.Value;
    }

    /// <summary>The properties of all items, in the order in which they come. An item without one of them has an empty cell there.</summary>
    private static List<TableColumn<T>> Found<T>(IReadOnlyCollection<T> items)
    {
        var columns = new List<TableColumn<T>>();
        var known = new Dictionary<string, Dictionary<Type, ObjectProperty>>();
        var types = new HashSet<Type>();
        foreach (T item in items)
        {
            if (item is null || !types.Add(item.GetType())) continue;
            foreach (ObjectProperty property in ObjectParts.PropertiesOf(item))
            {
                if (!known.TryGetValue(property.Info.Name, out Dictionary<Type, ObjectProperty>? owners))
                {
                    known[property.Info.Name] = owners = [];
                    columns.Add(Column<T>(property, one => owners.TryGetValue(one.GetType(), out ObjectProperty? own) ? own.Of(one) : null));
                }

                owners[item.GetType()] = property;
            }
        }

        return columns;
    }

    /// <summary>The names of the parts of a tuple are lost when the program is compiled, so these columns have no names.</summary>
    private static List<TableColumn<T>> Parts<T>(IReadOnlyCollection<T> items)
    {
        int count = 0;
        foreach (T item in items) count = Math.Max(count, ObjectParts.Count(item));
        var columns = new List<TableColumn<T>>(count);
        for (int i = 0; i < count; i++)
        {
            int at = i;
            columns.Add(new TableColumn<T>(string.Empty, item => ObjectParts.At(item, at)));
        }

        return columns;
    }

    /// <summary>The keys of all dictionaries in the order in which they come.</summary>
    private static List<TableColumn<T>> Keys<T>(IReadOnlyCollection<T> items)
    {
        var columns = new List<TableColumn<T>>();
        var known = new HashSet<string>();
        foreach (T item in items)
        {
            foreach ((string name, _) in ObjectParts.Entries(item))
                if (known.Add(name)) columns.Add(new TableColumn<T>(new ColumnSpec { Header = name, Name = name }, one => ObjectParts.Find(one, name)));
        }

        return columns;
    }
}
