namespace Consolette;

/// <summary>Lists in one line of code.</summary>
public static partial class UI
{
    /// <summary>Writes a list with points: <c>UI.List("Milk", "Bread")</c>. <see cref="BulletList"/> has numbers, check marks and lists in lists.</summary>
    public static int List(params string[] items) => Print(BulletList.From(items));

    /// <summary>Writes a list with a point for every item: <c>UI.List(orders, o => $"{o.Name}, {o.Total}")</c>.</summary>
    public static int List<T>(IEnumerable<T> items, Func<T, object?>? text = null) => Print(BulletList.From(items, text));
}
