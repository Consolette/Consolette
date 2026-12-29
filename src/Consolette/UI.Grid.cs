using System.Diagnostics.CodeAnalysis;

namespace Consolette;

// A lot of data on the whole window: tables to move in, and long texts.
public static partial class UI
{
    /// <summary>
    /// Shows a list as a table on the whole window: the user moves with the arrows, filters by typing, sorts with Ctrl+S and closes it with q or Esc.
    /// <c>UI.Browse(servers)</c>. In a pipe or a file it prints a normal table.
    /// </summary>
    public static void Browse<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(IEnumerable<T> items) => new DataGrid<T>(items).Browse();

    /// <summary>Shows a list as a table with a title on the whole window: <c>UI.Browse("Servers", servers)</c>.</summary>
    public static void Browse<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(StyledLine title, IEnumerable<T> items) =>
        new DataGrid<T>(title, items).Browse();

    /// <summary>Shows a table on the whole window: <c>UI.Browse(Table.FromCsv(File.ReadAllText("sales.csv")))</c>.</summary>
    public static void Browse(Table table)
    {
        ArgumentNullException.ThrowIfNull(table);
        table.ToGrid().Browse();
    }

    /// <summary>
    /// Shows a tree on the whole window: the user moves with the arrows and opens and closes the branches with → ← and Enter, all of them with + and -.
    /// q or Esc closes it. <c>UI.Browse(Tree.FromPaths(files))</c>. In a pipe or a file it prints the tree.
    /// </summary>
    public static void Browse(Tree tree)
    {
        ArgumentNullException.ThrowIfNull(tree);
        tree.Browse();
    }

    /// <summary>Shows JSON on the whole window, and the user opens and closes its groups: <c>UI.Browse(JsonView.From(json))</c>.</summary>
    public static void Browse(JsonView json)
    {
        ArgumentNullException.ThrowIfNull(json);
        json.Browse();
    }

    /// <summary>Shows any object on the whole window, and the user opens and closes its parts: <c>UI.Browse(new ObjectView(order))</c>.</summary>
    public static void Browse(ObjectView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        view.Browse();
    }

    /// <summary>
    /// Shows a list as a table on the whole window and returns the row that the user takes: <c>Server server = UI.Pick(servers);</c>.
    /// Esc and Ctrl+C throw <see cref="OperationCanceledException"/>. Throws <see cref="InvalidOperationException"/> when nobody can
    /// answer: the input is a pipe without more lines.
    /// </summary>
    public static T Pick<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(IEnumerable<T> items,
        CancellationToken cancellationToken = default) => new DataGrid<T>(items).Ask(cancellationToken);

    /// <summary>Asks for one row of a table on the whole window: <c>Server server = UI.Pick("Restart which server?", servers);</c>.</summary>
    public static T Pick<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(StyledLine question, IEnumerable<T> items,
        CancellationToken cancellationToken = default) => new DataGrid<T>(question, items).Ask(cancellationToken);

    /// <summary>Lets the user take one row of a table without blocking the thread.</summary>
    public static Task<T> PickAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(IEnumerable<T> items,
        CancellationToken cancellationToken = default) => new DataGrid<T>(items).AskAsync(cancellationToken);

    /// <summary>Asks for one row of a table without blocking the thread.</summary>
    public static Task<T> PickAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(StyledLine question, IEnumerable<T> items,
        CancellationToken cancellationToken = default) => new DataGrid<T>(question, items).AskAsync(cancellationToken);

    /// <summary>Lets the user choose some rows of a table with Space: <c>foreach (Server s in UI.PickMany(servers)) s.Restart();</c>.</summary>
    public static IReadOnlyList<T> PickMany<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(IEnumerable<T> items,
        CancellationToken cancellationToken = default) => new MultiDataGrid<T>(items).Ask(cancellationToken);

    /// <summary>Asks for some rows of a table: <c>UI.PickMany("Restart which servers?", servers)</c>.</summary>
    public static IReadOnlyList<T> PickMany<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(StyledLine question, IEnumerable<T> items,
        CancellationToken cancellationToken = default) => new MultiDataGrid<T>(question, items).Ask(cancellationToken);

    /// <summary>Lets the user choose some rows of a table without blocking the thread.</summary>
    public static Task<IReadOnlyList<T>> PickManyAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(IEnumerable<T> items,
        CancellationToken cancellationToken = default) => new MultiDataGrid<T>(items).AskAsync(cancellationToken);

    /// <summary>Asks for some rows of a table without blocking the thread.</summary>
    public static Task<IReadOnlyList<T>> PickManyAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(StyledLine question, IEnumerable<T> items,
        CancellationToken cancellationToken = default) => new MultiDataGrid<T>(question, items).AskAsync(cancellationToken);

    /// <summary>
    /// Shows any long component on the whole window: <c>UI.Pager(new Markdown(File.ReadAllText("manual.md")))</c>. The user scrolls with
    /// the arrows and Space, searches with / and closes it with q. When everything fits into the window, and in a pipe or a file, it is
    /// simply printed.
    /// </summary>
    public static void Pager(UiComponent content) => new Pager(content).Show();

    /// <summary>Shows any long component with a title on the whole window.</summary>
    public static void Pager(StyledLine title, UiComponent content) => new Pager(content).Title(title).Show();
}
