namespace Consolette;

// A long text on the whole window.
public static partial class UI
{
    /// <summary>
    /// Shows a long text on the whole window: <c>UI.Pager(File.ReadAllText("app.log"))</c>. The color codes of a log are shown as colors.
    /// The user scrolls with the arrows and Space, searches with / and closes it with q. When everything fits into the window, and in a pipe
    /// or a file, it is simply printed.
    /// </summary>
    public static void Pager(string text, string title = "") => new Pager(text).Title(title).Show();

    /// <summary>
    /// Shows lines on the whole window while they come, for example the log of a server: <c>await UI.Pager(ReadLog())</c>. It stays at the end until the
    /// user goes up, then the last line says how many new lines there are. In a pipe the lines are printed as they come. Closing it stops the source.
    /// </summary>
    public static Task Pager(IAsyncEnumerable<string> lines, string title = "", CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(lines);
        return Consolette.Pager.ShowAsync(lines, title ?? string.Empty, cancellationToken);
    }
}
