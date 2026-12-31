using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// The front door of the library. Everything here writes or asks at once; for more control create the
/// component yourself and call <c>Print()</c>:
/// <code>
/// UI.Say($"Hello &lt;b&gt;{name}&lt;/&gt;!");
/// UI.Table(servers);
/// new Table("Name", "CPU").Row("api-1", 41.5).Style(TableStyles.Rounded).Print();
/// </code>
/// </summary>
public static partial class UI
{
    private static readonly StatusStyle Signs = new() { Info = "i", Success = "✓", Warning = "!", Error = "✗", ColorMessage = true };
    private static readonly AsyncLocal<UiOutput?> Redirected = new();
    private static UiOutput _output = UiOutput.Console;

    /// <summary>The theme for everything: <c>UI.Theme = UiThemes.Nord</c>.</summary>
    public static UiTheme Theme
    {
        get => ThemeManager.Current;
        set => ThemeManager.Current = value;
    }

    /// <summary>The place where everything is written to. The console, if you do not change it.</summary>
    public static UiOutput Output
    {
        get => Redirected.Value?.Here ?? Visit.Now?.Output ?? _output;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (Visit.Now is { } visit) visit.Output = value;
            else _output = value;
        }
    }

    /// <summary>Runs <paramref name="work"/> and returns what it wrote, instead of showing it.</summary>
    public static string Capture(Action work, int width = 80, ColorMode colors = ColorMode.None)
    {
        ArgumentNullException.ThrowIfNull(work);
        UiRecorder recorder = UiOutput.Record(width, colors);
        WriteTo(recorder, work);
        return recorder.Text;
    }

    /// <summary>Writes everything in <paramref name="work"/> to another place: <c>UI.WriteTo(UiOutput.Error, () => UI.Error("No connection"))</c>.</summary>
    public static void WriteTo(UiOutput output, Action work)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(work);
        With(output, work);
    }

    // ------------------------------------------------------------------ components

    // What prints gives back nothing. A command takes a number as its exit code, and .Do(() => UI.Table(items)) would end with the rows of the table.

    /// <summary>Shows any component at the current position. For a text there is <see cref="Say"/>.</summary>
    public static void Print(UiComponent component)
    {
        ArgumentNullException.ThrowIfNull(component);
        Output.Print(component);
    }

    /// <summary>Shows a list as a table: one row for every item, one column for every property.</summary>
    public static void Table<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(IEnumerable<T> items) =>
        Print(Consolette.Table.From(items));

    /// <summary>Shows a list as a table with a look from <see cref="TableStyles"/>.</summary>
    public static void Table<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(IEnumerable<T> items, TableStyle style) =>
        Print(Consolette.Table.From(items).Style(style));

    /// <summary>Shows a table of a list: <c>UI.Table(Table.From(files).Column("Name", f => f.Name))</c>.</summary>
    public static void Table<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(DataTable<T> table) => Print(table);

    /// <summary>Shows rows as a table.</summary>
    public static void Table(IEnumerable<string> headers, IEnumerable<object?[]> rows, TableStyle? style = null) =>
        Print(style is null ? new Table(headers).Rows(rows) : new Table(headers).Rows(rows).Style(style));

    /// <summary>Shows rows as a table: <c>UI.Table(["Name", "Free"], [["api-1", $"{size:bytes}"], ["web-1", 0]])</c>.</summary>
    [OverloadResolutionPriority(1)]
    public static void Table(StyledLine[] headers, IEnumerable<TableCell?[]> rows, TableStyle? style = null)
    {
        Table table = new Table(headers).Rows(rows);
        Print(style is null ? table : table.Style(style));
    }

    /// <summary>Shows the result of a database query.</summary>
    public static void Table(System.Data.IDataReader reader) => Print(Consolette.Table.From(reader));

    /// <summary>Shows all rows of a <see cref="System.Data.DataTable"/>.</summary>
    public static void Table(System.Data.DataTable data) => Print(Consolette.Table.From(data));

    /// <summary>Shows some rows of a <see cref="System.Data.DataTable"/>.</summary>
    public static void Table(IEnumerable<System.Data.DataRow> rows) => Print(Consolette.Table.From(rows));

    /// <summary>Shows a table.</summary>
    public static void Table(Table table) => Print(table);
}
