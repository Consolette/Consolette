using System.Diagnostics.CodeAnalysis;

namespace Consolette;

// A lot of data on the whole window: tables to move in, and long texts.
public static partial class UI
{
    /// <summary>
    /// Shows a list as a table on the whole window: the user moves with the arrows, filters by typing, sorts with Ctrl+S and closes it with q or Esc.
    /// <c>UI.Browse(servers)</c>. In a pipe or a file it prints a normal table.
    /// </summary>
    public static void Browse<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(IEnumerable<T> items, string title = "") =>
        new DataGrid<T>(items, title).Browse();

    /// <summary>Shows a table on the whole window: <c>UI.Browse(Table.FromCsv(File.ReadAllText("sales.csv")))</c>.</summary>
    public static void Browse(Table table)
    {
        ArgumentNullException.ThrowIfNull(table);
        table.ToGrid().Browse();
    }

    /// <summary>
    /// Shows a list as a table on the whole window and returns the row that the user takes: <c>Server server = UI.Pick(servers);</c>.
    /// Esc and Ctrl+C throw <see cref="OperationCanceledException"/>. Throws <see cref="InvalidOperationException"/> when nobody can
    /// answer: the input is a pipe without more lines.
    /// </summary>
    public static T Pick<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(IEnumerable<T> items, string question = "",
        CancellationToken cancellationToken = default) => new DataGrid<T>(items, question).Ask(cancellationToken);

    /// <summary>Lets the user take one row of a table without blocking the thread.</summary>
    public static Task<T> PickAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(IEnumerable<T> items, string question = "",
        CancellationToken cancellationToken = default) => new DataGrid<T>(items, question).AskAsync(cancellationToken);

    /// <summary>Lets the user choose some rows of a table with Space: <c>foreach (Server s in UI.PickMany(servers)) s.Restart();</c>.</summary>
    public static IReadOnlyList<T> PickMany<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(IEnumerable<T> items, string question = "",
        CancellationToken cancellationToken = default) => new MultiDataGrid<T>(items, question).Ask(cancellationToken);

    /// <summary>Lets the user choose some rows of a table without blocking the thread.</summary>
    public static Task<IReadOnlyList<T>> PickManyAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(IEnumerable<T> items,
        string question = "", CancellationToken cancellationToken = default) => new MultiDataGrid<T>(items, question).AskAsync(cancellationToken);

    /// <summary>
    /// Shows something long on the whole window, a text or any component: <c>UI.Pager(File.ReadAllText("app.log"))</c>. The user scrolls with
    /// the arrows and Space, searches with / and closes it with q. When everything fits into the window, and in a pipe or a file, it is
    /// simply printed.
    /// </summary>
    public static void Pager(UiComponent content, string title = "") => new Pager(content).Title(title).Show();
}
