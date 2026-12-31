using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// The base of everything that can be shown. Every component can stand inside every other one, and a plain text
/// can stand wherever a component is expected: <c>new Stack("Servers", table, chart)</c>.
/// For a component of your own take <see cref="UiPart"/> (made of other components) or <see cref="UiDrawing"/> (drawn with a pen).
/// </summary>
public partial class UiComponent
{
    /// <summary>A text is a component too. It is shown exactly as it is written; in <c>$"…"</c> tags and formats work.</summary>
    public static implicit operator UiComponent(string text) => new StyledLine(text);

    /// <summary>
    /// Measures the size the component wants at the given maximum width.
    /// Returns (width, height) in characters.
    /// </summary>
    public virtual (int Width, int Height) Measure(int availableWidth) => AsText?.Measure(availableWidth) ?? (0, 0);

    /// <summary>
    /// Renders the component into the buffer at (x, y), using at most (width, height).
    /// Returns the number of rows actually used.
    /// </summary>
    public virtual int RenderComponent(ScreenBuffer buffer, int x, int y, int width, int height) => AsText?.RenderComponent(buffer, x, y, width, height) ?? 0;

    /// <summary>The component as rows of styled text, for components that hold others.</summary>
    internal virtual List<Row> RowsFor(int width) => AsText?.RowsFor(width) ?? RowKit.FromBuffer(Draw(width));

    /// <summary>
    /// The lines of data that another program may read in a pipe or a file, such as JSON. None of them is broken or changed. Null for everything
    /// that is a picture for people.
    /// </summary>
    internal virtual List<Row>? LinesForFile() => null;

    /// <summary>The component in a buffer of its own that is exactly as big as it needs.</summary>
    internal virtual ScreenBuffer Draw(int width)
    {
        width = Math.Max(1, width);
        using DrawPass pass = DrawPass.Begin();
        UiScreen.Meet(this);
        (int columns, int rows) = Measure(width);
        var buffer = ScreenBuffer.Create(Math.Clamp(columns, 1, width), Math.Max(0, rows));
        if (buffer.Height > 0) RenderComponent(buffer, 0, 0, width, buffer.Height);
        ClickMap.Own(buffer, 0, 0, buffer.Width, buffer.Height, this);
        return buffer;
    }

    /// <summary>Prints the component at the current position.</summary>
    public void Print() => UI.Print(this);

    /// <summary>The component as plain text, for logs, files and tests.</summary>
    public string ToText(int width = 80) => UiScreen.Still(() => TextOf(width));

    /// <summary>The same for the picture of a window that is written as normal text.</summary>
    internal string TextOf(int width) => ScreenText.Plain(PlainText.Draw(ColorMode.None, () => Draw(width)));

    /// <summary>The same as <see cref="ToText"/> with 80 columns, so a component can stand in every text.</summary>
    public override string ToString() => ToText();

    /// <summary>The component as text with color codes for a terminal.</summary>
    public string ToAnsi(int width = 80, ColorMode colors = ColorMode.TrueColor) => ScreenText.Ansi(PlainText.Draw(colors, () => Still(width)), colors);

    /// <summary>The component as HTML: a <c>pre</c> element with the colors of the current theme.</summary>
    public string ToHtml(int width = 80) => ScreenText.Html(Still(width), ThemeManager.Current);

    /// <summary>The component as a picture for a file.</summary>
    private ScreenBuffer Still(int width) => PictureSheet.Without(() => UiScreen.Still(() => Draw(width)));

    /// <summary>Puts a frame around the component.</summary>
    public Pane InPane(StyledLine? title = null, PaneStyle? style = null)
    {
        Pane pane = new Pane(this).Title(title);
        return style is null ? pane : pane.Style(style);
    }

    /// <summary>Puts other components to the right of this one. They move below it in a narrow window.</summary>
    public Columns Beside(params IEnumerable<UiComponent> others) => new([this, .. others]);

    /// <summary>Puts other components below this one.</summary>
    public Stack Above(params IEnumerable<UiComponent> others) => new([this, .. others]);

    /// <summary>Leaves empty space around the component.</summary>
    public Place Pad(int sides, int rows = 0) => new Place(this).Pad(sides, rows);

    /// <summary>
    /// Does this when somebody clicks on the component, in a window with <see cref="UiScreen.Mouse"/>:
    /// <c>new Pane("Reload").OnClick(Reload)</c>. The action can ask, like the one of a key.
    /// </summary>
    public Place OnClick(Action action) => new Place(this).OnClick(action);

    /// <summary>The same for work that waits. The window goes on, and a new picture is drawn at the end.</summary>
    public Place OnClick(Func<Task> action) => new Place(this).OnClick(action);

    /// <summary>
    /// Gives the component a menu: <c>new Pane("News").OnMenu(menu => menu.Add("Reload", Reload))</c>. In a window the right button of the mouse opens it at the
    /// pointer, see <see cref="UiScreen.Mouse"/>, and Shift+F10 when nothing with the focus has one.
    /// </summary>
    public Place OnMenu(Action<Menu> fill) => new Place(this).OnMenu(fill);

    /// <summary>
    /// Says what the component is for: <c>new Pane("Reload").OnClick(Reload).Hint("Loads the data again")</c>. In a window it stands beside the pointer that rests
    /// there for half a second, see <see cref="UiScreen.Mouse"/>, and in the list of all keys while the component has the focus.
    /// </summary>
    public Place Hint(StyledLine text) => new Place(this).Hint(text);

    /// <summary>Puts the component into the middle of the width.</summary>
    public Place Center() => new Place(this).Center();

    /// <summary>Puts the component to the right side of the width.</summary>
    public Place ToTheRight() => new Place(this).Right();
}
