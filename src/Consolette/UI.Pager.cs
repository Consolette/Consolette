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
}
