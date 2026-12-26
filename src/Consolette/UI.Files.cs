namespace Consolette;

// Files, folders and long texts.
public static partial class UI
{
    /// <summary>
    /// Asks for a text with several lines: <c>string notes = UI.AskText("Release notes");</c>. Enter starts a new line and Ctrl+D ends the
    /// text. A pipe gives all of its lines.
    /// </summary>
    /// <param name="question">The question.</param>
    /// <param name="startWith">A text that the user can change.</param>
    /// <param name="placeholder">A quiet example as long as nothing is typed.</param>
    public static string AskText(StyledLine question, string? startWith = null, StyledLine? placeholder = null) => LongText(question, startWith, placeholder).Ask();

    /// <summary>Asks for a text with several lines without blocking the thread.</summary>
    public static Task<string> AskTextAsync(StyledLine question, string? startWith = null, StyledLine? placeholder = null, CancellationToken cancellationToken = default) =>
        LongText(question, startWith, placeholder).AskAsync(cancellationToken);

    /// <summary>
    /// Lets the user choose a file and returns its whole path: <c>string picture = UI.PickFile("Which picture?", "*.png", "*.jpg");</c>.
    /// It starts in the folder of the program; <c>new FilePicker("...").StartIn("~/Pictures")</c> starts somewhere else.
    /// </summary>
    /// <param name="question">The question.</param>
    /// <param name="only">Shows only files with these names, for example "*.png". Nothing: all files.</param>
    public static string PickFile(StyledLine? question = null, params string[] only) => new FilePicker(question ?? Said("File")).Only(only).Ask();

    /// <summary>Lets the user choose some files with Space and returns their whole paths.</summary>
    /// <param name="question">The question.</param>
    /// <param name="only">Shows only files with these names, for example "*.png". Nothing: all files.</param>
    public static IReadOnlyList<string> PickFiles(StyledLine? question = null, params string[] only) => new MultiFilePicker(question ?? Said("Files")).Only(only).Ask();

    /// <summary>Lets the user choose a folder and returns its whole path.</summary>
    /// <param name="question">The question.</param>
    /// <param name="startIn">The first folder, "~" is the folder of the user. Null: the folder of the program.</param>
    public static string PickFolder(StyledLine? question = null, string? startIn = null) => new FilePicker(question ?? Said("Folder")).StartIn(startIn ?? string.Empty).Folders().Ask();

    private static TextArea LongText(StyledLine question, string? startWith, StyledLine? placeholder) =>
        new TextArea(question).StartWith(startWith ?? string.Empty).Placeholder(placeholder ?? string.Empty);
}
