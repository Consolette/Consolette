using System.Runtime.CompilerServices;

namespace Consolette;

/// <summary>Lists in one line of code.</summary>
public static partial class UI
{
    /// <summary>Writes a list with points: <c>UI.List("Milk", "Bread")</c>. <see cref="BulletList"/> has numbers, check marks and lists in lists.</summary>
    [OverloadResolutionPriority(1)]
    public static void List(params UiComponent[] items) => Print(new BulletList(items));

    /// <summary>Writes a list with a point for every item: <c>UI.List(orders, o => $"{o.Name}, {o.Total}")</c>.</summary>
    public static void List<T>(IEnumerable<T> items, Func<T, object?>? text = null) => Print(BulletList.From(items, text));

    /// <summary>Writes a list with a text for every item: <c>UI.List(files, f => $"{f.Name} {f.Length:bytes}")</c>.</summary>
    public static void List<T>(IEnumerable<T> items, Func<T, StyledLine?> text) => Print(BulletList.From(items, text));
}
